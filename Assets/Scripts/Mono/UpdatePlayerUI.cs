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

        private RectTransform _playerUICanvasRect;
        private PlayerReferenceStorage _playerRef;
        private EntityManager _entityManager;
        private EntityQuery _elishaQuery;
        private int _shownScore = -1;
        private int _shownSecondsLeft = -1;

        private void Awake()
        {
            _playerUICanvasRect = elishaFace.canvas.GetComponent<RectTransform>();
            _playerRef = GetComponentInParent<PlayerReferenceStorage>();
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
            MoveElishaFaceOverElisha();
            UpdateScoreAndDevour();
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

        private void MoveElishaFaceOverElisha()
        {
            //Elisha is missing while the subscene is still loading, and after a game over.
            if (!_elishaQuery.TryGetSingleton<LocalTransform>(out var elishaTransform))
            {
                elishaFace.gameObject.SetActive(false);
                return;
            }

            var elishaPos = elishaTransform.Position;
            elishaPos.y += 4f;


            var elishaViewPoint = playerCamera.WorldToViewportPoint(elishaPos);


            if (elishaViewPoint.z < 0)
            {
                elishaFace.gameObject.SetActive(false);
                return;
            }
            elishaFace.gameObject.SetActive(true);

            var canvasSize = _playerUICanvasRect.sizeDelta;

            var localPos = new Vector2(
                (elishaViewPoint.x - 0.5f) * canvasSize.x,
                (elishaViewPoint.y - 0.5f) * canvasSize.y
            );

            elishaFace.rectTransform.anchoredPosition = localPos;
        }
    }
}
