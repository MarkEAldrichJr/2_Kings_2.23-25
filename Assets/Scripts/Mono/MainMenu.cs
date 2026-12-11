using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Mono
{
    /// <summary>
    /// The main menu: Play, Controls, Options and Quit, the controls page, and the options panel
    /// that edits GameSettings.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] private string gameSceneName = "MainGameScene";

        [Tooltip("The verse under the title. Hidden while another panel covers it.")]
        [SerializeField] private GameObject verseText;

        [Header("Main panel")]
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private Button playButton;
        [SerializeField] private Button controlsButton;
        [SerializeField] private Button optionsButton;
        [SerializeField] private Button quitButton;

        [Header("Controls panel")]
        [SerializeField] private GameObject controlsPanel;
        [SerializeField] private Button controlsBackButton;

        [Header("Options panel")]
        [SerializeField] private GameObject optionsPanel;
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private Toggle shadowsToggle;
        [SerializeField] private Toggle postProcessingToggle;
        [SerializeField] private Toggle ragdollsToggle;
        [SerializeField] private Toggle particlesToggle;
        [SerializeField] private Slider lookSensitivitySlider;
        [SerializeField] private Toggle invertLookYToggle;
        [SerializeField] private Toggle motionBlurToggle;
        [SerializeField] private Toggle fullscreenToggle;
        [SerializeField] private Toggle vSyncToggle;
        [SerializeField] private Button backButton;

        private void Awake()
        {
            //The game scene locks and hides the cursor.
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            playButton.onClick.AddListener(Play);
            controlsButton.onClick.AddListener(() => Show(controlsPanel));
            optionsButton.onClick.AddListener(() => Show(optionsPanel));
            quitButton.onClick.AddListener(Quit);
            backButton.onClick.AddListener(() => Show(mainPanel));
            controlsBackButton.onClick.AddListener(() => Show(mainPanel));
        }

        private void Start()
        {
            masterVolumeSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
            musicVolumeSlider.SetValueWithoutNotify(GameSettings.MusicVolume);
            shadowsToggle.SetIsOnWithoutNotify(GameSettings.ShadowsEnabled);
            postProcessingToggle.SetIsOnWithoutNotify(GameSettings.PostProcessingEnabled);
            ragdollsToggle.SetIsOnWithoutNotify(GameSettings.RagdollsEnabled);
            particlesToggle.SetIsOnWithoutNotify(GameSettings.ParticlesEnabled);
            lookSensitivitySlider.minValue = GameSettings.MinLookSensitivity;
            lookSensitivitySlider.maxValue = GameSettings.MaxLookSensitivity;
            lookSensitivitySlider.SetValueWithoutNotify(GameSettings.LookSensitivity);
            invertLookYToggle.SetIsOnWithoutNotify(GameSettings.InvertLookY);
            motionBlurToggle.SetIsOnWithoutNotify(GameSettings.MotionBlurEnabled);
            fullscreenToggle.SetIsOnWithoutNotify(GameSettings.Fullscreen);
            vSyncToggle.SetIsOnWithoutNotify(GameSettings.VSyncEnabled);

            masterVolumeSlider.onValueChanged.AddListener(GameSettings.SetMasterVolume);
            musicVolumeSlider.onValueChanged.AddListener(GameSettings.SetMusicVolume);
            shadowsToggle.onValueChanged.AddListener(GameSettings.SetShadowsEnabled);
            postProcessingToggle.onValueChanged.AddListener(GameSettings.SetPostProcessingEnabled);
            ragdollsToggle.onValueChanged.AddListener(GameSettings.SetRagdollsEnabled);
            particlesToggle.onValueChanged.AddListener(GameSettings.SetParticlesEnabled);
            lookSensitivitySlider.onValueChanged.AddListener(GameSettings.SetLookSensitivity);
            invertLookYToggle.onValueChanged.AddListener(GameSettings.SetInvertLookY);
            motionBlurToggle.onValueChanged.AddListener(GameSettings.SetMotionBlurEnabled);
            fullscreenToggle.onValueChanged.AddListener(GameSettings.SetFullscreen);
            vSyncToggle.onValueChanged.AddListener(GameSettings.SetVSyncEnabled);

            Show(mainPanel);
        }

        private void Play()
        {
            GameSettings.Save();
            SceneManager.LoadScene(gameSceneName);
        }

        /// <summary>
        /// Shows one of the three panels. The verse only shows with the main panel.
        /// </summary>
        private void Show(GameObject panel)
        {
            GameSettings.Save();

            mainPanel.SetActive(panel == mainPanel);
            controlsPanel.SetActive(panel == controlsPanel);
            optionsPanel.SetActive(panel == optionsPanel);
            if (verseText) verseText.SetActive(panel == mainPanel);

            //Keep something selected so a gamepad or keyboard can navigate.
            var firstSelected = panel == optionsPanel ? masterVolumeSlider.gameObject
                : panel == controlsPanel ? controlsBackButton.gameObject
                : playButton.gameObject;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(firstSelected);
        }

        private static void Quit()
        {
            GameSettings.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
