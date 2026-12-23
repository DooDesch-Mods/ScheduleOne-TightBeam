using UnityEngine;

namespace TightBeam.Lighting
{
    /// <summary>
    /// A disturbed beam: short, irregular bursts of crackling that come more often and go deeper the higher the level is.
    /// The gaps are random on purpose, so the beam never becomes a reliable measuring device. Runs only on this machine.
    /// </summary>
    internal sealed class Interference
    {
        private float _next = -1f, _start, _until, _depth, _seed;

        /// <summary>Share of a burst that is running right now, 0 = the beam is calm.</summary>
        internal float Now { get; private set; }

        /// <summary>Returns the depth of a burst that starts in this frame, otherwise 0.</summary>
        internal float Tick(float level)
        {
            float t = Time.time;
            if (level <= 0f && t >= _until) { _next = -1f; Now = 0f; return 0f; }
            if (t < _until)
            {
                Now = _depth * Mathf.Clamp01((_until - t) / 0.06f) * Mathf.Clamp01((t - _start) / 0.015f + 0.3f);
                return 0f;
            }
            Now = 0f;
            if (_next < 0f) _next = t + Gap(level) * Random.value;
            // A level that rose in the meantime must not wait out a gap rolled for a calm beam.
            _next = Mathf.Min(_next, t + 4f * MeanGap(level));
            if (t < _next) return 0f;

            _start = t;
            _until = t + 0.06f + (0.10f + 0.38f * level) * Random.value;
            _depth = Mathf.Lerp(0.22f, 0.95f, level * (0.45f + 0.55f * Random.value));
            _seed = Random.value * 100f;
            _next = _until + Gap(level);
            return _depth;
        }

        internal float Multiplier()
        {
            if (Now <= 0f) return 1f;
            float n = Mathf.Clamp01(Mathf.PerlinNoise(Time.time * 41f + _seed, _seed) * 1.5f - 0.25f);
            return 1f - Now * n;
        }

        private static float MeanGap(float level) => Mathf.Lerp(8f, 0.55f, Mathf.Sqrt(level));
        private static float Gap(float level) => MeanGap(level) * -Mathf.Log(Mathf.Max(Random.value, 0.02f));

        internal void Clear() { _next = -1f; _until = 0f; Now = 0f; }
    }
}
