using System;
using UnityEngine;

namespace TightBeam.Lighting
{
    /// <summary>
    /// Everything that comes out of the embedded bundle: lens patterns, shaders, meshes and sounds (built by
    /// Art/Beam/build.ps1). A part that is missing or that the graphics card does not run stays null, and whoever uses it
    /// leaves that part of the look out: the plain beam needs none of this.
    /// </summary>
    internal static class BeamAssets
    {
        private const string ResourceName = "TightBeam.Assets.Bundles.tightbeamfx";

        /// <summary>What a lens pattern takes away from the light on a wall straight ahead, turned around. Printed by
        /// Art/Beam/lens.py; with it a beam with a pattern is as bright as one without.</summary>
        private const float PhoneGain = 1.184f, TorchGain = 2.780f;

        internal static Texture2D PhoneLens { get; private set; }
        internal static Texture2D TorchLens { get; private set; }
        internal static Shader Air { get; private set; }
        internal static Shader Dust { get; private set; }
        internal static Shader Screen { get; private set; }
        internal static Mesh Cone { get; private set; }
        internal static Mesh Motes { get; private set; }
        internal static Mesh Quad { get; private set; }

        private static bool _tried;
#if IL2CPP
        private static Il2CppAssetBundle _bundle;
#endif

        internal static Texture2D Lens(LampKind kind) => kind == LampKind.Torch ? TorchLens : PhoneLens;
        internal static float Gain(LampKind kind) => kind == LampKind.Torch ? TorchGain : PhoneGain;

        internal static void Load()
        {
            if (_tried) return;
            _tried = true;
            try
            {
                using var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName);
                if (stream == null) { Core.Log?.Warning("TightBeam: built without the effects bundle, the beam stays plain."); return; }
                var bytes = new byte[stream.Length];
                int off = 0, read;
                while (off < bytes.Length && (read = stream.Read(bytes, off, bytes.Length - off)) > 0) off += read;
                _bundle = Il2CppAssetBundleManager.LoadFromMemory(bytes);
                if (_bundle == null) { Core.Log?.Error("TightBeam: the effects bundle does not load, the beam stays plain."); return; }

                PhoneLens = Get<Texture2D>("lens_phone");
                TorchLens = Get<Texture2D>("lens_torch");
                Air = Supported(Get<Shader>("BeamAir"));
                Dust = Supported(Get<Shader>("BeamDust"));
                Screen = Supported(Get<Shader>("BeamScreen"));
                Cone = Get<Mesh>("BeamCone");
                Motes = Get<Mesh>("BeamMotes");
                Quad = Get<Mesh>("BeamQuad");
                Core.Log?.Msg($"TightBeam: beam effects loaded ({bytes.Length / 1024} KB).");
            }
            catch (Exception e) { Core.Log?.Error("TightBeam: the effects bundle failed, the beam stays plain: " + e); }
        }

        /// <summary>One asset by file name, kept through scene changes. Null and a log line when it is not there.</summary>
        internal static T Get<T>(string name) where T : UnityEngine.Object
        {
            if (_bundle == null) return null;
            T asset = _bundle.LoadAsset<T>(name);
            if (asset == null) { Core.Log?.Error($"TightBeam: {name} is missing in the effects bundle."); return null; }
            asset.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            return asset;
        }

        private static Shader Supported(Shader s)
        {
            if (s == null || s.isSupported) return s;
            Core.Log?.Warning($"TightBeam: this graphics card does not run {s.name}, that effect stays off.");
            return null;
        }
    }
}
