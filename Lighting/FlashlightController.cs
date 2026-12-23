using System;
using System.Collections.Generic;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.UI.Phone;
using TightBeam.Config;
using UnityEngine;

namespace TightBeam.Lighting
{
    /// <summary>
    /// The single flashlight: owns one Spot Light that sits on the lamp in the player's hand, composites its live parameters from
    /// three layers each frame - BASE (player focus/intensity/colour) -> OVERRIDE STACK (per-field, for other mods) ->
    /// TRANSIENT EFFECTS (Blink/Flicker/Pulse) - and writes the result onto the Light. Plain C# singleton (no
    /// MonoBehaviour, no IL2CPP type registration); driven from Core's Unity callbacks.
    /// </summary>
    internal sealed class FlashlightController
    {
        public static FlashlightController Instance { get; } = new FlashlightController();

        private GameObject _go;
        private Light _light;
        private Camera _cam;

        // Persistent player state
        private bool _isOn;
        private float _focus;        // DISPLAYED focus that drives the light (eased toward _focusTarget each frame)
        private float _focusTarget;  // where the player wants it (moves instantly on scroll)
        private float _scrollPending; // focus change asked for by the wheel but not yet applied (rate cap below)
        private float _scrollBudget = ScrollBurst; // focus change that may still be applied right now (token bucket)

        // Rate limits on the focus TARGET, so no wheel, however it reports, can carry focus end to end in under a
        // second. The bucket refills at ScrollMaxSpeed per second and holds up to ScrollBurst, so single notches and
        // short swipes apply at once while a long fast stream is held to the cap. A frame never moves the target by
        // more than one notch step, and the queue never holds more than ScrollPendingSteps notches, so a burst is
        // dropped instead of draining on after the wheel has stopped.
        private const float ScrollMaxSpeed = 0.8f;    // focus units per second
        private const float ScrollBurst = 0.16f;      // focus units
        private const float ScrollPendingSteps = 3f;  // notches
        // A raw delta at or above this is on the Windows WHEEL_DELTA scale (120 per notch); below it the input path
        // already reports notches (1 per notch, fractions from high-resolution and smooth-scrolling wheels).
        private const float WheelDeltaScaleThreshold = 20f;
        private const float WheelDelta = 120f;

        // A flick is told apart by speed: FlickNotches same-direction notches within a rolling FlickWindow, about
        // 120 notches per second. Recorded wheel data: even a short flick puts 12-15 notches into 0.1 s, a full one
        // 20-39, while an ordinary swipe stays at 11 or below. The burst ends after FlickGap seconds without a notch.
        internal const float FlickNotches = 12f;  // notches
        internal const float FlickWindow = 0.1f;  // seconds
        private const float FlickGap = 0.15f;     // seconds
        private float _scrollClock;               // seconds of scroll input seen, advanced by the frame times
        private float _lastNotchClock = float.NegativeInfinity;
        private readonly List<float> _flickTimes = new List<float>();   // notches inside the rolling window: time ...
        private readonly List<float> _flickAmounts = new List<float>(); // ... and size
        private int _flickSign;       // direction (+1 up, -1 down) of the notches in the window
        private bool _flickActive;    // the current burst was recognised as a flick; its remaining notches are ignored
        private float _intensity;
        private Color _color = Color.white;
        private float? _manualRange, _manualAngle; // API SetRange/SetSpotAngle pins; cleared when the player scrolls focus

        // Override stack (one entry per BeginOverride token). Newest-per-field wins; null field = fall through.
        private sealed class Ov { public int Token; public string Owner; public float? I, R, A; public Color? C; public float Air, Noise; public float Expiry; }
        private readonly List<Ov> _overrides = new List<Ov>();
        private int _nextToken = 1;

        // Transient effects (one shared implementation, so a replicated effect is the same effect at the same
        // strength and rate as the original - see BeamFx for what phase is and is not guaranteed)
        private BeamFx _fx;
        private BeamFault _fault;

        // The device in the hand and the air in front of it
        private readonly LampMotion _motion = new LampMotion();
        private readonly HeldPhone _phone = new HeldPhone();
        private readonly Interference _interference = new Interference();
        private BeamAir _air;
        private bool _airTried;
        private Texture2D _cookie;
        private Quaternion _poseRot = Quaternion.identity;
        private float _power;                    // 0..1: a filament glows up and dies down, a phone lamp is on at once
        private float _hits;                     // hits still needed to end the current cut
        private float _mashUntil;                // a press before this belongs to the hits, not to the switch
        private const float MashGrace = 0.9f;    // seconds after the last needed hit
        private FaultKind _heardFault;           // the fault whose sound has been played
        private const float PowerUp = 1f / 0.11f, PowerDown = 1f / 0.16f;   // of the torch, per second
        // Held items are drawn small and close to the eye. The beam starts at the same spot of the picture but at real
        // arm's length, so walls near the player are lit from the right place.
        private const float ArmLength = 0.36f;

        // Where the beam is and what it shows this frame, kept as plain values so a mod can read them every frame
        // without a call into the engine.
        private Vector3 _posePos, _poseFwd = Vector3.forward;
        private float _shownIntensity, _shownRange, _shownAngle;
        private Color _shownColor = Color.white;
        private bool _poseReady;

        public event Action<bool> Toggled;

        /// <summary>Raised when a transient effect starts or stops: (code, p1, p2, p3), where code is
        /// F flicker, f stop-flicker, P pulse, p stop-pulse, B blink. Lets co-op sync forward an effect without the
        /// controller knowing anything about networking, the same way <see cref="Toggled"/> feeds the mod API.</summary>
        public event Action<char, float, float, float> FxRaised;

        /// <summary>Raised when a fault starts: (kind, strength, seconds). The seed is <see cref="CurrentFaultSeed"/>.</summary>
        public event Action<FaultKind, float, float> FaultRaised;

        public bool IsOn => _isOn;
        public bool HasLight => _light != null;

#if DEBUG
        /// <summary>Debug only: while set, the beam stays dark and the vanilla flashlight lights show instead.</summary>
        internal bool DebugShowVanilla;
#endif

        // The composed beam BEFORE the transient-effect multiplier. This is what co-op replicates: effects are sent
        // once as an event and re-run locally on each machine, so streaming their per-frame value would fight them.
        private float _wireIntensity, _wireRange, _wireAngle;
        private Color _wireColor = Color.white;
        public float WireIntensity => _wireIntensity;
        public float WireRange => _wireRange;
        public float WireSpotAngle => _wireAngle;
        public Color WireColor => _wireColor;

        public void InitFromPrefs()
        {
            _focus = TightBeamPreferences.DefaultFocus;
            _focusTarget = _focus; ResetFocusScrollVelocity();
            _intensity = TightBeamPreferences.DefaultIntensity;
            _color = TightBeamPreferences.Color;
        }

        // ----- rig -----------------------------------------------------------------------------------------------

        /// <summary>Create the light (once) and keep it following the camera. Safe to call every frame - it lazily
        /// (re)acquires Camera.main only when needed, and the light survives scene loads (DontDestroyOnLoad), so it is
        /// never torn down and rebuilt on every toggle.</summary>
        public void EnsureRig()
        {
            if (_light == null)
            {
                _go = new GameObject("TightBeamLight");
                UnityEngine.Object.DontDestroyOnLoad(_go);
                _light = _go.AddComponent<Light>();
                _light.type = LightType.Spot;
                _light.renderMode = LightRenderMode.Auto;
                _light.shadows = TightBeamPreferences.CastShadows ? LightShadows.Soft : LightShadows.None;
                _light.shadowBias = 0.05f;
                _light.shadowNormalBias = 0.4f;
                _light.enabled = false;
            }
            if (_cam == null) _cam = Camera.main; // refetched only when null (e.g. after a scene load)
            BeamAssets.Load();
            if (!_airTried) { _airTried = true; _air = BeamAir.Create("TightBeamAir", dust: true); }
        }

        /// <summary>Turn the beam off while outside gameplay (menu/loading), without destroying the rig.</summary>
        public void DisableRig()
        {
            if (_light != null) _light.enabled = false;
            _fault.Clear();     // a cut without an end must not follow the player into the next session
            _poseReady = false;
            _power = 0f;
            _interference.Clear();
            _heardFault = FaultKind.None;
            _motion.Reset();
            _phone.Hide();
            _air?.Hide();
            VanillaLightSync.Restore(); // never leave vanilla lights captured across a scene change
        }

        /// <summary>Carry the device along with the camera and put the light where its lamp is. Called each frame.</summary>
        public void Follow(float dt)
        {
            if (_light == null) return;
            if (_cam == null) { _cam = Camera.main; if (_cam == null) return; }
            bool torch = LampSource.Kind == LampKind.Torch;
            bool phoneUp = _isOn && !torch && TightBeamPreferences.PhoneInHand && HeldPhone.HandFree();
            // Nothing in the hand and no light: nothing to carry around.
            if (!_isOn && _power <= 0f && !torch && _phone.Raised <= 0f) { _motion.Reset(); return; }

            var t = _cam.transform;
            Vector3 eye = t.position;
            Quaternion view = t.rotation;
            _motion.Tick(eye, view, dt, TightBeamPreferences.Sway, _interference.Now * 0.7f);
            _poseRot = _motion.Aim;
            _poseFwd = _poseRot * Vector3.forward;

            _phone.Tick(phoneUp, _motion, dt, _focus, _isOn ? Mathf.Clamp01(_faultMul) : 0f, Mathf.Max(1f - Mathf.Clamp01(_faultMul), _interference.Now), _color);

            // Where the light starts without a device in view.
            _posePos = eye + view * new Vector3(0.15f, -0.2f, 0.25f);
            if (torch && LampSource.TorchLamp != null)
            {
                var item = LampSource.Torch;
                item.transform.localPosition = item.localPosition + _motion.Shift * ArmLength;
                item.transform.localRotation = _motion.Tilt * Quaternion.Euler(item.localEulerAngles);
                _posePos = AtArmsLength(eye, LampSource.TorchLamp.position);
            }
            else if (_phone.Raised > 0f) _posePos = Vector3.Lerp(_posePos, AtArmsLength(eye, _phone.LedWorld), _phone.Raised);

            _go.transform.position = _posePos;
            _go.transform.rotation = _poseRot;
        }

        private static Vector3 AtArmsLength(Vector3 eye, Vector3 lamp) => eye + (lamp - eye) / ArmLength;

        // ----- per-frame composition ------------------------------------------------------------------------------

        public void Tick(float dt)
        {
            if (_light == null) return;

            // Beam off: there is nothing to compose. Everything below - the focus easing, the override walk, five
            // writes into the Light and the vanilla-light sync - would run every frame for a light nobody can see,
            // which is most frames for most players. Do the switch-off exactly once (Light.enabled doubles as the
            // "did we already" flag) and then stop. The focus and the override list simply hold their values until
            // the beam comes back, which is what they should do anyway.
            bool torch = LampSource.Kind == LampKind.Torch;
            if (torch) _power = Mathf.MoveTowards(_power, _isOn ? 1f : 0f, dt * (_isOn ? PowerUp : PowerDown));
            else _power = _isOn ? 1f : 0f;
            LampSource.ShowLens(_isOn && !_fault.IsCut);
            if (!_isOn)
            {
                _poseReady = false;
                _heardFault = FaultKind.None;
                if (_power <= 0f)
                {
                    if (_light.enabled) { _light.enabled = false; _air?.Hide(); }
                    // An item in hand that is switched off must stay dark; without one the game gets its lights back.
                    VanillaLightSync.Apply(torch);
                    return;
                }
            }

            // Ease the DISPLAYED focus toward the target (frame-rate-independent low-pass, cannot overshoot). The
            // epsilon-snap stops rewriting range/angle by an imperceptible residue forever once it has settled.
            float kEase = 1f - Mathf.Exp(-dt / TightBeamPreferences.FocusEaseTau);
            _focus = Mathf.Lerp(_focus, _focusTarget, kEase);
            if (Mathf.Abs(_focusTarget - _focus) < 0.0005f) _focus = _focusTarget;

            // BASE from focus: narrow focus -> long range + tight angle; wide focus -> short range + broad angle.
            // A manual API SetRange/SetSpotAngle pin takes precedence until the player scrolls focus again.
            float baseRange = _manualRange ?? Mathf.Lerp(TightBeamPreferences.RangeNarrow, TightBeamPreferences.RangeWide, _focus);
            float baseAngle = _manualAngle ?? Mathf.Lerp(TightBeamPreferences.AngleNarrow, TightBeamPreferences.AngleWide, _focus);
            float baseInt = _intensity;
            Color baseCol = _color;

            // OVERRIDE STACK: newest entry with a non-null value for each field wins; expired temp entries removed.
            PruneOverrides();
            float range = baseRange, angle = baseAngle, intensity = baseInt; Color col = baseCol;
            for (int i = _overrides.Count - 1; i >= 0; i--)
            {
                var o = _overrides[i];
                if (o.I.HasValue && intensity == baseInt) intensity = o.I.Value;
                if (o.R.HasValue && range == baseRange) range = o.R.Value;
                if (o.A.HasValue && angle == baseAngle) angle = o.A.Value;
                if (o.C.HasValue && col == baseCol) col = o.C.Value;
            }

            float air = 0f, noise = 0f;
            for (int i = 0; i < _overrides.Count; i++)
            {
                air = Mathf.Max(air, _overrides[i].Air);
                noise = Mathf.Max(noise, _overrides[i].Noise);
            }

            // Snapshot the composed beam before effects modulate it - that is the shape co-op shares.
            _wireIntensity = intensity; _wireRange = range; _wireAngle = angle; _wireColor = col;

            // TRANSIENT EFFECTS: a final multiplicative modulation on intensity (never toggles Light.enabled).
            _faultMul = _fault.Multiplier();
            HearFault();
            float burst = _interference.Tick(_isOn && !_fault.IsCut ? noise : 0f);
            if (burst > 0f) Audio.LampSounds.Crackle(burst);
            intensity *= _fx.Multiplier() * _faultMul * _interference.Multiplier() * _power * _power;

#if DEBUG
            // tbvanilla: hide the cone and hand the game's own flashlight lights back, for side-by-side captures.
            if (DebugShowVanilla)
            {
                if (_light.enabled) _light.enabled = false;
                _air?.Hide();
                _poseReady = false;
                VanillaLightSync.Apply(false);
                return;
            }
#endif

            _shownIntensity = Mathf.Max(0f, intensity);
            _shownRange = Mathf.Clamp(range, 2f, 60f);
            _shownAngle = Mathf.Clamp(angle, 8f, 90f);
            _shownColor = col;
            _poseReady = _cam != null && _isOn;

            // The pattern of the lens is a cookie on the light; the gain gives back what the pattern takes away.
            Texture2D lens = TightBeamPreferences.LensPattern ? BeamAssets.Lens(LampSource.Kind) : null;
            if (!ReferenceEquals(lens, _cookie)) { _cookie = lens; _light.cookie = lens; }
            _light.intensity = lens != null ? _shownIntensity * BeamAssets.Gain(LampSource.Kind) : _shownIntensity;
            _light.range = _shownRange;
            _light.spotAngle = _shownAngle;
            _light.innerSpotAngle = _shownAngle * 0.6f; // soft falloff band under URP (harmless no-op otherwise)
            _light.color = col;
            _light.enabled = true;

            // Vanilla-light sync: TightBeam IS the player's flashlight, so while the beam is on we dim the game's own
            // flashlight lights (equipped item + phone lamp) and show our cone instead - and they stay dark through a
            // mod blackout too. Restored the instant the flashlight goes off.
            VanillaLightSync.Apply(true);

            if (_air != null)
            {
                AirDensity.Tick(_posePos, dt);
                _airAmount = TightBeamPreferences.AirStrength * (1f + AirDensity.Weather + 3f * air);
                _air.Draw(_posePos, _poseRot, _shownAngle, _shownRange, col, _shownIntensity, LampSource.Kind, _airAmount, _shownRange);
            }
        }

        private float _faultMul = 1f, _airAmount;

        private void HearFault()
        {
            FaultKind now = _isOn ? _fault.Kind : FaultKind.None;
            if (now == _heardFault) return;
            _heardFault = now;
            switch (now)
            {
                case FaultKind.Cut:
                    _hits = UnityEngine.Random.Range(2, 5);
                    Audio.LampSounds.Cut();
                    break;
                case FaultKind.Restrike: Audio.LampSounds.Restrike(); break;
                case FaultKind.Surge: Audio.LampSounds.Crackle(1f); break;
                case FaultKind.Sag: Audio.LampSounds.Crackle(0.25f); break;
            }
        }

        /// <summary>Whether the lamp key may mean something else than switching the phone lamp right now.</summary>
        internal bool WantsLampKey => LampSource.Kind == LampKind.Torch || _fault.IsCut || Time.time < _mashUntil;

        /// <summary>The player pressed the lamp key. True when that was dealt with here and the game must not switch the
        /// phone lamp.</summary>
        internal bool LampKeyPressed()
        {
            LampSource.Refresh();
            if (LampSource.On && (_fault.IsCut || Time.time < _mashUntil) && TightBeamPreferences.HitToFix) { Hit(); return true; }
            if (LampSource.Kind != LampKind.Torch) return false;
            LampSource.ToggleTorch();
            Audio.LampSounds.TorchSwitch(!_isOn);
            _motion.Kick(new Vector3(26f, -8f, 0f), new Vector3(0f, -0.02f, 0f));
            return true;
        }

        /// <summary>Slap the device while the beam is cut: it jumps, flashes for a moment, and after a few hits the beam
        /// catches again. Hits right after that only shake it: whoever is hammering the key must not switch it off.</summary>
        internal void Hit()
        {
            float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            _motion.Kick(new Vector3(UnityEngine.Random.Range(170f, 260f), side * UnityEngine.Random.Range(60f, 150f), side * UnityEngine.Random.Range(120f, 220f)),
                         new Vector3(side * 0.35f, UnityEngine.Random.Range(-0.75f, -0.45f), 0.25f));
            Audio.LampSounds.Hit(UnityEngine.Random.value);
            if (!_fault.IsCut) return;
            _hits--;
            if (_hits <= 0f) { _mashUntil = Time.time + MashGrace; Restrike(); return; }
            _fault.Flash(UnityEngine.Random.Range(0.25f, 0.6f));
            Audio.LampSounds.Crackle(0.5f);
        }

        /// <summary>For the debug words.</summary>
        internal string LampReport()
            => $"source={LampSource.Kind} on={(_isOn ? 1 : 0)} power={_power:0.00} raised={_phone.Raised:0.00} pattern={(_cookie != null ? 1 : 0)} " +
               $"air={_airAmount:0.00} weather={AirDensity.Weather:0.00} hits={_hits:0} cut={(_fault.IsCut ? 1 : 0)} noise={_interference.Now:0.00} " +
               $"light={(_light != null && _light.enabled ? _light.intensity : 0f):0.00} lag={(_cam != null ? Quaternion.Angle(_cam.transform.rotation, _poseRot) : 0f):0.00}";

        private void PruneOverrides()
        {
            for (int i = _overrides.Count - 1; i >= 0; i--)
                if (_overrides[i].Expiry > 0f && Time.time > _overrides[i].Expiry) _overrides.RemoveAt(i);
        }

        // ----- player controls ------------------------------------------------------------------------------------

        // Beam on/off follows the device in use: the game's OWN flashlight state for the phone, so the two can never
        // drift apart, and the switch of the Flashlight item while that is in hand.
        public void SyncOnFromGame()
        {
            if (!LampSource.Refresh()) return;
            bool on = LampSource.On;
            if (on != _isOn) { _isOn = on; try { Toggled?.Invoke(on); } catch (Exception ex) { Diag.Error("flashlight.toggled", ex); } }
        }

        // API on/off drives the device in use; for the phone that is the game's own flashlight, with its sound and stealth.
        public void SetOn(bool on)
        {
            try { LampSource.Refresh(); LampSource.Set(on); }
            catch (Exception ex) { Diag.Error("flashlight.set-on", ex); }
        }
        public void Toggle()
        {
            try { LampSource.Refresh(); LampSource.Toggle(); }
            catch (Exception ex) { Diag.Error("flashlight.toggle", ex); }
        }

        private void MoveFocusTarget(float delta) { _focusTarget = Mathf.Clamp01(_focusTarget + delta); _manualRange = null; _manualAngle = null; }
        private void SnapFocusTarget(float value) { _focusTarget = Mathf.Clamp01(value); _manualRange = null; _manualAngle = null; }

        /// <summary>Nudge the focus TARGET (the eased display value chases it). Kept for API stability.</summary>
        public void NudgeFocus(float delta) => MoveFocusTarget(delta);
        public void SetFocus(float value) => SnapFocusTarget(value);
        public float Focus => _focus;
        /// <summary>Where the player wants focus; the displayed value chases it.</summary>
        public float FocusTarget => _focusTarget;
        /// <summary>True while the TightBeam cone itself is lit this frame.</summary>
        internal bool BeamLit => _light != null && _light.enabled;

        /// <summary>Converts one frame's raw wheel delta into notches. The game's input path reports 120 per notch on
        /// some setups and 1 per notch on others; high-resolution and smooth-scrolling wheels split a notch into
        /// several smaller deltas over consecutive frames. Both scales map to notches, so the split parts add up to
        /// one notch instead of each counting as a whole one.</summary>
        internal static float DeltaToNotches(float scrollDelta)
            => Mathf.Abs(scrollDelta) >= WheelDeltaScaleThreshold ? scrollDelta / WheelDelta : scrollDelta;

        /// <summary>Per-frame focus scroll input (called every frame while the modifier is held, also on frames
        /// without scroll). The delta is converted to notches and each notch asks for FocusSensitivity of focus
        /// change. That change is queued and applied to the target under a rate cap: at most one notch step per
        /// frame and at most ScrollMaxSpeed per second beyond a small burst allowance, so focus slides step by step,
        /// whatever the wheel reports. The one exception is a flick: FlickNotches or more notches in one direction
        /// within FlickWindow send the target to that end at once (the displayed focus still eases there) and the
        /// rest of the burst is ignored. Turning the wheel the other way drops what is still queued and restarts the
        /// flick count, so a reversal answers at once. The displayed focus eases toward the target via Tick.</summary>
        public void UpdateFocusScroll(float scrollDelta, float dt)
        {
            if (dt < 0f) dt = 0f;
            float stepSize = TightBeamPreferences.FocusSensitivity;
            float maxPending = stepSize * ScrollPendingSteps;
            _scrollBudget = Mathf.Min(ScrollBurst, _scrollBudget + ScrollMaxSpeed * dt);
            _scrollClock += dt;
            if (_scrollClock - _lastNotchClock > FlickGap) ClearFlick();

            float notches = DeltaToNotches(scrollDelta);
            if (Mathf.Abs(notches) > 0.0001f)
            {
                float dir = TightBeamPreferences.InvertFocusScroll ? -1f : 1f;
                int sign = notches * dir > 0f ? 1 : -1;
                if (sign != _flickSign) { ClearFlick(); _flickSign = sign; }
                _lastNotchClock = _scrollClock;
                if (_flickActive) return;
                if (CountFlickNotches(Mathf.Abs(notches)) >= FlickNotches)
                {
                    _flickActive = true;
                    _scrollPending = 0f;
                    SnapFocusTarget(sign > 0 ? 1f : 0f);
                    return;
                }
                float ask = notches * dir * stepSize;
                if (_scrollPending != 0f && Mathf.Sign(ask) != Mathf.Sign(_scrollPending)) _scrollPending = 0f;
                _scrollPending = Mathf.Clamp(_scrollPending + ask, -maxPending, maxPending);
            }

            if (_scrollPending == 0f) return;
            // Nothing left to move toward: drop the queue at the end stop so it cannot push back later.
            if ((_scrollPending > 0f && _focusTarget >= 1f) || (_scrollPending < 0f && _focusTarget <= 0f))
            {
                _scrollPending = 0f;
                return;
            }
            float move = Mathf.Min(Mathf.Abs(_scrollPending), _scrollBudget, stepSize);
            if (move <= 0f) return;
            float signed = Mathf.Sign(_scrollPending) * move;
            _scrollPending -= signed;
            if (Mathf.Abs(_scrollPending) < 0.00001f) _scrollPending = 0f;
            _scrollBudget -= move;
            MoveFocusTarget(signed);
        }

        /// <summary>Called when the focus modifier is released - the scroll gesture is over and its queue is dropped.</summary>
        public void ResetFocusScrollVelocity()
        {
            _scrollPending = 0f;
            _scrollBudget = ScrollBurst;
            ClearFlick();
            _lastNotchClock = float.NegativeInfinity;
        }

        // Adds notches to the rolling window and returns how many same-direction notches it now holds. The window end is
        // exclusive (with a millisecond for float error), so a low frame rate does not count one frame too many.
        private float CountFlickNotches(float amount)
        {
            _flickTimes.Add(_scrollClock);
            _flickAmounts.Add(amount);
            float sum = 0f;
            for (int i = 0; i < _flickTimes.Count; )
            {
                if (_scrollClock - _flickTimes[i] > FlickWindow - 0.001f) { _flickTimes.RemoveAt(i); _flickAmounts.RemoveAt(i); }
                else { sum += _flickAmounts[i]; i++; }
            }
            return sum;
        }

        private void ClearFlick()
        {
            _flickTimes.Clear();
            _flickAmounts.Clear();
            _flickSign = 0;
            _flickActive = false;
        }

        // ----- base setters (API) ---------------------------------------------------------------------------------

        public void SetIntensity(float v) => _intensity = Mathf.Clamp(v, TightBeamPreferences.MinIntensity, TightBeamPreferences.MaxIntensity);
        public void SetColor(Color c) => _color = c;
        public void SetBaseRange(float v) => _manualRange = Mathf.Clamp(v, 2f, 60f);
        public void SetBaseSpotAngle(float v) => _manualAngle = Mathf.Clamp(v, 8f, 90f);
        public float CurrentIntensity => _light != null ? _shownIntensity : 0f;
        public float CurrentRange => _light != null ? _light.range : 0f;
        public float CurrentSpotAngle => _light != null ? _light.spotAngle : 0f;
        public Color CurrentColor => _light != null ? _light.color : Color.black;

        // ----- override stack (API) -------------------------------------------------------------------------------

        public int BeginOverride(string owner) { var o = new Ov { Token = _nextToken++, Owner = owner }; _overrides.Add(o); return o.Token; }
        public void EndOverride(int token) { for (int i = 0; i < _overrides.Count; i++) if (_overrides[i].Token == token) { _overrides.RemoveAt(i); return; } }
        private Ov Find(int token) { for (int i = 0; i < _overrides.Count; i++) if (_overrides[i].Token == token) return _overrides[i]; return null; }

        public void OverrideIntensity(int token, float v) { var o = Find(token); if (o != null) o.I = v; }
        public void OverrideRange(int token, float v) { var o = Find(token); if (o != null) o.R = v; }
        public void OverrideSpotAngle(int token, float v) { var o = Find(token); if (o != null) o.A = v; }
        public void OverrideColor(int token, Color c) { var o = Find(token); if (o != null) o.C = c; }
        public void ClearOverrideIntensity(int token) { var o = Find(token); if (o != null) o.I = null; }
        public void ClearOverrideRange(int token) { var o = Find(token); if (o != null) o.R = null; }
        public void ClearOverrideSpotAngle(int token) { var o = Find(token); if (o != null) o.A = null; }
        public void ClearOverrideColor(int token) { var o = Find(token); if (o != null) o.C = null; }

        // Air and interference are no part of the beam's shape: the highest value of all owners counts, so two mods never
        // cancel each other out.
        public void OverrideAir(int token, float v) { var o = Find(token); if (o != null) o.Air = v > 0f ? Mathf.Min(v, 1f) : 0f; }
        public void OverrideInterference(int token, float v) { var o = Find(token); if (o != null) o.Noise = v > 0f ? Mathf.Min(v, 1f) : 0f; }

        /// <summary>Fire-and-forget momentary intensity override that auto-restores after `seconds`.</summary>
        public void TemporaryIntensity(float v, float seconds)
        {
            _overrides.Add(new Ov { Token = _nextToken++, Owner = "$temp", I = v, Expiry = Time.time + Mathf.Max(0.05f, seconds) });
        }
        public void TemporaryColor(float r, float g, float b, float a, float seconds)
        {
            _overrides.Add(new Ov { Token = _nextToken++, Owner = "$temp", C = new Color(r, g, b, a), Expiry = Time.time + Mathf.Max(0.05f, seconds) });
        }

        // ----- transient effects (API) ----------------------------------------------------------------------------

        public void Flicker(float strength01, float durationSeconds, float freqHz)
        {
            _fx.Flicker(strength01, durationSeconds, freqHz, UnityEngine.Random.value * 100f);
            RaiseFx('F', Mathf.Clamp01(strength01), durationSeconds, Mathf.Max(0.1f, freqHz));
        }
        public void Pulse(float amp01, float periodSeconds, float durationSeconds)
        {
            _fx.Pulse(amp01, periodSeconds, durationSeconds, UnityEngine.Random.value * 6.28f);
            RaiseFx('P', Mathf.Clamp01(amp01), Mathf.Max(0.1f, periodSeconds), durationSeconds);
        }
        public void StopFlicker() { if (_fx.StopFlicker()) RaiseFx('f', 0f, 0f, 0f); }
        public void StopPulse() { if (_fx.StopPulse()) RaiseFx('p', 0f, 0f, 0f); }

        public void Blink(int times, float intervalSeconds)
        {
            if (!_isOn || times <= 0) return;
            _fx.Blink(times, intervalSeconds);
            RaiseFx('B', times, Mathf.Max(0.02f, intervalSeconds), 0f);
        }

        // Co-op forwards effects as single events, so the seed has to travel with them - otherwise every machine
        // would roll its own noise and the same flicker would look different to each player.
        private void RaiseFx(char code, float a, float b, float c)
        {
            try { FxRaised?.Invoke(code, a, b, c); } catch (Exception ex) { Diag.Error("fx.raise", ex); }
        }

        // ----- faults (API) ---------------------------------------------------------------------------------------

        public void Sag(float strength01)
        {
            if (_fault.Sag(strength01, UnityEngine.Random.value * 100f)) RaiseFault(FaultKind.Sag, Mathf.Min(strength01, 1f), 0f);
        }
        public void Surge(float strength01)
        {
            if (_fault.Surge(strength01, UnityEngine.Random.value * 100f)) RaiseFault(FaultKind.Surge, Mathf.Min(strength01, 1f), 0f);
        }
        public void Cut(float seconds)
        {
            if (_fault.Cut(seconds, UnityEngine.Random.value * 100f)) RaiseFault(FaultKind.Cut, 1f, seconds);
        }
        public void Restrike()
        {
            if (_fault.Restrike()) RaiseFault(FaultKind.Restrike, 1f, 0f);
        }
        public bool IsCut => _fault.IsCut;
        public float CurrentFaultSeed => _fault.Seed;

        private void RaiseFault(FaultKind kind, float strength, float seconds)
        {
            try { FaultRaised?.Invoke(kind, strength, seconds); } catch (Exception ex) { Diag.Error("fault.raise", ex); }
        }

        internal const int PoseFields = 12;

        /// <summary>Writes the beam as drawn last into the caller's array: position, direction, spot angle, range,
        /// intensity with every effect applied, r, g, b. False while the flashlight is off.</summary>
        public bool ReadPose(float[] into)
        {
            if (!_poseReady || !_isOn || into == null || into.Length < PoseFields) return false;
            into[0] = _posePos.x; into[1] = _posePos.y; into[2] = _posePos.z;
            into[3] = _poseFwd.x; into[4] = _poseFwd.y; into[5] = _poseFwd.z;
            into[6] = _shownAngle; into[7] = _shownRange; into[8] = _shownIntensity;
            into[9] = _shownColor.r; into[10] = _shownColor.g; into[11] = _shownColor.b;
            return true;
        }

        /// <summary>Seed of the effect that is running, for a listener that needs to forward it.</summary>
        public float CurrentFxSeed => _fx.Seed;
    }
}
