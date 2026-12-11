using Component;
using TMPro;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.UI;

namespace Mono
{
    public class UpdatePlayerUI : MonoBehaviour
    {
        [SerializeField] private Camera playerCamera;
        [SerializeField] private Image elishaFace;
        [SerializeField] private TextMeshProUGUI scoreText;
        [Tooltip("Shows the countdown while the bear is holding a devoured child.")]
        [SerializeField] private TextMeshProUGUI devourText;
        [Tooltip("Counts down while the bear cannot jump after a slam. Copied from the devour text if empty.")]
        [SerializeField] private TextMeshProUGUI jumpCooldownText;

        [Header("Elisha marker")]
        [Tooltip("Points from the marker toward Elisha while he is off screen. Made at runtime if empty.")]
        [SerializeField] private RectTransform elishaArrow;
        [Tooltip("How far in from each edge of this player's view the marker stays, as a fraction of the view. " +
                 "The top is larger so the marker stays clear of the faith bar.")]
        [SerializeField] private float edgeMarginSides = 0.06f;
        [SerializeField] private float edgeMarginBottom = 0.08f;
        [SerializeField] private float edgeMarginTop = 0.16f;

        private Canvas _playerUICanvas;
        private RectTransform _playerUICanvasRect;
        private Camera _uiCamera;
        private PlayerReferenceStorage _playerRef;
        private Rect _lastViewportRect;
        private EntityManager _entityManager;
        private EntityQuery _elishaQuery;
        private int _shownScore = -1;
        private int _shownSecondsLeft = -1;
        private int _shownCooldownTenths = -1;

        private void Awake()
        {
            _playerUICanvas = elishaFace.canvas;
            _playerUICanvasRect = _playerUICanvas.GetComponent<RectTransform>();
            _uiCamera = _playerUICanvas.worldCamera;
            _playerRef = GetComponentInParent<PlayerReferenceStorage>();
            if (!elishaArrow) elishaArrow = CreateArrow();
            if (!jumpCooldownText && devourText) jumpCooldownText = CreateJumpCooldownText();
            elishaArrow.gameObject.SetActive(false);
        }

        private void Start()
        {
            _entityManager = World.DefaultGameObjectInjectionWorld.EntityManager;
            _elishaQuery = _entityManager.CreateEntityQuery(
                new EntityQueryBuilder(Allocator.Temp)
                .WithAll<LocalTransform, ElishaFaith>());
        }

        private void Update()
        {
            MatchViewportToPlayerCamera();
            MoveElishaFaceOverElisha();
            UpdateScoreAndDevour();
            UpdateJumpCooldown();
        }

        private void UpdateScoreAndDevour()
        {
            if (!_playerRef || !_entityManager.Exists(_playerRef.Character)) return;
            var bear = _playerRef.Character;

            if (scoreText && _entityManager.HasComponent<PlayerScore>(bear))
            {
                var score = _entityManager.GetComponentData<PlayerScore>(bear).Score;
                if (score != _shownScore)
                {
                    _shownScore = score;
                    scoreText.text = $"Score  {score:N0}";
                }
            }

            if (devourText && _entityManager.HasComponent<BearDevour>(bear))
            {
                var devour = _entityManager.GetComponentData<BearDevour>(bear);
                var timeLeft = devour.ExpireTime - World.DefaultGameObjectInjectionWorld.Time.ElapsedTime;
                var secondsLeft = devour.HasChild ? Mathf.CeilToInt((float)timeLeft) : 0;
                if (secondsLeft == _shownSecondsLeft) return;

                _shownSecondsLeft = secondsLeft;
                devourText.text = secondsLeft > 0 ? $"Child loaded! Devour again to fire  ({secondsLeft})" : string.Empty;
            }
        }

        /// <summary>
        /// A slam locks the bear's jump for a moment after it lands. Show how long is left, to a tenth of a second.
        /// </summary>
        private void UpdateJumpCooldown()
        {
            if (!jumpCooldownText || !_playerRef || !_entityManager.Exists(_playerRef.Character)) return;
            if (!_entityManager.HasComponent<BearSlam>(_playerRef.Character)) return;

            var slam = _entityManager.GetComponentData<BearSlam>(_playerRef.Character);
            var timeLeft = slam.JumpLockedUntil - World.DefaultGameObjectInjectionWorld.Time.ElapsedTime;
            var tenthsLeft = timeLeft > 0d ? Mathf.CeilToInt((float)timeLeft * 10f) : 0;
            if (tenthsLeft == _shownCooldownTenths) return;

            _shownCooldownTenths = tenthsLeft;
            jumpCooldownText.text = tenthsLeft > 0 ? $"Jump ready in  {tenthsLeft / 10f:0.0}s" : string.Empty;
        }

        /// <summary>
        /// Same font and size as the devour prompt, one line above it.
        /// </summary>
        private TextMeshProUGUI CreateJumpCooldownText()
        {
            var text = Instantiate(devourText, devourText.transform.parent);
            text.name = "Jump Cooldown Text";
            text.text = string.Empty;
            text.rectTransform.anchoredPosition += new Vector2(0f, devourText.rectTransform.rect.height);
            return text;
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
            if (!scoreText) return;

            var isLeftView = viewportRect.center.x < 0.5f;
            var rect = scoreText.rectTransform;
            var anchor = new Vector2(isLeftView ? 0f : 1f, 1f);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = new Vector2(isLeftView ? 40f : -40f, -30f);
            scoreText.horizontalAlignment = isLeftView ? HorizontalAlignmentOptions.Left : HorizontalAlignmentOptions.Right;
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

            var elishaPos = elishaTransform.Position;
            elishaPos.y += 4f;
            var viewPoint = playerCamera.WorldToViewportPoint(elishaPos);

            //Offset from the middle of the view. Behind the camera the projection is mirrored.
            var offset = new Vector2(viewPoint.x - 0.5f, viewPoint.y - 0.5f);
            var isBehind = viewPoint.z < 0f;
            if (isBehind) offset = -offset;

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

            var canvasSize = _playerUICanvasRect.sizeDelta;
            elishaFace.rectTransform.anchoredPosition = new Vector2(offset.x * canvasSize.x, offset.y * canvasSize.y);

            elishaArrow.gameObject.SetActive(isOffScreen);
            if (!isOffScreen) return;

            //Point the arrow from the middle of the view toward Elisha, just outside the face.
            var direction = new Vector2(offset.x * canvasSize.x, offset.y * canvasSize.y).normalized;
            var faceRadius = elishaFace.rectTransform.rect.width * 0.5f;
            elishaArrow.anchoredPosition = direction * (faceRadius + elishaArrow.rect.height * 0.35f);
            elishaArrow.localRotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.up, direction));
        }

        /// <summary>
        /// A gold diamond tucked behind the face, so it reads as the face pointing at Elisha.
        /// </summary>
        private RectTransform CreateArrow()
        {
            var arrowRoot = new GameObject("Elisha Arrow", typeof(RectTransform)).GetComponent<RectTransform>();
            arrowRoot.SetParent(elishaFace.rectTransform, false);
            arrowRoot.SetAsFirstSibling();
            arrowRoot.sizeDelta = new Vector2(44f, 44f);

            var diamond = new GameObject("Diamond", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            diamond.SetParent(arrowRoot, false);
            diamond.sizeDelta = new Vector2(36f, 36f);
            diamond.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var image = diamond.GetComponent<Image>();
            image.color = new Color(0.95f, 0.78f, 0.3f);
            image.raycastTarget = false;

            return arrowRoot;
        }
    }
}
