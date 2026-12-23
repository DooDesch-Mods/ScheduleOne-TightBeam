using UnityEngine;

namespace TightBeam.Lighting
{
    internal enum FaultKind { None = 0, Sag = 1, Surge = 2, Cut = 3, Restrike = 4 }

    /// <summary>
    /// An electrical fault of a beam: a second multiplicative layer on the intensity, separate from
    /// <see cref="BeamFx"/> so a fault and a running flicker or pulse combine instead of replacing each other.
    ///
    /// Sag     the beam drops and climbs back.
    /// Surge   a short overbright burst, then a flicker that dies down.
    /// Cut     the beam dies and stays dark for a time, then strikes again on its own.
    /// Restrike two failed strikes, then the beam catches with a small overshoot. Follows every cut.
    ///
    /// Everything is derived from the clock and the seed, so co-op shares a fault once and each machine runs it.
    /// </summary>
    internal struct BeamFault
    {
        private const float CutFall = 0.09f;
        private const float RestrikeLength = 0.60f;

        private FaultKind _kind;
        private float _start, _until, _strength, _seed;
        private float _flashAt, _flash;

        public float Seed => _seed;

        public FaultKind Kind { get { Advance(); return _kind; } }

        /// <summary>A moment of light in a cut beam, when the device is hit.</summary>
        public void Flash(float strength01) { _flashAt = Time.time; _flash = strength01; }

        /// <summary>True from the moment the beam is cut until it strikes again.</summary>
        public bool IsCut { get { Advance(); return _kind == FaultKind.Cut; } }

        /// <summary>A sag or surge cannot show on a beam that is cut, so it is dropped and false is returned.</summary>
        public bool Sag(float strength01, float seed) => Shake(FaultKind.Sag, strength01, seed);
        public bool Surge(float strength01, float seed) => Shake(FaultKind.Surge, strength01, seed);

        private bool Shake(FaultKind kind, float strength01, float seed)
        {
            if (!(strength01 > 0f)) return false;   // also refuses NaN
            Advance();
            if (_kind == FaultKind.Cut) return false;
            _kind = kind;
            _strength = Mathf.Min(strength01, 1f);
            _start = Time.time;
            _seed = seed;
            return true;
        }

        /// <summary>Cut the beam. On a beam that is already cut this only moves the end.</summary>
        public bool Cut(float seconds, float seed)
        {
            if (!(seconds > 0f)) return false;
            Advance();
            if (_kind != FaultKind.Cut) { _start = Time.time; _flash = 0f; }
            _kind = FaultKind.Cut;
            _until = float.IsInfinity(seconds) ? float.MaxValue : Time.time + Mathf.Max(CutFall, seconds);
            _seed = seed;
            return true;
        }

        /// <summary>End a cut now. False when the beam was not cut.</summary>
        public bool Restrike()
        {
            Advance();
            if (_kind != FaultKind.Cut) return false;
            _kind = FaultKind.Restrike;
            _start = Time.time;
            return true;
        }

        public void Clear() => _kind = FaultKind.None;

        // A cut whose time is over becomes a restrike that began at that moment, whether or not anybody drew the
        // beam in between.
        private void Advance()
        {
            if (_kind == FaultKind.Cut && Time.time >= _until) { _kind = FaultKind.Restrike; _start = _until; }
        }

        public float Multiplier()
        {
            if (_kind == FaultKind.None) return 1f;
            Advance();
            float t = Time.time - _start;
            switch (_kind)
            {
                case FaultKind.Sag: return SagAt(t);
                case FaultKind.Surge: return SurgeAt(t);
                case FaultKind.Cut:
                {
                    float left = Mathf.Clamp01(1f - t / CutFall);
                    float since = Time.time - _flashAt;
                    float flash = since < 0.13f ? _flash * (since < 0.045f || since > 0.075f ? 1f : 0.1f) : 0f;
                    return Mathf.Max(left * left, flash);
                }
                case FaultKind.Restrike: return RestrikeAt(t);
                default: return 1f;
            }
        }

        private float SagAt(float t)
        {
            const float down = 0.07f;
            float hold = 0.08f + 0.25f * _strength;
            float up = 0.35f + 0.85f * _strength;
            float depth = 0.9f * _strength;
            if (t < down) return 1f - depth * (t / down);
            t -= down;
            if (t < hold) return 1f - depth * (0.82f + 0.18f * Noise(38f));
            t -= hold;
            if (t >= up) { _kind = FaultKind.None; return 1f; }
            float k = t / up;
            return 1f - depth * 0.9f * (1f - k) * (1f - k);
        }

        private float SurgeAt(float t)
        {
            const float rise = 0.03f, burst = 0.16f;
            float tail = 0.5f + 1.1f * _strength;
            float peak = 0.9f * _strength;
            if (t < rise) return 1f + peak * (t / rise);
            if (t < burst) return 1f + peak * (1f - (t - rise) / (burst - rise));
            t -= burst;
            if (t >= tail) { _kind = FaultKind.None; return 1f; }
            return 1f - 0.85f * _strength * (1f - t / tail) * Noise(22f);
        }

        private float RestrikeAt(float t)
        {
            if (t < 0.05f) return 0.55f;
            if (t < 0.18f) return 0f;
            if (t < 0.25f) return 0.30f;
            if (t < 0.38f) return 0f;
            if (t < 0.43f) return 1.15f * ((t - 0.38f) / 0.05f);
            if (t < RestrikeLength) return Mathf.Lerp(1.15f, 1f, (t - 0.43f) / (RestrikeLength - 0.43f));
            _kind = FaultKind.None;
            return 1f;
        }

        private float Noise(float hz) => Mathf.Clamp01(Mathf.PerlinNoise(Time.time * hz + _seed, _seed * 0.37f));
    }
}
