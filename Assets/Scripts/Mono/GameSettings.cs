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
        private const string LookSensitivityKey = "Options.LookSensitivity";
        private const string InvertLookYKey = "Options.InvertLookY";
        private const string MotionBlurKey = "Options.MotionBlur";
        private const string FullscreenKey = "Options.Fullscreen";
        private const string VSyncKey = "Options.VSync";

        public const float MinLookSensitivity = 0.25f;
        public const float MaxLookSensitivity = 3f;

        public static float MasterVolume { get; private set; } = 1f;
        public static float MusicVolume { get; private set; } = 1f;
        public static bool ShadowsEnabled { get; private set; } = true;
        public static bool PostProcessingEnabled { get; private set; } = true;
        public static bool RagdollsEnabled { get; private set; } = true;
        public static bool ParticlesEnabled { get; private set; } = true;
        /// <summary>Multiplies camera look input from the stick and the mouse.</summary>
        public static float LookSensitivity { get; private set; } = 1f;
        public static bool InvertLookY { get; private set; }
        public static bool MotionBlurEnabled { get; private set; } = true;
        public static bool Fullscreen { get; private set; } = true;
        public static bool VSyncEnabled { get; private set; } = true;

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
            LookSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(LookSensitivityKey, 1f), MinLookSensitivity, MaxLookSensitivity);
            InvertLookY = GetBool(InvertLookYKey, false);
            MotionBlurEnabled = GetBool(MotionBlurKey, true);
            Fullscreen = GetBool(FullscreenKey, Screen.fullScreen);
            VSyncEnabled = GetBool(VSyncKey, QualitySettings.vSyncCount > 0);

            AudioListener.volume = MasterVolume;
            ApplyDisplay();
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

        public static void SetLookSensitivity(float sensitivity)
        {
            LookSensitivity = Mathf.Clamp(sensitivity, MinLookSensitivity, MaxLookSensitivity);
            PlayerPrefs.SetFloat(LookSensitivityKey, LookSensitivity);
            Changed?.Invoke();
        }

        public static void SetInvertLookY(bool isInverted)
        {
            InvertLookY = isInverted;
            SetBool(InvertLookYKey, isInverted);
        }

        public static void SetMotionBlurEnabled(bool isEnabled)
        {
            MotionBlurEnabled = isEnabled;
            SetBool(MotionBlurKey, isEnabled);
        }

        public static void SetFullscreen(bool isFullscreen)
        {
            Fullscreen = isFullscreen;
            ApplyDisplay();
            SetBool(FullscreenKey, isFullscreen);
        }

        public static void SetVSyncEnabled(bool isEnabled)
        {
            VSyncEnabled = isEnabled;
            ApplyDisplay();
            SetBool(VSyncKey, isEnabled);
        }

        public static void Save() => PlayerPrefs.Save();

        /// <summary>
        /// Fullscreen uses the desktop's resolution, windowed keeps the current one.
        /// The Editor's game view ignores both.
        /// </summary>
        private static void ApplyDisplay()
        {
            QualitySettings.vSyncCount = VSyncEnabled ? 1 : 0;
            if (Application.isEditor) return;
            Screen.fullScreenMode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }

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
