using UnityEngine;

namespace TightBeam.Lighting
{
    /// <summary>
    /// How the device moves in the hand: it trails the view a little, bobs with the steps and jumps when it is hit.
    /// The beam and the visible device use the same values, so the light always comes from where the device points.
    /// </summary>
    internal sealed class LampMotion
    {
        private const float TrailTau = 0.055f;      // seconds
        private const float MaxTrail = 5f;          // degrees the beam may fall behind the view
        private const float WalkSpeed = 3.2f;       // metres per second at which the bob reaches full size
        private const float StepPair = 3.0f;        // metres for a left and a right step
        private const float Teleport = 20f;         // metres per second; faster is a jump in place, not a walk
        private const float Stiffness = 380f, Damping = 21f;

        private Quaternion _aim = Quaternion.identity;
        private Vector3 _lastPos;
        private bool _ready;
        private float _speed, _phase;
        private Vector3 _turn, _turnVel, _shift, _shiftVel;   // spring: degrees and metres

        /// <summary>World rotation of the beam.</summary>
        internal Quaternion Aim { get; private set; } = Quaternion.identity;
        /// <summary>The same, seen from the camera: how far the device is turned away from the view.</summary>
        internal Quaternion Tilt { get; private set; } = Quaternion.identity;
        /// <summary>How far the device is off its resting place, in camera space.</summary>
        internal Vector3 Shift { get; private set; }

        internal void Reset() { _ready = false; _turn = _turnVel = _shift = _shiftVel = Vector3.zero; }

        /// <summary>A knock: how fast it turns the device (degrees per second) and moves it (metres per second).</summary>
        internal void Kick(Vector3 turn, Vector3 shift) { _turnVel += turn; _shiftVel += shift; }

        internal void Tick(Vector3 eye, Quaternion view, float dt, bool sway, float tremble)
        {
            if (!_ready || dt <= 0f) { _aim = view; _lastPos = eye; _speed = 0f; _ready = true; }

            Spring(dt);
            Quaternion offset = Quaternion.Euler(_turn);
            Vector3 shift = _shift;

            if (sway && dt > 0f)
            {
                _aim = Quaternion.Slerp(_aim, view, 1f - Mathf.Exp(-dt / TrailTau));
                if (Quaternion.Angle(view, _aim) > MaxTrail) _aim = Quaternion.RotateTowards(view, _aim, MaxTrail);

                Vector3 step = eye - _lastPos;
                step.y = 0f;
                float speed = step.magnitude / dt;
                if (speed > Teleport) speed = 0f;
                _speed = Mathf.Lerp(_speed, speed, 1f - Mathf.Exp(-dt / 0.12f));
                _phase += _speed * dt * (Mathf.PI * 2f / StepPair);
                if (_phase > 1000f) _phase -= Mathf.PI * 200f;
                float walk = Mathf.Clamp(_speed / WalkSpeed, 0f, 1.5f);
                float side = Mathf.Sin(_phase), fall = Mathf.Sin(_phase * 2f);
                float t = Time.time;
                offset *= Quaternion.Euler(
                    fall * 0.42f * walk + Mathf.Sin(t * 1.3f) * 0.10f,
                    side * 0.55f * walk + Mathf.Sin(t * 0.9f + 1f) * 0.08f,
                    side * 0.8f * walk);
                shift += new Vector3(side * 0.0045f, fall * 0.0055f, 0f) * walk;
            }
            else _aim = view;
            _lastPos = eye;

            if (tremble > 0f)
            {
                float t = Time.time * 31f;
                offset *= Quaternion.Euler((Mathf.PerlinNoise(t, 3.1f) - 0.5f) * tremble, (Mathf.PerlinNoise(7.7f, t) - 0.5f) * tremble, 0f);
            }

            Aim = _aim * offset;
            Tilt = Quaternion.Inverse(view) * Aim;
            Shift = shift;
        }

        private void Spring(float dt)
        {
            // Fixed small steps, so the knock is the same at 20 and at 200 frames per second.
            float left = Mathf.Min(dt, 0.1f);
            while (left > 0f)
            {
                float h = Mathf.Min(left, 0.008f);
                left -= h;
                _turnVel += (-Stiffness * _turn - Damping * _turnVel) * h;
                _turn += _turnVel * h;
                _shiftVel += (-Stiffness * _shift - Damping * _shiftVel) * h;
                _shift += _shiftVel * h;
            }
        }
    }
}
