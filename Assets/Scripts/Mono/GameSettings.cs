using System;
using UnityEngine;

namespace Mono
{
    /// <summary>
    /// Player options from the main menu. Saved in PlayerPrefs and loaded before the first scene.
    /// </summary>
    public static class GameSettings
    {
        private const string MasterVolumeKey = "Options.MasterVolume";
        private const string MusicVolumeKey = "Options.MusicVolume";
        private const string ShadowsKey = "Options.Shadows";
        private const string PostProcessingKey = "Options.PostProcessing";
        private const string RagdollsKey = "Options.Ragdolls";
        private const string ParticlesKey = "Options.Particles";

        public static float MasterVolume { get; private set; } = 1f;
        public static float MusicVolume { get; private set; } = 1f;
        public static bool ShadowsEnabled { get; private set; } = true;
        public static bool PostProcessingEnabled { get; private set; } = true;
        public static bool RagdollsEnabled { get; private set; } = true;
        public static bool ParticlesEnabled { get; private set; } = true;

        /// <summary>Raised after any option changes.</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Changed = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Load()
        {
            MasterVolume = PlayerPrefs.GetFloat(MasterVolumeKey, 1f);
            MusicVolume = PlayerPrefs.GetFloat(MusicVolumeKey, 1f);
            ShadowsEnabled = GetBool(ShadowsKey, true);
            PostProcessingEnabled = GetBool(PostProcessingKey, true);
            RagdollsEnabled = GetBool(RagdollsKey, true);
            ParticlesEnabled = GetBool(ParticlesKey, true);

            AudioListener.volume = MasterVolume;
        }

        public static void SetMasterVolume(float volume)
        {
            MasterVolume = Mathf.Clamp01(volume);
            AudioListener.volume = MasterVolume;
            PlayerPrefs.SetFloat(MasterVolumeKey, MasterVolume);
            Changed?.Invoke();
        }

        public static void SetMusicVolume(float volume)
        {
            MusicVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(MusicVolumeKey, MusicVolume);
            Changed?.Invoke();
        }

        public static void SetShadowsEnabled(bool isEnabled)
        {
            ShadowsEnabled = isEnabled;
            SetBool(ShadowsKey, isEnabled);
        }

        public static void SetPostProcessingEnabled(bool isEnabled)
        {
            PostProcessingEnabled = isEnabled;
            SetBool(PostProcessingKey, isEnabled);
        }

        public static void SetRagdollsEnabled(bool isEnabled)
        {
            RagdollsEnabled = isEnabled;
            SetBool(RagdollsKey, isEnabled);
        }

        public static void SetParticlesEnabled(bool isEnabled)
        {
            ParticlesEnabled = isEnabled;
            SetBool(ParticlesKey, isEnabled);
        }

        public static void Save() => PlayerPrefs.Save();

        private static bool GetBool(string key, bool defaultValue)
        {
            return PlayerPrefs.GetInt(key, defaultValue ? 1 : 0) == 1;
        }

        private static void SetBool(string key, bool value)
        {
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            Changed?.Invoke();
        }
    }
}
