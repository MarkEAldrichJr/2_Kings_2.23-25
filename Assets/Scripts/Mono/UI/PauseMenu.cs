using Authoring;
using Component;
using Component.NPCs;
using TMPro;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Mono.UI
{
    /// <summary>
    /// Esc or Start pauses the game. Any keyboard or gamepad can then move through the buttons,
    /// so it works whoever pressed Start; the mouse can click them too. Pausing stops time, which
    /// also stops the ECS world and the ragdolls.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        private enum Choice { Resume, Restart, MainMenu, Quit }

        [SerializeField] private GameObject menuRoot;
        [Tooltip("In the same order as the choices: Resume, Restart, Main menu, Quit.")]
        [SerializeField] private Button[] buttons;
        [SerializeField] private string mainMenuScene = "MainMenu";

        private const float StickThreshold = 0.5f;

        private static int _resumedFrame = -10;
        private int _selected;
        private bool _stickWasHeld;

        public static bool IsPaused { get; private set; }

        /// <summary>
        /// True while paused and on the frame the game resumes, so the button that closed the menu
        /// doesn't also make a bear jump or attack.
        /// </summary>
        public static bool BlocksGameplayInput => IsPaused || Time.frameCount - _resumedFrame <= 1;

        private void Awake()
        {
            menuRoot.SetActive(false);
            for (var i = 0; i < buttons.Length; i++)
            {
                var choice = (Choice)i;
                buttons[i].onClick.AddListener(() => Choose(choice));
            }
        }

        private void OnDestroy()
        {
            if (IsPaused) SetPaused(false);
        }

        private void Update()
        {
            if (WasPausePressed())
            {
                SetPaused(!IsPaused);
                return;
            }
            if (!IsPaused) return;

            if (WasBackPressed())
            {
                SetPaused(false);
                return;
            }

            var move = GetVerticalMove();
            if (move != 0) Select((_selected + move + buttons.Length) % buttons.Length);
            if (WasConfirmPressed()) Choose((Choice)_selected);
        }

        private void SetPaused(bool isPaused)
        {
            IsPaused = isPaused;
            if (!isPaused) _resumedFrame = Time.frameCount;

            menuRoot.SetActive(isPaused);
            Time.timeScale = isPaused ? 0f : 1f;
            AudioListener.pause = isPaused;
            Cursor.visible = isPaused;
            Cursor.lockState = isPaused ? CursorLockMode.None : CursorLockMode.Locked;

            if (isPaused) Select(0);
        }

        /// <summary>
        /// The keyboard and gamepad highlight. The mouse uses the buttons' own hover color on top of it.
        /// </summary>
        private void Select(int index)
        {
            _selected = index;
            var theme = UITheme.Current;
            for (var i = 0; i < buttons.Length; i++)
            {
                var isSelected = i == index;
                if (buttons[i].targetGraphic) buttons[i].targetGraphic.color = isSelected ? theme.gold : theme.brown;
                var label = buttons[i].GetComponentInChildren<TMP_Text>();
                if (label) label.color = isSelected ? theme.panel : theme.text;
            }
        }

        private void Choose(Choice choice)
        {
            switch (choice)
            {
                case Choice.Resume:
                    SetPaused(false);
                    break;
                case Choice.Restart:
                    SetPaused(false);
                    EndRun();
                    SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                    break;
                case Choice.MainMenu:
                    SetPaused(false);
                    EndRun();
                    SceneManager.LoadScene(mainMenuScene);
                    break;
                case Choice.Quit:
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                    break;
            }
        }

        /// <summary>
        /// The ECS world outlives the scene. Bears and spawned children would carry over into the next
        /// run, so they are killed the same way a game over kills them.
        /// </summary>
        private static void EndRun()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world is not { IsCreated: true }) return;

            using var query = world.EntityManager.CreateEntityQuery(new EntityQueryBuilder(Allocator.Temp)
                .WithAny<AnimatorRefComponent, AnimationGameObjectPrefab>()
                .WithNone<KillTag>());
            world.EntityManager.AddComponent<KillTag>(query);
        }

        private static bool WasPausePressed()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !IsPaused) return true;
            foreach (var gamepad in Gamepad.all)
                if (gamepad.startButton.wasPressedThisFrame) return true;
            return false;
        }

        private static bool WasBackPressed()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) return true;
            foreach (var gamepad in Gamepad.all)
                if (gamepad.buttonEast.wasPressedThisFrame) return true;
            return false;
        }

        private static bool WasConfirmPressed()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame))
                return true;
            foreach (var gamepad in Gamepad.all)
                if (gamepad.buttonSouth.wasPressedThisFrame) return true;
            return false;
        }

        /// <summary>
        /// -1 for up, 1 for down. The stick counts once per push, like the d-pad.
        /// </summary>
        private int GetVerticalMove()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (Pressed(keyboard.upArrowKey) || Pressed(keyboard.wKey)) return -1;
                if (Pressed(keyboard.downArrowKey) || Pressed(keyboard.sKey)) return 1;
            }

            var stick = 0f;
            foreach (var gamepad in Gamepad.all)
            {
                if (Pressed(gamepad.dpad.up)) return -1;
                if (Pressed(gamepad.dpad.down)) return 1;
                if (Mathf.Abs(gamepad.leftStick.y.ReadValue()) > Mathf.Abs(stick)) stick = gamepad.leftStick.y.ReadValue();
            }

            var isHeld = Mathf.Abs(stick) > StickThreshold;
            var move = isHeld && !_stickWasHeld ? (stick > 0f ? -1 : 1) : 0;
            _stickWasHeld = isHeld;
            return move;
        }

        private static bool Pressed(ButtonControl button) => button.wasPressedThisFrame;
    }
}
