using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Mono
{
    /// <summary>
    /// The main menu: Play, Options and Quit, plus the options panel that edits GameSettings.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] private string gameSceneName = "MainGameScene";

        [Tooltip("The verse under the title. Hidden while the options panel covers it.")]
        [SerializeField] private GameObject verseText;

        [Header("Main panel")]
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private Button playButton;
        [SerializeField] private Button optionsButton;
        [SerializeField] private Button quitButton;

        [Header("Options panel")]
        [SerializeField] private GameObject optionsPanel;
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private Toggle shadowsToggle;
        [SerializeField] private Toggle postProcessingToggle;
        [SerializeField] private Toggle ragdollsToggle;
        [SerializeField] private Toggle particlesToggle;
        [SerializeField] private Button backButton;

        private void Awake()
        {
            //The game scene locks and hides the cursor.
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            playButton.onClick.AddListener(Play);
            optionsButton.onClick.AddListener(() => ShowOptions(true));
            quitButton.onClick.AddListener(Quit);
            backButton.onClick.AddListener(() => ShowOptions(false));
        }

        private void Start()
        {
            masterVolumeSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
            musicVolumeSlider.SetValueWithoutNotify(GameSettings.MusicVolume);
            shadowsToggle.SetIsOnWithoutNotify(GameSettings.ShadowsEnabled);
            postProcessingToggle.SetIsOnWithoutNotify(GameSettings.PostProcessingEnabled);
            ragdollsToggle.SetIsOnWithoutNotify(GameSettings.RagdollsEnabled);
            particlesToggle.SetIsOnWithoutNotify(GameSettings.ParticlesEnabled);

            masterVolumeSlider.onValueChanged.AddListener(GameSettings.SetMasterVolume);
            musicVolumeSlider.onValueChanged.AddListener(GameSettings.SetMusicVolume);
            shadowsToggle.onValueChanged.AddListener(GameSettings.SetShadowsEnabled);
            postProcessingToggle.onValueChanged.AddListener(GameSettings.SetPostProcessingEnabled);
            ragdollsToggle.onValueChanged.AddListener(GameSettings.SetRagdollsEnabled);
            particlesToggle.onValueChanged.AddListener(GameSettings.SetParticlesEnabled);

            ShowOptions(false);
        }

        private void Play()
        {
            GameSettings.Save();
            SceneManager.LoadScene(gameSceneName);
        }

        private void ShowOptions(bool isShowingOptions)
        {
            if (!isShowingOptions) GameSettings.Save();

            mainPanel.SetActive(!isShowingOptions);
            if (verseText) verseText.SetActive(!isShowingOptions);
            optionsPanel.SetActive(isShowingOptions);

            //Keep something selected so a gamepad or keyboard can navigate.
            var firstSelected = isShowingOptions ? masterVolumeSlider.gameObject : playButton.gameObject;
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
