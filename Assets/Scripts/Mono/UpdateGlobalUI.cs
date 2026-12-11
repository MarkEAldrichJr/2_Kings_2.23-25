using Component;
using Component.NPCs;
using Mono.UI;
using TMPro;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace Mono
{
    /// <summary>
    /// The HUD all players share: Elisha's faith bar, the low-faith warning, the mocking warning and
    /// the count of children mauled. The layout is built by Tools > 2 Kings > Build UI (UIBuilder).
    /// </summary>
    public class UpdateGlobalUI : MonoBehaviour
    {
        //Children in 2 Kings 2:24.
        private const int ChildrenInTheVerse = 42;

        [Tooltip("Hidden until the first player joins, so it stays off the join screen.")]
        [SerializeField] private GameObject hudRoot;

        [Header("Faith bar")]
        [SerializeField] private Slider faithSlider;
        [SerializeField] private Image sliderImage;
        [Tooltip("Below this share of faith the bar pulses red and the screen edges darken.")]
        [SerializeField] [Range(0f, 1f)] private float lowFaith = 0.25f;
        [Tooltip("Full-screen darkening at the edges while faith is low.")]
        [SerializeField] private Image lowFaithVignette;
        [Tooltip("Shown on the faith bar while children are mocking Elisha.")]
        [SerializeField] private GameObject mockedTag;
        [SerializeField] private TextMeshProUGUI mockedText;

        [Header("Children mauled")]
        [SerializeField] private TextMeshProUGUI killCountText;

        private EntityQuery _faithQuery;
        private EntityQuery _mockingQuery;
        private EntityQuery _scoreQuery;
        private int _shownKills = -1;
        private int _shownMocking = -1;

        private void Awake()
        {
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;
            if (lowFaithVignette) lowFaithVignette.enabled = false;
            if (mockedTag) mockedTag.SetActive(false);
        }

        private void Start()
        {
            var entityManager = World.DefaultGameObjectInjectionWorld.EntityManager;
            _faithQuery = entityManager.CreateEntityQuery(new EntityQueryBuilder(Allocator.Temp).WithAll<ElishaFaith>());
            _mockingQuery = entityManager.CreateEntityQuery(new EntityQueryBuilder(Allocator.Temp).WithAll<ChildTag, AttackFlag>());
            _scoreQuery = entityManager.CreateEntityQuery(new EntityQueryBuilder(Allocator.Temp).WithAll<PlayerScore>());
        }

        private void LateUpdate()
        {
            var hasPlayers = !_scoreQuery.IsEmpty;
            if (hudRoot && hudRoot.activeSelf != hasPlayers) hudRoot.SetActive(hasPlayers);
            if (!hasPlayers) return;

            UpdateFaith();
            UpdateMocking();
            UpdateKillCount();
        }

        private void UpdateFaith()
        {
            if (!_faithQuery.TryGetSingleton<ElishaFaith>(out var faith)) return;

            var theme = UITheme.Current;
            var faithRatio = Mathf.Clamp01(faith.CurrentFaith / faith.FaithMax);
            faithSlider.value = faithRatio;

            var isLow = faithRatio < lowFaith;
            //Pulses faster the closer faith gets to nothing.
            var pulse = isLow ? 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(12f, 5f, faithRatio / lowFaith)) : 0f;
            sliderImage.color = isLow ? Color.Lerp(theme.gold, theme.danger, 0.4f + 0.6f * pulse) : theme.gold;

            if (!lowFaithVignette) return;
            lowFaithVignette.enabled = isLow;
            if (!isLow) return;

            var color = theme.danger;
            color.a = Mathf.Lerp(0.25f, 0.6f, 1f - faithRatio / lowFaith) * (0.75f + 0.25f * pulse);
            lowFaithVignette.color = color;
        }

        private void UpdateMocking()
        {
            if (!mockedTag) return;
            if (mockedTag.activeSelf) mockedTag.transform.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(Time.time * 9f));

            var mocking = _mockingQuery.CalculateEntityCount();
            if (mocking == _shownMocking) return;
            _shownMocking = mocking;

            mockedTag.SetActive(mocking > 0);
            if (mockedText) mockedText.text = mocking > 1 ? $"MOCKED BY {mocking}!" : "MOCKED!";
        }

        private void UpdateKillCount()
        {
            if (!killCountText) return;

            var kills = 0;
            var scores = _scoreQuery.ToComponentDataArray<PlayerScore>(Allocator.Temp);
            foreach (var score in scores) kills += score.Kills;
            if (kills == _shownKills) return;

            _shownKills = kills;
            var theme = UITheme.Current;
            killCountText.text = kills >= ChildrenInTheVerse
                ? $"{theme.Highlight(kills.ToString())} of {ChildrenInTheVerse} children mauled. Scripture fulfilled!"
                : $"{theme.Highlight(kills.ToString())} of {ChildrenInTheVerse} children mauled";
        }
    }
}
