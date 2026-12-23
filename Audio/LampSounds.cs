using System;
using System.Collections.Generic;
using Il2CppScheduleOne.Audio;
using Il2CppScheduleOne.Core.Audio;
using Il2CppScheduleOne.DevUtilities;
using TightBeam.Config;
using TightBeam.Lighting;
using UnityEngine;

namespace TightBeam.Audio
{
    /// <summary>
    /// The sounds of the player's own lamp, heard only by them. The game applies its volume sliders per source and not in
    /// its mixer, so the effects volume is multiplied into every sound here; the mixer group still carries the game's
    /// fades and muffling.
    /// </summary>
    internal static class LampSounds
    {
        private static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private static AudioSource _source;

        internal static void TorchSwitch(bool on) => Play(on ? "torch_on" : "torch_off", 0.55f, 0.03f);
        internal static void Hit(float strength) => Play("hit_" + UnityEngine.Random.Range(1, 4), 0.60f + 0.25f * strength, 0.06f);
        internal static void Crackle(float strength) => Play("crackle_" + UnityEngine.Random.Range(1, 5), 0.12f + 0.38f * strength, 0.12f);
        internal static void Cut() => Play("cut", 0.55f, 0.04f);
        internal static void Restrike() => Play("restrike", 0.50f, 0f);

        private static void Play(string name, float volume, float vary)
        {
            if (!TightBeamPreferences.Sounds) return;
            try
            {
                if (!_clips.TryGetValue(name, out AudioClip clip) || clip == null) _clips[name] = clip = BeamAssets.Get<AudioClip>(name);
                if (clip == null || !Ready()) return;
                float level = volume * EffectsVolume();
                _source.pitch = 1f + UnityEngine.Random.Range(-vary, vary);
                _source.PlayOneShot(clip, level);
#if DEBUG
                Core.Log?.Msg($"[Debug] sound {name} volume={level:0.00}");
#endif
            }
            catch (Exception ex) { Diag.Error("sound." + name, ex); }
        }

        private static bool Ready()
        {
            if (_source == null)
            {
                var go = new GameObject("TightBeamSounds");
                UnityEngine.Object.DontDestroyOnLoad(go);
                _source = go.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.spatialBlend = 0f;
            }
            if (_source.outputAudioMixerGroup == null && Singleton<AudioManager>.InstanceExists)
                _source.outputAudioMixerGroup = Singleton<AudioManager>.Instance.MainGameMixer;
            return true;
        }

        private static float EffectsVolume()
            => Singleton<AudioManager>.InstanceExists ? Mathf.Clamp01(Singleton<AudioManager>.Instance.GetVolume(EAudioType.FX)) : 1f;
    }
}
