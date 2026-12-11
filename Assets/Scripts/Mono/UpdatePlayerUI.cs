using System.Collections.Generic;
using Component;
using Component.NPCs;
using Mono.UI;
using TMPro;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Mono
{
    /// <summary>
    /// One player's HUD: score, Elisha's marker, the devour and jump prompts, and score pop-ups.
    /// The layout is built by Tools > 2 Kings > Build UI (UIBuilder) and can be tweaked in the prefab.
    /// </summary>
    public class UpdatePlayerUI : MonoBehaviour
    {
        [SerializeField] private Camera playerCamera;
        [SerializeField] private Image elishaFace;

        [Header("Score")]
        [Tooltip("Moved to the outer top corner of this player's view.")]
        [SerializeField] private RectTransform scorePanel;
        [SerializeField] private TextMeshProUGUI scoreText;
        [SerializeField] private TextMeshProUGUI playerLabel;
        [Tooltip("Tinted with this player's color.")]
        [SerializeField] private Graphic[] playerColored;

        [Header("Prompts")]
        [SerializeField] private GameObject devourPrompt;
        [SerializeField] private Image devourRing;
        [SerializeField] private TextMeshProUGUI devourSecondsText;
        [SerializeField] private GameObject jumpPrompt;
        [SerializeField] private TextMeshProUGUI jumpCooldownText;

        [Header("Score pop-ups")]
        [Tooltip("Copied for every pop-up. Kept inactive.")]
        [SerializeField] private TextMeshProUGUI popupTemplate;
        [SerializeField] private float popupDuration = 1.1f;
        [SerializeField] private float popupRise = 140f;
        [SerializeField] private float popupHeightAboveBear = 2.8f;

        [Header("Elisha marker")]
        [Tooltip("Points from the marker toward Elisha while he is off screen.")]
        [SerializeField] private RectTransform elishaArrow;
        [Tooltip("Pulses red behind the face while children are mocking him.")]
        [SerializeField] private Image elishaMockedRing;
        [Tooltip("Under the face while children are mocking him: MOCKED! or MOCKED BY 3!")]
        [SerializeField] private GameObject mockedLabel;
        [SerializeField] private TextMeshProUGUI mockedText;
        [Tooltip("How far in from each edge of this player's view the marker stays, as a fraction of the view. " +
                 "The top is larger so the marker stays clear of the faith bar.")]
        [SerializeField] private float edgeMarginSides = 0.06f;
        [SerializeField] private float edgeMarginBottom = 0.14f;
        [SerializeField] private float edgeMarginTop = 0.22f;

        private struct Popup
        {
            public TextMeshProUGUI Text;
            public Vector2 Start;
            public float StartTime;
        }

        private readonly List<Popup> _popups = new();
        private readonly Stack<TextMeshProUGUI> _popupPool = new();

        private RectTransform _playerUICanvasRect;
        private Camera _uiCamera;
        private PlayerReferenceStorage _playerRef;
        private Rect _lastViewportRect;
        private EntityManager _entityManager;
        private EntityQuery _elishaQuery;
        private EntityQuery _mockingQuery;
        private Color _playerColor;
        private PlayerScore _lastScore;
        private bool _hasScore;
        private int _shownSecondsLeft = -1;
        private int _shownCooldownTenths = -1;
        private int _shownMocking = -1;

        private void Awake()
        {
            var canvas = elishaFace.canvas;
            _playerUICanvasRect = (RectTransform)canvas.transform;
            _uiCamera = canvas.worldCamera;
            _playerRef = GetComponentInParent<PlayerReferenceStorage>();

            if (elishaArrow) elishaArrow.gameObject.SetActive(false);
            if (devourPrompt) devourPrompt.SetActive(false);
            if (jumpPrompt) jumpPrompt.SetActive(false);
            if (popupTemplate) popupTemplate.gameObject.SetActive(false);
        }

        private void Start()
        {
            _entityManager = World.DefaultGameObjectInjectionWorld.EntityManager;
            _elishaQuery = _entityManager.CreateEntityQuery(
                new EntityQueryBuilder(Allocator.Temp)
                .WithAll<LocalTransform, ElishaFaith>());
            _mockingQuery = _entityManager.CreateEntityQuery(
                new EntityQueryBuilder(Allocator.Temp)
                .WithAll<ChildTag, AttackFlag>());

            ApplyPlayerColor();
        }

        private void Update()
        {
            MatchViewportToPlayerCamera();
            MoveElishaFaceOverElisha();
            UpdateScore();
            UpdateDevour();
            UpdateJumpCooldown();
            AnimatePopups();
        }

        private void ApplyPlayerColor()
        {
            var playerInput = GetComponentInParent<PlayerInput>();
            var playerIndex = playerInput ? playerInput.playerIndex : 0;
            _playerColor = UITheme.Current.GetPlayerColor(playerIndex);

            if (playerLabel) playerLabel.text = $"P{playerIndex + 1}";
            if (playerColored == null) return;
            foreach (var graphic in playerColored)
                if (graphic) graphic.color = _playerColor;
        }

        private bool TryGetBear(out Entity bear)
        {
            bear = _playerRef ? _playerRef.Character : Entity.Null;
            return _playerRef && _entityManager.Exists(bear);
        }

        private void UpdateScore()
        {
            if (!TryGetBear(out var bear) || !_entityManager.HasComponent<PlayerScore>(bear)) return;

            var score = _entityManager.GetComponentData<PlayerScore>(bear);
            if (_hasScore && score.Score == _lastScore.Score) return;

            if (scoreText) scoreText.text = score.Score.ToString("N0");
            if (_hasScore) ShowScorePopup(bear, score, _lastScore);

            _lastScore = score;
            _hasScore = true;
        }

        private void UpdateDevour()
        {
            if (!devourPrompt || !TryGetBear(out var bear) || !_entityManager.HasComponent<BearDevour>(bear)) return;

            var devour = _entityManager.GetComponentData<BearDevour>(bear);
            var timeLeft = (float)(devour.ExpireTime - World.DefaultGameObjectInjectionWorld.Time.ElapsedTime);
            var isHolding = devour.HasChild && timeLeft > 0f;

            devourPrompt.SetActive(isHolding);
            if (!isHolding)
            {
                _shownSecondsLeft = -1;
                return;
            }

            if (devourRing) devourRing.fillAmount = devour.HoldTime > 0f ? timeLeft / devour.HoldTime : 0f;

            var secondsLeft = Mathf.CeilToInt(timeLeft);
            if (secondsLeft == _shownSecondsLeft || !devourSecondsText) return;
            _shownSecondsLeft = secondsLeft;
            devourSecondsText.text = secondsLeft.ToString();
        }

        /// <summary>
        /// A slam locks the bear's jump for a moment after it lands. Show how long is left, to a tenth of a second.
        /// </summary>
        private void UpdateJumpCooldown()
        {
            if (!jumpPrompt || !TryGetBear(out var bear) || !_entityManager.HasComponent<BearSlam>(bear)) return;

            var slam = _entityManager.GetComponentData<BearSlam>(bear);
            var timeLeft = slam.JumpLockedUntil - World.DefaultGameObjectInjectionWorld.Time.ElapsedTime;
            var tenthsLeft = timeLeft > 0d ? Mathf.CeilToInt((float)timeLeft * 10f) : 0;
            if (tenthsLeft == _shownCooldownTenths) return;

            _shownCooldownTenths = tenthsLeft;
            jumpPrompt.SetActive(tenthsLeft > 0);
            if (jumpCooldownText) jumpCooldownText.text = $"Jump in {tenthsLeft / 10f:0.0}s";
        }

        /// <summary>
        /// "+150 SLAM!" over the bear. The kind of attack is worked out from the points per kill.
        /// </summary>
        private void ShowScorePopup(Entity bear, in PlayerScore score, in PlayerScore last)
        {
            if (!popupTemplate) return;

            var points = score.Score - last.Score;
            var kills = score.Kills - last.Kills;
            var barriers = score.BarriersBroken - last.BarriersBroken;
            if (points <= 0) return;

            var label = GetPopupLabel(points, kills, barriers);
            var popup = _popupPool.Count > 0 ? _popupPool.Pop() : Instantiate(popupTemplate, popupTemplate.transform.parent);
            popup.gameObject.SetActive(true);
            popup.text = $"+{points:N0}<size=70%>\n{label}</size>";
            popup.color = _playerColor;

            var bearPosition = (Vector3)_entityManager.GetComponentData<LocalTransform>(bear).Position;
            var start = WorldToCanvas(bearPosition + Vector3.up * popupHeightAboveBear, out _);
            //Spread pop-ups that land on the same frame so they don't stack on each other.
            start.x += (_popups.Count % 3 - 1) * 70f;

            _popups.Add(new Popup { Text = popup, Start = start, StartTime = Time.time });
        }

        private static string GetPopupLabel(int points, int kills, int barriers)
        {
            if (barriers > 0) return barriers > 1 ? $"BARRIERS x{barriers}!" : "SMASHED!";
            if (kills <= 0) return string.Empty;

            var name = (points / kills) switch
            {
                ScoreValues.SwipeKill => "SWIPE",
                ScoreValues.SlamKill => "SLAM",
                ScoreValues.DevourKill => "CHOMP",
                ScoreValues.ProjectileKill => "CHILD CANNON",
                _ => "MAULED"
            };
            return kills > 1 ? $"{name} x{kills}!" : $"{name}!";
        }

        private void AnimatePopups()
        {
            for (var i = _popups.Count - 1; i >= 0; i--)
            {
                var popup = _popups[i];
                var t = (Time.time - popup.StartTime) / popupDuration;
                if (t >= 1f)
                {
                    popup.Text.gameObject.SetActive(false);
                    _popupPool.Push(popup.Text);
                    _popups.RemoveAt(i);
                    continue;
                }

                //Pop in big, settle, then drift up and fade out.
                var scale = t < 0.12f ? Mathf.Lerp(0.4f, 1.25f, t / 0.12f) : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((t - 0.12f) / 0.15f));
                popup.Text.rectTransform.localScale = Vector3.one * scale;
                popup.Text.rectTransform.anchoredPosition = popup.Start + Vector2.up * (popupRise * (1f - (1f - t) * (1f - t)));
                popup.Text.alpha = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
            }
        }

        /// <summary>
        /// Position on this player's canvas, measured from its middle. Mirrored when behind the camera.
        /// </summary>
        private Vector2 WorldToCanvas(Vector3 worldPosition, out bool isBehind)
        {
            var viewPoint = playerCamera.WorldToViewportPoint(worldPosition);
            isBehind = viewPoint.z < 0f;
            var offset = new Vector2(viewPoint.x - 0.5f, viewPoint.y - 0.5f);
            if (isBehind) offset = -offset;
            var canvasSize = _playerUICanvasRect.sizeDelta;
            return new Vector2(offset.x * canvasSize.x, offset.y * canvasSize.y);
        }

        /// <summary>
        /// The UI camera is an overlay in the player camera's stack, so it is drawn inside the player's
        /// split-screen viewport, but the canvas lays itself out from the UI camera's own rect. Without
        /// this the HUD is laid out for the whole screen and squeezed into the player's half.
        /// </summary>
        private void MatchViewportToPlayerCamera()
        {
            var viewportRect = playerCamera.rect;
            if (viewportRect == _lastViewportRect) return;
            _lastViewportRect = viewportRect;

            if (_uiCamera) _uiCamera.rect = viewportRect;
            PlaceScoreInOuterCorner(viewportRect);
        }

        /// <summary>
        /// The shared faith bar sits at the top center of the whole screen, over the inner top corners
        /// of the split-screen views, so the score goes in the corner nearest the screen's edge.
        /// </summary>
        private void PlaceScoreInOuterCorner(Rect viewportRect)
        {
            if (!scorePanel) return;

            var isLeftView = viewportRect.center.x < 0.5f;
            var anchor = new Vector2(isLeftView ? 0f : 1f, 1f);
            scorePanel.anchorMin = anchor;
            scorePanel.anchorMax = anchor;
            scorePanel.pivot = anchor;
            scorePanel.anchoredPosition = new Vector2(isLeftView ? 32f : -32f, -28f);
        }

        /// <summary>
        /// Keeps Elisha's face over his head while he is in view. When he is off screen or behind the
        /// camera, the face stays at the edge of the view nearest him, with an arrow pointing his way.
        /// </summary>
        private void MoveElishaFaceOverElisha()
        {
            //Elisha is missing while the subscene is still loading, and after a game over.
            if (!_elishaQuery.TryGetSingleton<LocalTransform>(out var elishaTransform))
            {
                elishaFace.gameObject.SetActive(false);
                return;
            }
            elishaFace.gameObject.SetActive(true);
            PulseMockedRing();

            var elishaPos = (Vector3)elishaTransform.Position + Vector3.up * 4f;
            var position = WorldToCanvas(elishaPos, out var isBehind);
            var canvasSize = _playerUICanvasRect.sizeDelta;
            var offset = new Vector2(position.x / canvasSize.x, position.y / canvasSize.y);

            var minX = edgeMarginSides - 0.5f;
            var maxX = 0.5f - edgeMarginSides;
            var minY = edgeMarginBottom - 0.5f;
            var maxY = 0.5f - edgeMarginTop;

            var isOffScreen = isBehind || offset.x < minX || offset.x > maxX || offset.y < minY || offset.y > maxY;
            if (isOffScreen)
            {
                //Behind the camera he may project onto the middle of the view, so push him to the edge.
                if (offset.sqrMagnitude < 0.0001f) offset = Vector2.down;
                var scaleX = offset.x > 0f ? maxX / offset.x : offset.x < 0f ? minX / offset.x : float.MaxValue;
                var scaleY = offset.y > 0f ? maxY / offset.y : offset.y < 0f ? minY / offset.y : float.MaxValue;
                var scale = Mathf.Min(scaleX, scaleY);
                if (isBehind || scale < 1f) offset *= scale;
            }

            var facePosition = new Vector2(offset.x * canvasSize.x, offset.y * canvasSize.y);
            elishaFace.rectTransform.anchoredPosition = facePosition;
            KeepMockedLabelInView(facePosition.x, canvasSize.x);

            if (!elishaArrow) return;
            elishaArrow.gameObject.SetActive(isOffScreen);
            if (!isOffScreen) return;

            //Point the arrow from the middle of the view toward Elisha, just outside the face.
            var direction = facePosition.normalized;
            var faceRadius = elishaFace.rectTransform.rect.width * 0.5f;
            elishaArrow.anchoredPosition = direction * (faceRadius + elishaArrow.rect.height * 0.35f);
            elishaArrow.localRotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.up, direction));
        }

        /// <summary>
        /// The label is wider than the face, so near the side of the view it slides inward to stay readable.
        /// </summary>
        private void KeepMockedLabelInView(float faceX, float canvasWidth)
        {
            if (!mockedLabel) return;
            var label = (RectTransform)mockedLabel.transform;
            var limit = canvasWidth * 0.5f - label.rect.width * 0.5f - 12f;
            var labelX = Mathf.Clamp(faceX, -limit, limit);
            label.anchoredPosition = new Vector2(labelX - faceX, label.anchoredPosition.y);
        }

        /// <summary>
        /// Red ring and label on Elisha's marker while children are mocking him. It moves with him,
        /// so it never sits on top of the fixed parts of the HUD.
        /// </summary>
        private void PulseMockedRing()
        {
            var mocking = _mockingQuery.CalculateEntityCount();
            var isMocked = mocking > 0;
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 8f);

            if (elishaMockedRing)
            {
                elishaMockedRing.enabled = isMocked;
                elishaMockedRing.rectTransform.localScale = Vector3.one * (1.05f + 0.12f * pulse);
                var color = UITheme.Current.danger;
                color.a = 0.55f + 0.45f * pulse;
                elishaMockedRing.color = color;
            }

            if (!mockedLabel) return;
            if (isMocked) mockedLabel.transform.localScale = Vector3.one * (1f + 0.06f * pulse);
            if (mocking == _shownMocking) return;

            _shownMocking = mocking;
            mockedLabel.SetActive(isMocked);
            if (mockedText) mockedText.text = mocking > 1 ? $"MOCKED BY {mocking}!" : "MOCKED!";
        }
    }
}
