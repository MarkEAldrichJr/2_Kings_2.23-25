using System.Globalization;
using TMPro;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Mono
{
    public class RestartGame : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI timerText;
        [SerializeField] private TextMeshProUGUI promptText;
        [SerializeField] private float timer;
        [SerializeField] private string sceneToLoad = "MainMenu";
        [SerializeField] private string tryAgainScene = "MainGameScene";

        private float _timeLeft;
        private string _timeWritten;
        private string _timeLastFrame;
        private bool _isReadyForInput;

        private void Awake()
        {
            _timeLeft = timer;
            _isReadyForInput = false;
            timerText.text = timer.ToString(CultureInfo.InvariantCulture);

            promptText.gameObject.SetActive(false);
            timerText.gameObject.SetActive(true);
        }

        private void Update()
        {
            if (CheckReadyForInput())
                ActOnInput();
        }

        private bool CheckReadyForInput()
        {
            if (!_isReadyForInput)
            {
                _timeLeft -= Time.deltaTime;
                _timeWritten = math.round(_timeLeft).ToString(CultureInfo.InvariantCulture);
                
                if (_timeWritten != _timeLastFrame)
                {
                    timerText.text = _timeWritten;
                    _timeLastFrame = _timeWritten;
                }

                if (_timeLeft > 0)
                {
                    _isReadyForInput = false;
                    return false;
                }

                _isReadyForInput = true;
                promptText.gameObject.SetActive(true);
                timerText.gameObject.SetActive(false);
            }
            return true;
        }

        /// <summary>
        /// A / Space / Enter plays again straight away. B / Esc goes back to the main menu.
        /// </summary>
        private void ActOnInput()
        {
            var keyboard = Keyboard.current;
            var tryAgain = keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame);
            var toMenu = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;

            foreach (var gamepad in Gamepad.all)
            {
                tryAgain |= gamepad.buttonSouth.wasPressedThisFrame || gamepad.startButton.wasPressedThisFrame;
                toMenu |= gamepad.buttonEast.wasPressedThisFrame;
            }

            if (tryAgain) SceneManager.LoadScene(tryAgainScene);
            else if (toMenu) LoadNextScene();
        }
        
        private void LoadNextScene() => SceneManager.LoadScene(sceneToLoad);
    }
}