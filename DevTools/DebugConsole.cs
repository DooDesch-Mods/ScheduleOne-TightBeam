#if DEBUG
using System;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using Hash.Api;
using TightBeam.Config;
using TightBeam.Lighting;
using TightBeam.Net;
using UnityEngine;

namespace TightBeam.DevTools
{
    /// <summary>
    /// Debug-only console words for checking the beam without a hotkey. Both Console.SubmitCommand overloads are
    /// patched, because either one can be the one whose prefix fires; Dispatch runs a command once per frame and
    /// signature so a submission seen by both prefixes is not applied twice. Compiled out of Release.
    /// </summary>
    internal static class DebugConsole
    {
        private static readonly string[][] Listing =
        {
            new[] { "tbhelp", "list the TightBeam debug commands", "tbhelp" },
            new[] { "tbstatus", "beam state, focus, co-op counters, hotbar patch count and contained failures", "tbstatus" },
            new[] { "tbon", "switch the game flashlight on", "tbon" },
            new[] { "tboff", "switch the game flashlight off", "tboff" },
            new[] { "tbfocus", "set the focus target, 0 = narrow throw, 1 = wide flood", "tbfocus 0.2" },
            new[] { "tbscroll", "feed simulated wheel input into the focus scroll logic and log the focus target before and after: one [delta fps], burst [notches perSecond], held [seconds perSecond], flick, clamp, wheel [framesPerNotch delta fps notchesPerSecond seconds], real [notches notchesPerSecond direction fps], afterflick, matrix", "tbscroll real 34 250 1" },
            new[] { "tbwheel", "queue real mouse-wheel events into the game's input system with the focus modifier held, then log what the focus did: [notches perSecond delta framesPerNotch]", "tbwheel 6 12 120 1" },
            new[] { "tbwheellog", "1 = log every frame with wheel input (game, legacy and device values, frame time, focus target), 0 = off", "tbwheellog 1" },
            new[] { "tbvanilla", "1 = hide the beam and show the game's own flashlight light, 0 = back to TightBeam", "tbvanilla 1" },
            new[] { "tbflashprobe", "toggle the flashlight N times and count frames where the game's own flashlight light is lit", "tbflashprobe 10" },
            new[] { "tbfault", "run an electrical fault: sag [strength], surge [strength], cut [seconds, 0 = until restrike], restrike", "tbfault cut 2" },
            new[] { "tbpose", "log what another mod reads from the beam: position, direction, angle, range, shown intensity, colour, cut state", "tbpose" },
            new[] { "tblamp", "log the device in use, the held phone, the air and the current cut", "tblamp" },
            new[] { "tbkey", "press the game's flashlight key through its input system: a number of quick presses, or 'cut' to press only while the beam is cut", "tbkey 7" },
            new[] { "tbother", "switch the phone lamp the way another mod does, during a cut, and check that it switched", "tbother" },
            new[] { "tbwalk", "walk and turn evenly, for filming: metres per second, degrees per second, seconds", "tbwalk 2 15 4" },
            new[] { "tbremote", "log how each other player's light is drawn here", "tbremote" },
            new[] { "tbitem", "take the Flashlight item from the hotbar into the hand, or put everything away with 0", "tbitem 1" },
            new[] { "tbintro", "finish the character editor a new co-op player starts in", "tbintro" },
            new[] { "tbcolor", "set the beam colour for this session, red green blue 0-1", "tbcolor 1 0.3 0.2" },
            new[] { "tbair", "thicken the air as another mod would, 0-1", "tbair 1" },
            new[] { "tbnoise", "disturb the beam as another mod would, 0-1", "tbnoise 0.6" },
            new[] { "tbtune", "set a look value for this session: density, dust, dustsize, structure, forward, gap, px, py, pz, rx, ry, rz", "tbtune density 0.003" },
            new[] { "tbwire", "encode a beam with a fault and read it back, also with the fields of older versions", "tbwire" },
            new[] { "tbfx","run an effect: blink [times interval], flicker [strength seconds hz], pulse [amp period seconds], stop", "tbfx flicker 0.6 3 12" },
        };

        private static int _lastFrame = -1;
        private static string _lastSig = "";

        internal static void DeclareForTools()
        {
            foreach (string[] one in Listing) HashCommands.Add(one[0], one[1], one[2]);
        }

        internal static bool TryHandle(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return false;
            return Dispatch(raw.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
        }

        internal static bool TryHandle(Il2CppSystem.Collections.Generic.List<string> args)
        {
            if (args == null || args.Count == 0) return false;
            string[] parts = new string[args.Count];
            for (int i = 0; i < args.Count; i++) parts[i] = args[i];
            return Dispatch(parts);
        }

        private static bool IsOurs(string cmd)
        {
            foreach (string[] one in Listing) if (one[0] == cmd) return true;
            return false;
        }

        private static bool Dispatch(string[] parts)
        {
            if (parts.Length == 0) return false;
            string cmd = parts[0].ToLowerInvariant();
            if (!IsOurs(cmd)) return false;

            string sig = string.Join(" ", parts);
            int frame = Time.frameCount;
            if (frame == _lastFrame && sig == _lastSig) return true;
            _lastFrame = frame; _lastSig = sig;

            var c = FlashlightController.Instance;
            switch (cmd)
            {
                case "tbhelp":
                    foreach (string[] one in Listing) Core.Log.Msg($"[Debug] {one[2],-24} {one[1]}");
                    break;
                case "tbstatus":
                    Status();
                    break;
                case "tbon":
                case "tboff":
                    c.SetOn(cmd == "tbon");
                    Core.Log.Msg($"[Debug] {cmd}: requested, game flashlight is now {(c.IsOn ? "on" : "off")} (the beam follows next frame)");
                    break;
                case "tbfocus":
                    if (parts.Length < 2 || !TryFloat(parts[1], out float f)) { Core.Log.Warning("[Debug] tbfocus <0-1>"); break; }
                    c.SetFocus(f);
                    Core.Log.Msg($"[Debug] tbfocus: target {Mathf.Clamp01(f):0.00}");
                    break;
                case "tbscroll":
                    ScrollSim(c, parts);
                    break;
                case "tbwheel":
                    if (_injecting) { Core.Log.Warning("[Debug] tbwheel: a run is still going"); break; }
                    MelonLoader.MelonCoroutines.Start(WheelInject((int)Arg(parts, 1, 6f), Arg(parts, 2, 12f), Arg(parts, 3, 120f), (int)Arg(parts, 4, 1f)));
                    break;
                case "tbwheellog":
                    WheelLog = parts.Length < 2 || parts[1] != "0";
                    Core.Log.Msg($"[Debug] tbwheellog: {(WheelLog ? "on" : "off")}");
                    break;
                case "tbvanilla":
                    c.DebugShowVanilla = parts.Length < 2 || parts[1] != "0";
                    Core.Log.Msg($"[Debug] tbvanilla: {(c.DebugShowVanilla ? "showing the vanilla flashlight light" : "showing the TightBeam cone")}, flashlight {(c.IsOn ? "on" : "off")}");
                    break;
                case "tbflashprobe":
                    FlashProbe.Start(parts.Length > 1 && TryFloat(parts[1], out float n) ? (int)n : 10);
                    break;
                case "tbfault":
                    Fault(c, parts);
                    break;
                case "tbpose":
                    Pose(c);
                    break;
                case "tblamp":
                    Core.Log.Msg("[Debug] tblamp: " + c.LampReport());
                    break;
                case "tbremote":
                    foreach (string line in RemoteBeams.Report()) Core.Log.Msg("[Debug] tbremote: " + line);
                    break;
                case "tbkey":
                    if (parts.Length > 1 && parts[1] == "cut" && !c.IsCut) { Core.Log.Msg("[Debug] tbkey: not cut, no press"); break; }
                    MelonLoader.MelonCoroutines.Start(PressLampKey(c, Mathf.Max(1, (int)Arg(parts, 1, 1f))));
                    break;
                case "tbother":
                {
                    var phone = Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.UI.Phone.Phone>.Instance;
                    c.Cut(5f);
                    bool was = phone.FlashlightOn;
                    string before = c.LampReport();
                    phone.ToggleFlashlight();
                    bool flipped = phone.FlashlightOn != was;
                    phone.ToggleFlashlight();
                    bool same = c.LampReport() == before;
                    c.Restrike();
                    Core.Log.Msg($"[Debug] tbother: cutflip={(flipped ? 1 : 0)} back={(phone.FlashlightOn == was ? 1 : 0)} itemsame={(same ? 1 : 0)}");
                    break;
                }
                case "tbwalk":
                    MelonLoader.MelonCoroutines.Start(Walk(Arg(parts, 1, 2f), Arg(parts, 2, 0f), Arg(parts, 3, 3f)));
                    break;
                case "tbitem":
                    TakeItem(parts.Length < 2 || parts[1] != "0");
                    break;
                case "tbintro":
                    FinishIntro();
                    break;
                case "tbcolor":
                    c.SetColor(new Color(Arg(parts, 1, 1f), Arg(parts, 2, 1f), Arg(parts, 3, 1f)));
                    Core.Log.Msg("[Debug] tbcolor: set");
                    break;
                case "tbair":
                case "tbnoise":
                {
                    if (_token == 0) _token = c.BeginOverride("$debug");
                    float level = Arg(parts, 1, 0f);
                    if (cmd == "tbair") c.OverrideAir(_token, level); else c.OverrideInterference(_token, level);
                    Core.Log.Msg($"[Debug] {cmd}: level={level:0.00}");
                    break;
                }
                case "tbtune":
                    Tune(parts.Length > 1 ? parts[1].ToLowerInvariant() : "", Arg(parts, 2, 0f));
                    break;
                case "tbwire":
                    WireRoundTrip();
                    break;
                case "tbfx":
                    Fx(c, parts);
                    break;
            }
            return true;
        }

        // Runs the real UpdateFocusScroll with synthetic frames: notches (sign +1 = focus up) arrive at the given rate
        // while the frame time is 1/fps, so the frame-time dependence of the step logic is exercised without a mouse.
        // The player's focus target is restored afterwards.
        private static void ScrollSim(FlashlightController c, string[] parts)
        {
            string kind = parts.Length > 1 ? parts[1].ToLowerInvariant() : "";
            float A(int i, float d) => parts.Length > i && TryFloat(parts[i], out float v) ? v : d;
            float saved = c.FocusTarget;
            float sens = TightBeamPreferences.FocusSensitivity;
            try
            {
                c.SetFocus(0.2f);
                c.ResetFocusScrollVelocity();
                float before = c.FocusTarget;
                int notches;
                switch (kind)
                {
                    case "one":
                        // A single notch of the given raw delta at the given frame rate, then 30 idle frames.
                        SimNotches(c, 1, 1f, A(3, 60f), A(2, 1f));
                        break;
                    case "burst":
                        notches = (int)A(2, 6f);
                        SimNotches(c, notches, A(3, 6f), 60f, 1f);
                        break;
                    case "held":
                        notches = Mathf.Max(1, Mathf.RoundToInt(A(2, 2f) * A(3, 8f)));
                        SimNotches(c, notches, A(3, 8f), 60f, 1f);
                        break;
                    case "flick":
                        SimNotches(c, 12, 40f, 60f, 1f);
                        break;
                    case "wheel":
                    {
                        var w = SimWheel(c, (int)A(2, 4f), A(3, 0.25f), A(4, 144f), A(5, 12f), A(6, 1f));
                        Core.Log.Msg($"[Debug] tbscroll wheel: before=0.000 after={w.After:0.000} change={w.After:0.000} " +
                                     $"tEnd={w.TEnd:0.000} maxFrameStep={w.MaxStep:0.0000} sensitivity={sens:0.000}");
                        return;
                    }
                    case "matrix":
                        WheelMatrix(c);
                        return;
                    case "real":
                    {
                        // A recorded burst shape: notches at an even rate on 70 fps frames, 120 raw per notch, starting
                        // at the opposite end so reaching the far end means end to end.
                        int count = (int)A(2, 20f);
                        float rate = A(3, 250f), dirSign = A(4, 1f) >= 0f ? 1f : -1f, fps = A(5, 70f);
                        var w = SimReal(c, count, rate, dirSign, fps, 0.5f);
                        Core.Log.Msg($"[Debug] tbscroll real: notches={count} rate={rate} dir={dirSign} start={w.Start:0.000} after={w.After:0.000} " +
                                     $"reachedEnd={(w.TEnd >= 0f ? 1 : 0)} tEnd={w.TEnd:0.000} maxFrameStep={w.MaxStep:0.0000} sensitivity={sens:0.000}");
                        return;
                    }
                    case "afterflick":
                    {
                        // A flick up, then one notch down after the burst: the flick state must be gone, so the notch
                        // moves focus by exactly one step from the top.
                        SimReal(c, 30, 250f, 1f, 70f, 0.5f);
                        float top = c.FocusTarget;
                        SimReal(c, 1, 1f, -1f, 70f, 0.5f, false);
                        Core.Log.Msg($"[Debug] tbscroll afterflick: before={top:0.000} top={top:0.000} after={c.FocusTarget:0.000} change={c.FocusTarget - top:0.000} sensitivity={sens:0.000}");
                        return;
                    }
                    case "clamp":
                        c.SetFocus(0.99f);
                        before = c.FocusTarget;
                        SimNotches(c, 3, 6f, 60f, 1f);
                        break;
                    default:
                        Core.Log.Warning("[Debug] tbscroll one [delta fps] | burst [notches perSecond] | held [seconds perSecond] | flick | clamp");
                        return;
                }
                float after = c.FocusTarget;
                Core.Log.Msg($"[Debug] tbscroll {kind}: before={before:0.000} after={after:0.000} change={after - before:0.000} sensitivity={sens:0.000}");
            }
            finally
            {
                c.SetFocus(saved);
                c.ResetFocusScrollVelocity();
            }
        }

        private static void SimNotches(FlashlightController c, int notches, float notchesPerSecond, float fps, float delta)
        {
            float dt = 1f / fps;
            float nextNotch = 0f, clock = 0f;
            int fired = 0;
            while (fired < notches)
            {
                bool fire = clock >= nextNotch - 1e-6f;
                c.UpdateFocusScroll(fire ? delta : 0f, dt);
                if (fire) { fired++; nextNotch += 1f / notchesPerSecond; }
                clock += dt;
            }
            for (int i = 0; i < 30; i++) c.UpdateFocusScroll(0f, dt);
        }

        private struct WheelResult { public float Start, After, TEnd, MaxStep; }

        // Replays one recorded wheel burst: `notches` notches spread evenly at `notchesPerSecond`, grouped per frame
        // the way the game reports them (120 raw per notch, several notches in one frame at a high rate), followed by
        // `idleSeconds` without input. With resetFirst the run starts at the end opposite to dirSign (focus 0 when
        // scrolling up, 1 when scrolling down); without it the current target and flick state are kept. TEnd is the
        // time the target first reached the far end (-1 = never).
        private static WheelResult SimReal(FlashlightController c, int notches, float notchesPerSecond, float dirSign, float fps, float idleSeconds, bool resetFirst = true)
        {
            fps = Mathf.Max(1f, fps);
            notchesPerSecond = Mathf.Max(0.01f, notchesPerSecond);
            float dt = 1f / fps;
            if (resetFirst)
            {
                c.SetFocus(dirSign > 0f ? 0f : 1f);
                c.ResetFocusScrollVelocity();
            }
            var r = new WheelResult { Start = c.FocusTarget, TEnd = -1f };
            float end = dirSign > 0f ? 1f : 0f;
            float prev = c.FocusTarget;
            int emitted = 0;
            int frames = Mathf.CeilToInt((notches - 1) / notchesPerSecond * fps) + 1 + Mathf.CeilToInt(idleSeconds * fps);
            for (int f = 0; f < frames; f++)
            {
                int due = Mathf.Min(notches, Mathf.FloorToInt(f * dt * notchesPerSecond + 1e-4f) + 1);
                int now = due - emitted;
                emitted = due;
                c.UpdateFocusScroll(now * 120f * dirSign, dt);
                float t = c.FocusTarget;
                r.MaxStep = Mathf.Max(r.MaxStep, Mathf.Abs(t - prev));
                if (r.TEnd < 0f && Mathf.Abs(t - end) < 0.001f) r.TEnd = (f + 1) * dt;
                prev = t;
            }
            r.After = c.FocusTarget;
            return r;
        }

        // Models a real wheel: notch k starts at frame round(k * fps / notchesPerSecond) and reports the given raw
        // delta on framesPerNotch consecutive frames (high-resolution and smooth wheels split a notch, a held input
        // value repeats it). Overlapping notches add up in a frame, as the input system sums a frame's events.
        // Starts at focus 0 and scrolls up for the given seconds. TEnd is the time the target first reached the far
        // end (-1 = never), MaxStep the largest target change in one frame.
        private static WheelResult SimWheel(FlashlightController c, int framesPerNotch, float delta, float fps, float notchesPerSecond, float seconds)
        {
            framesPerNotch = Mathf.Max(1, framesPerNotch);
            fps = Mathf.Max(1f, fps);
            notchesPerSecond = Mathf.Max(0.01f, notchesPerSecond);
            float dt = 1f / fps;
            int frames = Mathf.CeilToInt(seconds * fps);
            c.SetFocus(0f);
            c.ResetFocusScrollVelocity();
            var r = new WheelResult { TEnd = -1f };
            float prev = c.FocusTarget;
            for (int f = 0; f < frames; f++)
            {
                int active = 0;
                for (int k = 0; ; k++)
                {
                    int start = Mathf.RoundToInt(k * fps / notchesPerSecond);
                    if (start > f) break;
                    if (f < start + framesPerNotch) active++;
                }
                c.UpdateFocusScroll(active * delta, dt);
                float now = c.FocusTarget;
                r.MaxStep = Mathf.Max(r.MaxStep, Mathf.Abs(now - prev));
                if (r.TEnd < 0f && now >= 0.999f) r.TEnd = (f + 1) * dt;
                prev = now;
            }
            r.After = c.FocusTarget;
            return r;
        }

        // Every wheel shape in the matrix scrolls up for one second from focus 0. Each case fails if the target
        // reached the far end within that second or moved by more than one notch step in a single frame.
        private static void WheelMatrix(FlashlightController c)
        {
            int[] framesPerNotch = { 1, 2, 4, 8 };
            float[] deltas = { 0.1f, 0.25f, 0.5f, 1f, 120f };
            float[] fpsList = { 30f, 60f, 144f, 240f };
            float[] rates = { 8f, 12f, 20f, 30f };
            float sens = TightBeamPreferences.FocusSensitivity;
            int cases = 0, fails = 0, skipped = 0;
            float maxStep = 0f, maxAfter = 0f, minAfter = 1f;
            foreach (int fr in framesPerNotch)
            foreach (float d in deltas)
            foreach (float fps in fpsList)
            foreach (float rate in rates)
            {
                // A shape that reports more than one notch per physical notch (a whole-notch value repeated over
                // several frames) at these rates is a flick by count, so it is left to the flick checks.
                float notchesPerNotch = fr * (d >= 20f ? d / 120f : d);
                if (rate * notchesPerNotch * FlashlightController.FlickWindow > FlashlightController.FlickNotches * 0.75f) { skipped++; continue; }
                cases++;
                var w = SimWheel(c, fr, d, fps, rate, 1f);
                maxStep = Mathf.Max(maxStep, w.MaxStep);
                maxAfter = Mathf.Max(maxAfter, w.After);
                minAfter = Mathf.Min(minAfter, w.After);
                bool ok = w.TEnd < 0f && w.MaxStep <= sens + 0.0005f && w.After > 0f;
                if (!ok)
                {
                    fails++;
                    Core.Log.Msg($"[Debug] tbscroll matrix case FAIL: frames={fr} delta={d} fps={fps} rate={rate} after={w.After:0.000} tEnd={w.TEnd:0.000} maxFrameStep={w.MaxStep:0.0000}");
                }
            }
            Core.Log.Msg($"[Debug] tbscroll matrix: cases={cases} fails={fails} skipped={skipped} maxFrameStep={maxStep:0.0000} maxAfter={maxAfter:0.000} minAfter={minAfter:0.000} sensitivity={sens:0.000}");
        }

        // ----- real wheel input -----------------------------------------------------------------------------------

        /// <summary>Holds the focus modifier for the game while tbwheel runs; Core reads it next to the real key.</summary>
        internal static bool ForceModifier;
        internal static bool WheelLog = true;
        private static bool _injecting;
        private static int _injFrames, _injGameFrames;
        private static float _injGameSum;
        private static float _lastGame;
        private static bool _deviceReadFailed, _legacyReadFailed;

        /// <summary>Called by Core every frame while the beam is on, before the focus update. Logs one line for each
        /// frame where any wheel source is non-zero and for the frame after, so the next hand test shows how a real
        /// wheel reports: the game's value (what the focus reads), Unity's legacy Input value and the input-system
        /// mouse device value, with the frame time.</summary>
        internal static void WheelFrame(bool held, float game, float dt, float targetBefore, float targetAfter)
        {
            if (_injecting)
            {
                _injFrames++;
                if (game != 0f) { _injGameFrames++; _injGameSum += game; }
            }
            if (!WheelLog) { _lastGame = game; return; }
            float legacy = 0f, device = 0f;
            if (!_legacyReadFailed)
            {
                try { legacy = Input.mouseScrollDelta.y; }
                catch (Exception e) { _legacyReadFailed = true; Core.Log.Warning($"[Debug] tbwheellog: legacy Input.mouseScrollDelta unreadable, logging it as 0 from now on: {e.Message}"); }
            }
            if (!_deviceReadFailed)
            {
                try { var m = UnityEngine.InputSystem.Mouse.current; device = m != null ? m.scroll.y.ReadValue() : 0f; }
                catch (Exception e) { _deviceReadFailed = true; Core.Log.Warning($"[Debug] tbwheellog: Mouse.current.scroll unreadable, logging it as 0 from now on: {e.Message}"); }
            }
            if (game != 0f || legacy != 0f || device != 0f || _lastGame != 0f)
                Core.Log.Msg($"[Debug] wheel f={Time.frameCount} dt={dt * 1000f:0.0}ms held={held} game={game:0.###} legacy={legacy:0.###} device={device:0.###} " +
                             $"notches={FlashlightController.DeltaToNotches(game):0.###} target={targetBefore:0.000}->{targetAfter:0.000}");
            _lastGame = game;
        }

        // Queues wheel events into the input system the game reads (Mouse.current.scroll), one per frame for
        // framesPerNotch frames per notch, with the modifier held through ForceModifier. This runs the whole real
        // path: input system, the game's PlayerInput message into GameInput.MouseScrollDelta, Core, the focus logic.
        private static System.Collections.IEnumerator WheelInject(int notches, float perSecond, float delta, int framesPerNotch)
        {
            var c = FlashlightController.Instance;
            UnityEngine.InputSystem.Mouse mouse = null;
            try { mouse = UnityEngine.InputSystem.Mouse.current; }
            catch (Exception e) { Core.Log.Error($"[Debug] tbwheel: Mouse.current failed: {e.Message}"); }
            if (mouse == null) { Core.Log.Warning("[Debug] tbwheel: no input-system mouse, nothing queued"); yield break; }
            if (!c.IsOn) Core.Log.Warning("[Debug] tbwheel: the flashlight is off, so the focus is not read; run tbon first");

            float saved = c.FocusTarget;
            c.SetFocus(0.2f);
            c.ResetFocusScrollVelocity();
            float before = c.FocusTarget;
            _injecting = true; _injFrames = 0; _injGameFrames = 0; _injGameSum = 0f;
            ForceModifier = true;
            int queued = 0, failed = 0;
            float start = Time.unscaledTime;
            Core.Log.Msg($"[Debug] tbwheel: start notches={notches} perSecond={perSecond} delta={delta} framesPerNotch={framesPerNotch} " +
                         $"mouseEnabled={mouse.enabled} focused={Application.isFocused}");
            for (int n = 0; n < notches; n++)
            {
                for (int i = 0; i < Mathf.Max(1, framesPerNotch); i++)
                {
                    if (QueueScroll(mouse, delta)) queued++; else failed++;
                    yield return null;
                }
                float next = start + (n + 1) / Mathf.Max(0.1f, perSecond);
                while (Time.unscaledTime < next) yield return null;
            }
            for (int i = 0; i < 30; i++) yield return null;
            float elapsed = Time.unscaledTime - start;
            ForceModifier = false;
            _injecting = false;
            float after = c.FocusTarget;
            float sens = TightBeamPreferences.FocusSensitivity;
            Core.Log.Msg($"[Debug] tbwheel: before={before:0.000} after={after:0.000} change={after - before:0.000} steps={(after - before) / sens:0.00} " +
                         $"queued={queued} failed={failed} frames={_injFrames} gameFrames={_injGameFrames} gameSum={_injGameSum:0.###} elapsed={elapsed:0.00}s sensitivity={sens:0.000}");
            c.SetFocus(saved);
            c.ResetFocusScrollVelocity();
        }

        private static bool QueueScroll(UnityEngine.InputSystem.Mouse mouse, float delta)
        {
            try
            {
                Unity.Collections.NativeArray<byte> buffer = UnityEngine.InputSystem.LowLevel.StateEvent.From(mouse, out UnityEngine.InputSystem.LowLevel.InputEventPtr eventPtr);
                try
                {
                    float raw = delta;
                    Il2CppSystem.Single value = System.Runtime.CompilerServices.Unsafe.As<float, Il2CppSystem.Single>(ref raw);
                    UnityEngine.InputSystem.InputControlExtensions.WriteValueFromObjectIntoEvent(mouse.scroll.y, eventPtr, value.BoxIl2CppObject());
                    UnityEngine.InputSystem.InputSystem.QueueEvent(eventPtr);
                }
                finally { buffer.Dispose(); }
                return true;
            }
            catch (Exception e)
            {
                Core.Log.Error($"[Debug] tbwheel: could not queue a scroll event: {e.Message}");
                return false;
            }
        }

        private static float Arg(string[] parts, int i, float d) => parts.Length > i && TryFloat(parts[i], out float v) ? v : d;

        private static void Fx(FlashlightController c, string[] parts)
        {
            string kind = parts.Length > 1 ? parts[1].ToLowerInvariant() : "";
            float A(int i, float d) => parts.Length > i && TryFloat(parts[i], out float v) ? v : d;
            switch (kind)
            {
                case "blink": c.Blink((int)A(2, 3), A(3, 0.25f)); break;
                case "flicker": c.Flicker(A(2, 0.6f), A(3, 3f), A(4, 12f)); break;
                case "pulse": c.Pulse(A(2, 0.5f), A(3, 1.2f), A(4, 5f)); break;
                case "stop": c.StopFlicker(); c.StopPulse(); break;
                default: Core.Log.Warning("[Debug] tbfx blink|flicker|pulse|stop [numbers]"); return;
            }
            Core.Log.Msg($"[Debug] tbfx {kind}: started");
        }

        // Samples the shown intensity on every frame from the start of the fault until it settles, so a check can
        // read the shape of the fault from one line.
        private static void Fault(FlashlightController c, string[] parts)
        {
            string kind = parts.Length > 1 ? parts[1].ToLowerInvariant() : "";
            float watch;
            switch (kind)
            {
                case "sag": c.Sag(Arg(parts, 2, 1f)); watch = 2f; break;
                case "surge": c.Surge(Arg(parts, 2, 1f)); watch = 2.5f; break;
                case "cut":
                {
                    float s = Arg(parts, 2, 2f);
                    c.Cut(s <= 0f ? float.PositiveInfinity : s);
                    watch = s <= 0f ? 1f : s + 1.2f;
                    break;
                }
                case "restrike": c.Restrike(); watch = 1.2f; break;
                default: Core.Log.Warning("[Debug] tbfault sag|surge [strength] | cut [seconds] | restrike"); return;
            }
            MelonLoader.MelonCoroutines.Start(WatchFault(c, kind, watch));
        }

        private static System.Collections.IEnumerator WatchFault(FlashlightController c, string kind, float seconds)
        {
            float rest = Mathf.Max(0.001f, c.WireIntensity), min = float.MaxValue, max = 0f, dark = 0f, last = 0f;
            float end = Time.time + seconds;
            var buffer = new float[FlashlightController.PoseFields];
            int frames = 0, unread = 0;
            while (Time.time < end)
            {
                yield return null;
                if (!c.ReadPose(buffer)) { unread++; continue; }
                frames++;
                last = buffer[8] / rest;
                min = Mathf.Min(min, last); max = Mathf.Max(max, last);
                if (last < 0.02f) dark += Time.deltaTime;
            }
            Core.Log.Msg(string.Format(CultureInfo.InvariantCulture,
                "[Debug] tbfault {0}: frames={1} unread={2} min={3:0.000} max={4:0.000} last={5:0.000} dark={6:0.00} cut={7}",
                kind, frames, unread, min, max, last, dark, c.IsCut ? 1 : 0));
        }

        private static int _token;

        private static void Tune(string what, float v)
        {
            switch (what)
            {
                case "density": BeamAir.Density = v; break;
                case "dust": BeamAir.DustLight = v; break;
                case "dustsize": BeamAir.DustSize = v; break;
                case "structure": BeamAir.Structure = v; break;
                case "forward": BeamAir.Forward = v; break;
                case "gap": BeamAir.LensGap = v; break;
                case "px": HeldPhone.Rest.x = v; break;
                case "py": HeldPhone.Rest.y = v; break;
                case "pz": HeldPhone.Rest.z = v; break;
                case "rx": HeldPhone.RestTurn.x = v; break;
                case "ry": HeldPhone.RestTurn.y = v; break;
                case "rz": HeldPhone.RestTurn.z = v; break;
                default: Core.Log.Warning("[Debug] tbtune: no value of that name"); return;
            }
            Core.Log.Msg($"[Debug] tbtune: {what}={v:0.0000}");
        }

        private static System.Collections.IEnumerator Walk(float speed, float turn, float seconds)
        {
            var player = Il2CppScheduleOne.PlayerScripts.Player.Local;
            var body = Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerMovement>.Instance.Controller;
            Vector3 from = player.transform.position;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                // Eased at both ends, like a person starting and stopping.
                float ease = Mathf.SmoothStep(0f, 1f, Mathf.Min(t, seconds - t) / 0.4f);
                player.transform.Rotate(0f, turn * ease * Time.deltaTime, 0f);
                if (speed != 0f) body.Move(player.transform.forward * (speed * ease * Time.deltaTime));
                yield return null;
            }
            Core.Log.Msg($"[Debug] tbwalk: moved {Vector3.Distance(from, player.transform.position):0.0} m, yaw now {player.transform.eulerAngles.y:0}");
        }

        private static System.Collections.IEnumerator PressLampKey(FlashlightController c, int presses)
        {
            bool before = c.IsOn;
            // An unfocused game has its keyboard switched off and drops the event.
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && !keyboard.enabled)
            {
                UnityEngine.InputSystem.InputSystem.EnableDevice(keyboard);
                Core.Log.Msg("[Debug] tbkey: keyboard was off, switched on");
            }
            bool seen = false;
            var action = Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.UI.Phone.Phone>.Instance._toggleFlashlightInputAction.action;
            for (int n = 0; n < presses; n++)
            {
                float next = Time.unscaledTime + 0.15f;
                if (!QueueLampKey(1f)) yield break;
                for (int i = 0; i < 3; i++) { yield return null; seen |= action.WasPressedThisFrame(); }
                QueueLampKey(0f);
                yield return null;
                yield return null;
                while (n + 1 < presses && Time.unscaledTime < next) yield return null;
            }
            if (!seen) Core.Log.Error($"[Debug] tbkey: the press did not reach the action (focused={Application.isFocused} keyboard={keyboard?.enabled} action={action.enabled})");
            Core.Log.Msg($"[Debug] tbkey: before={(before ? 1 : 0)} " + c.LampReport());
        }

        private static bool QueueLampKey(float value)
        {
            try
            {
                var phone = Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.UI.Phone.Phone>.Instance;
                var controls = phone._toggleFlashlightInputAction.action.controls;
                var keyboard = UnityEngine.InputSystem.Keyboard.current;
                UnityEngine.InputSystem.InputControl control = null;
                for (int i = 0; i < controls.Count; i++)
                    if (control == null || (keyboard != null && controls[i].device.deviceId == keyboard.deviceId)) control = controls[i];
                if (control == null) { Core.Log.Error("[Debug] tbkey: the action has no control"); return false; }
                Unity.Collections.NativeArray<byte> buffer = UnityEngine.InputSystem.LowLevel.StateEvent.From(control.device, out UnityEngine.InputSystem.LowLevel.InputEventPtr eventPtr);
                try
                {
                    float raw = value;
                    Il2CppSystem.Single boxed = System.Runtime.CompilerServices.Unsafe.As<float, Il2CppSystem.Single>(ref raw);
                    UnityEngine.InputSystem.InputControlExtensions.WriteValueFromObjectIntoEvent(control, eventPtr, boxed.BoxIl2CppObject());
                    UnityEngine.InputSystem.InputSystem.QueueEvent(eventPtr);
                }
                finally { buffer.Dispose(); }
                return true;
            }
            catch (Exception e) { Core.Log.Error("[Debug] tbkey: " + e); return false; }
        }

        private static void FinishIntro()
        {
            var editor = Il2CppScheduleOne.DevUtilities.Singleton<Il2CppScheduleOne.CharacterCreator.CharacterCreator>.Instance;
            var player = Il2CppScheduleOne.PlayerScripts.Player.Local;
            if (player != null && player._hasCompletedIntro) { Core.Log.Msg("[Debug] tbintro: finished"); return; }
            if (editor == null || !editor.IsOpen) { Core.Log.Msg("[Debug] tbintro: waiting for the editor"); return; }
            editor.Done();
            Core.Log.Msg("[Debug] tbintro: editor closed");
        }

        private static void TakeItem(bool take)
        {
            var inv = Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.Instance;
            if (inv.EquippedSlotIndex != -1)
            {
                inv.equippedSlot.Deselect();
                inv.EquippedSlotIndex = -1;
            }
            if (!take) { Core.Log.Msg("[Debug] tbitem: hands free"); return; }
            if (EquipFlashlight(inv)) return;
            // The game runs its own "give" for the host alone.
            var one = Il2CppScheduleOne.Registry.GetItem("flashlight")?.GetDefaultInstance();
            if (one != null && inv.CanItemFitInInventory(one)) inv.AddItemToInventory(one);
            if (!EquipFlashlight(inv)) Core.Log.Warning("[Debug] tbitem: no flashlight in the hotbar and no room for one");
        }

        private static bool EquipFlashlight(Il2CppScheduleOne.PlayerScripts.PlayerInventory inv)
        {
            for (int i = 0; i < inv.hotbarSlots.Count; i++)
            {
                var item = inv.hotbarSlots[i].ItemInstance;
                if (item == null || item.ID != "flashlight") continue;
                inv.Equip(inv.hotbarSlots[i]);
                Core.Log.Msg($"[Debug] tbitem: flashlight from slot {i}");
                return true;
            }
            return false;
        }

        private static void Pose(FlashlightController c)
        {
            var p = new float[FlashlightController.PoseFields];
            bool ok = c.ReadPose(p);
            Core.Log.Msg(string.Format(CultureInfo.InvariantCulture,
                "[Debug] tbpose: read={0} dirlen={1:0.000} angle={2:0.0} range={3:0.0} intensity={4:0.00} r={5:0.00} g={6:0.00} b={7:0.00} cut={8} x={9:0.0} y={10:0.0} z={11:0.0}",
                ok ? 1 : 0, new Vector3(p[3], p[4], p[5]).magnitude, p[6], p[7], p[8], p[9], p[10], p[11], c.IsCut ? 1 : 0, p[0], p[1], p[2]));
        }

        private static void WireRoundTrip()
        {
            var a = BeamPostBuilder.Current();
            a.FaultSeq = int.MaxValue; a.FxSeq = int.MaxValue; a.Fx = FxKind.Pulse;
            a.FxA = 1000; a.FxB = 60000; a.FxC = BeamWire.Endless; a.FxSeed = 100000;
            a.Fault = FaultKind.Cut; a.FaultStrength = 1000; a.FaultSeconds = BeamWire.Endless; a.FaultSeed = 100000; a.Source = LampKind.Torch;
            string wire = BeamWire.Encode(a);
            bool full = BeamWire.TryDecode(wire, out BeamPost b) && b.SameAs(a) && b.Fault == a.Fault
                        && b.FaultStrength == a.FaultStrength && b.FaultSeconds == a.FaultSeconds && b.FaultSeed == a.FaultSeed;
            string[] f = wire.Split('|');
            bool old = BeamWire.TryDecode(string.Join("|", f, 0, 12), out BeamPost o) && o.Fault == FaultKind.None && o.Source == LampKind.Phone && o.I100 == a.I100;
            f[13] = "99";
            bool future = BeamWire.TryDecode(string.Join("|", f), out BeamPost n) && n.Fault == FaultKind.None && n.I100 == a.I100;
            Core.Log.Msg($"[Debug] tbwire: full={(full ? 1 : 0)} old={(old ? 1 : 0)} future={(future ? 1 : 0)} chars={wire.Length} limit={BeamWire.MaxPayloadChars}");
        }

        private static void Status()
        {
            var c = FlashlightController.Instance;
            Core.Log.Msg($"[Debug] tbstatus: enabled={TightBeamPreferences.Enabled} on={c.IsOn} rig={c.HasLight} focus={c.Focus:0.00} " +
                         $"intensity={c.CurrentIntensity:0.0} range={c.CurrentRange:0.0} angle={c.CurrentSpotAngle:0.0}");
            Core.Log.Msg($"[Debug] tbstatus: multiplayer={RemoteBeams.InMultiplayer()} remote tracked={RemoteBeams.TrackedCount} " +
                         $"candidates={RemoteBeams.CandidateCount} drawn={RemoteBeams.ActiveCount} board posts={BeamBoard.KnownCount} reads={BeamBoard.ReadCount}");
            Core.Log.Msg($"[Debug] tbstatus: hotbar guard prefixes={HotbarPrefixCount()} (1 expected)");
            Core.Log.Msg($"[Debug] tbstatus: failures: {Diag.Summary()}");
        }

        // How often this assembly's prefix hangs on the hotbar method. More than one means it runs twice per frame.
        private static int HotbarPrefixCount()
        {
            MethodBase target = AccessTools.Method(typeof(Il2CppScheduleOne.PlayerScripts.PlayerInventory), "UpdateHotbarSelection");
            var info = target == null ? null : HarmonyLib.Harmony.GetPatchInfo(target);
            if (info == null) return 0;
            int n = 0;
            foreach (var p in info.Prefixes) if (p.PatchMethod.DeclaringType?.Assembly == typeof(Core).Assembly) n++;
            return n;
        }

        private static bool TryFloat(string s, out float v) =>
            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
    }

    [HarmonyPatch(typeof(Il2CppScheduleOne.Console), nameof(Il2CppScheduleOne.Console.SubmitCommand), new Type[] { typeof(string) })]
    internal static class Tb_Console_SubmitCommand_String_Patch
    {
        private static bool Prefix(string args)
        {
            try { return !DebugConsole.TryHandle(args); }
            catch (Exception e) { Diag.Error("debug.console", e); return true; }
        }
    }

    [HarmonyPatch(typeof(Il2CppScheduleOne.Console), nameof(Il2CppScheduleOne.Console.SubmitCommand), new Type[] { typeof(Il2CppSystem.Collections.Generic.List<string>) })]
    internal static class Tb_Console_SubmitCommand_List_Patch
    {
        private static bool Prefix(Il2CppSystem.Collections.Generic.List<string> args)
        {
            try { return !DebugConsole.TryHandle(args); }
            catch (Exception e) { Diag.Error("debug.console", e); return true; }
        }
    }
}
#endif
