using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

// The packages strip every variant this project's own pipeline asset does not use, here all of them. The game picks the
// variants, so all are kept.
class RememberVariants : IPreprocessShaders
{
    public static ShaderCompilerData[] All;
    public int callbackOrder => int.MinValue;
    public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data) => All = data.ToArray();
}

class KeepVariants : IPreprocessShaders
{
    public static int Kept;
    public int callbackOrder => int.MaxValue;
    public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
    {
        data.Clear();
        foreach (var variant in RememberVariants.All) data.Add(variant);
        Kept += data.Count;
    }
}

/// <summary>Packs the beam shaders, the lens textures and the two meshes into the bundle the mod embeds.</summary>
public static class BuildBeam
{
    private const int Motes = 900;

    public static void Build()
    {
        Directory.CreateDirectory("Output");
        var report = new List<string>();
        try
        {
            AssetDatabase.Refresh();
            foreach (var png in new[] { "Assets/lens_phone.png", "Assets/lens_torch.png" })
            {
                var im = (TextureImporter)AssetImporter.GetAtPath(png);
                im.textureType = TextureImporterType.Default;
                im.sRGBTexture = false;
                im.mipmapEnabled = true;
                im.wrapMode = TextureWrapMode.Clamp;
                im.alphaSource = TextureImporterAlphaSource.None;
                im.textureCompression = TextureImporterCompression.Uncompressed;
                im.SaveAndReimport();
            }
            AssetDatabase.CreateAsset(Cone(), "Assets/BeamCone.asset");
            AssetDatabase.CreateAsset(Cloud(), "Assets/BeamMotes.asset");
            AssetDatabase.CreateAsset(Quad(), "Assets/BeamQuad.asset");
            var sounds = Directory.GetFiles("Assets/Sounds", "*.wav").Select(f => f.Replace('\\', '/')).ToArray();
            foreach (var wav in sounds)
            {
                var im = (AudioImporter)AssetImporter.GetAtPath(wav);
                var set = im.defaultSampleSettings;
                set.loadType = AudioClipLoadType.DecompressOnLoad;
                set.compressionFormat = AudioCompressionFormat.ADPCM;
                im.defaultSampleSettings = set;
                im.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();

            string[] files = { "Assets/BeamAir.shader", "Assets/BeamDust.shader", "Assets/BeamScreen.shader",
                               "Assets/lens_phone.png", "Assets/lens_torch.png", "Assets/BeamCone.asset", "Assets/BeamMotes.asset", "Assets/BeamQuad.asset" };
            files = files.Concat(sounds).ToArray();
            foreach (var file in files.Where(f => f.EndsWith(".shader")))
            {
                var messages = ShaderUtil.GetShaderMessages(AssetDatabase.LoadAssetAtPath<Shader>(file));
                foreach (var m in messages) report.Add($"{file} {m.severity} {m.line}: {m.message}");
                if (messages.Any(m => m.severity == ShaderCompilerMessageSeverity.Error)) throw new Exception(file + " does not compile");
            }
            var build = new AssetBundleBuild { assetBundleName = "tightbeamfx", assetNames = files };
            if (!BuildPipeline.BuildAssetBundles("Output", new[] { build }, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode | BuildAssetBundleOptions.ForceRebuildAssetBundle, BuildTarget.StandaloneWindows64))
                throw new Exception("bundle build failed");
            var packed = AssetBundle.LoadFromFile("Output/tightbeamfx");
            foreach (var sound in sounds)
                if (packed.LoadAsset<AudioClip>(sound) == null) throw new Exception(sound + " is not in the bundle");
            packed.Unload(true);
            if (KeepVariants.Kept == 0) throw new Exception("no shader variant was compiled");
            report.Add(KeepVariants.Kept + " shader variants, " + sounds.Length + " sounds");
            Directory.CreateDirectory("../../Assets/Bundles");
            File.Copy("Output/tightbeamfx", "../../Assets/Bundles/tightbeamfx", true);
            report.Add($"OK {new FileInfo("Output/tightbeamfx").Length / 1024} KB");
        }
        catch (Exception e)
        {
            report.Add("FAIL " + e.Message);
            EditorApplication.Exit(1);
        }
        finally { File.WriteAllLines("Output/bundle.txt", report); }
    }

    // Tip at the origin, length 1 and radius 1 along +Z, closed at the wide end. Faces point outwards.
    private static Mesh Cone()
    {
        const int n = 32;
        var v = new List<Vector3> { Vector3.zero, Vector3.forward };
        for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n, r = 1f / Mathf.Cos(Mathf.PI / n); v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 1)); }
        var t = new List<int>();
        for (int i = 0; i < n; i++)
        {
            int a = 2 + i, b = 2 + (i + 1) % n;
            t.AddRange(new[] { 0, b, a });
            t.AddRange(new[] { 1, a, b });
        }
        return new Mesh { name = "BeamCone", vertices = v.ToArray(), triangles = t.ToArray(), bounds = new Bounds(Vector3.zero, Vector3.one * 200) };
    }

    private static Mesh Quad()
        => new Mesh
        {
            name = "BeamQuad",
            vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) },
            uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) },
            normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
            triangles = new[] { 0, 2, 1, 0, 3, 2 },
        };

    private static Mesh Cloud()
    {
        var rng = new System.Random(20261223);
        float R() => (float)rng.NextDouble();
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var own = new List<Vector2>(); var t = new List<int>();
        var corner = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
        for (int i = 0; i < Motes; i++)
        {
            var seed = new Vector3(R(), R(), R()); var o = new Vector2(R(), R());
            int b = v.Count;
            foreach (var c in corner) { v.Add(seed); uv.Add(c); own.Add(o); }
            t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
        }
        return new Mesh { name = "BeamMotes", vertices = v.ToArray(), uv = uv.ToArray(), uv2 = own.ToArray(), triangles = t.ToArray(), bounds = new Bounds(Vector3.zero, Vector3.one * 200) };
    }
}
