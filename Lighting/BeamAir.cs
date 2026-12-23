using System;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Weather;
using TightBeam.Config;
using UnityEngine;
using UnityEngine.Rendering;

namespace TightBeam.Lighting
{
    /// <summary>How much there is in the air for a beam to light up: a little everywhere, more in rain and fog, and
    /// whatever a mod asks for on top.</summary>
    internal static class AirDensity
    {
        private static float _next, _weather;

        /// <summary>1 = ordinary air.</summary>
        internal static float Weather { get; private set; }

        internal static void Tick(Vector3 at, float dt)
        {
            if (Time.time >= _next || _next > Time.time + 5f)
            {
                _next = Time.time + 1f;
                _weather = Read(at);
            }
            Weather = Mathf.Lerp(Weather, _weather, 1f - Mathf.Exp(-dt / 1.5f));
        }

        private static float Read(Vector3 at)
        {
            try
            {
                if (!NetworkSingleton<EnvironmentManager>.InstanceExists) return 0f;
                var env = NetworkSingleton<EnvironmentManager>.Instance;
                if (!env.HasActiveWeatherVolumes()) return 0f;
                var w = env.GetActiveWeatherConditionsFromPosition(at);
                if (w == null) return 0f;
                float add = w.Rainy * 1.1f + w.Stormy * 0.6f + w.Foggy * 2.6f + w.Snowy * 0.9f;
                // Under a roof little of it is in the air.
                if (add > 0f && Physics.Raycast(at, Vector3.up, 30f)) add *= 0.25f;
                return Mathf.Min(add, 4f);
            }
            catch (Exception ex) { Diag.Warn("air.weather", ex); return 0f; }
        }
    }

    /// <summary>The visible part of one beam in the air: the cone of light and, for the local player, drifting dust.
    /// The shaders do all the work, so a beam costs two draw calls and a handful of values per frame.</summary>
    internal sealed class BeamAir
    {
#if DEBUG
        internal static float Density = 0.005f, DustLight = 0.30f, DustSize = 0.0021f, Structure = 0.55f, Forward = 1.6f, LensGap = 0.15f;
#else
        private const float Density = 0.005f, DustLight = 0.30f, DustSize = 0.0021f, Structure = 0.55f, Forward = 1.6f, LensGap = 0.15f;
#endif
        private const float DustBox = 5f, DustDrift = 0.12f;

        private readonly GameObject _go;
        private readonly MeshRenderer _cone, _motes;
        private readonly Material _coneMat, _moteMat;
        private LampKind _lens = (LampKind)(-1);

        private BeamAir(string name, bool dust)
        {
            _go = new GameObject(name);
            UnityEngine.Object.DontDestroyOnLoad(_go);
            _cone = Part(_go, "Cone", BeamAssets.Cone, BeamAssets.Air, out _coneMat);
            if (dust && BeamAssets.Dust != null && BeamAssets.Motes != null) _motes = Part(_go, "Dust", BeamAssets.Motes, BeamAssets.Dust, out _moteMat);
            _go.SetActive(false);
        }

        /// <summary>Null when the effects bundle is missing or the card cannot draw it.</summary>
        internal static BeamAir Create(string name, bool dust)
            => BeamAssets.Air != null && BeamAssets.Cone != null && BeamAssets.PhoneLens != null && BeamAssets.TorchLens != null
                ? new BeamAir(name, dust) : null;

        private static MeshRenderer Part(GameObject parent, string name, Mesh mesh, Shader shader, out Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            mat = new Material(shader) { name = "TightBeam" + name, hideFlags = HideFlags.DontUnloadUnusedAsset };
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }

        /// <param name="amount">Air density, 1 = ordinary air.</param>
        /// <param name="way">Metres to the first thing in the way; the cone ends there.</param>
        internal void Draw(Vector3 pos, Quaternion rot, float angle, float range, Color color, float intensity, LampKind kind, float amount, float way)
        {
            int quality = TightBeamPreferences.AirQuality;
            if (quality <= 0 || amount <= 0f || intensity <= 0.001f) { Hide(); return; }
            if (_lens != kind)
            {
                _lens = kind;
                _coneMat.SetTexture("_Lens", BeamAssets.Lens(kind));
                if (_moteMat != null) _moteMat.SetTexture("_Lens", BeamAssets.Lens(kind));
            }

            Vector3 dir = rot * Vector3.forward, right = rot * Vector3.right;
            Color lin = color.linear;
            float power = intensity * BeamAssets.Gain(kind);
            _go.transform.position = pos;
            Fill(_coneMat, pos, dir, right, angle, range, lin * power, amount, way, quality);
            if (_motes != null)
            {
                bool dust = TightBeamPreferences.Dust;
                if (_motes.enabled != dust) _motes.enabled = dust;
                if (dust)
                {
                    Fill(_moteMat, pos, dir, right, angle, range, lin * power, amount, way, quality);
                    _moteMat.SetVector("_Dust", new Vector4(DustLight * Mathf.Sqrt(amount), DustBox, DustSize, DustDrift));
                }
            }
            if (!_go.activeSelf) _go.SetActive(true);
        }

        private static void Fill(Material m, Vector3 pos, Vector3 dir, Vector3 right, float angle, float range, Color light, float amount, float way, int quality)
        {
            m.SetVector("_From", new Vector4(pos.x, pos.y, pos.z, range));
            m.SetVector("_Dir", new Vector4(dir.x, dir.y, dir.z, Mathf.Tan(angle * 0.5f * Mathf.Deg2Rad)));
            m.SetVector("_Right", new Vector4(right.x, right.y, right.z, LensGap));
            m.SetVector("_Tint", new Vector4(light.r, light.g, light.b, Density * amount));
            m.SetVector("_Look", new Vector4(quality >= 2 ? 12f : 6f, Structure, Forward, way));
        }

        internal bool Shown => _go != null && _go.activeSelf;

        internal void Hide() { if (_go != null && _go.activeSelf) _go.SetActive(false); }
    }
}
