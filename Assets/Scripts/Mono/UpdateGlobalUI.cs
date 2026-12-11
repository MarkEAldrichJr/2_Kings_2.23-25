using Component;
using Mono.UI;
using TMPro;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace Mono
{
    /// <summary>
    /// The HUD all players share: Elisha's faith bar, the low-faith warning and the count of
    /// children mauled. The layout is built by Tools > 2 Kings > Build UI (UIBuilder).
    /// </summary>
    public class UpdateGlobalUI : MonoBehaviour
    {
        [Tooltip("Hidden until the first player joins, so it stays off the join screen.")]
        [SerializeField] private GameObject hudRoot;

        [Header("Faith bar")]
        [SerializeField] private Slider faithSlider;
        [SerializeField] private Image sliderImage;
        [Tooltip("Below this share of faith the bar pulses red and the screen edges darken.")]
        [SerializeField] [Range(0f, 1f)] private float lowFaith = 0.25f;
        [Tooltip("Full-screen darkening at the edges while faith is low.")]
        [SerializeField] private Image lowFaithVignette;

        [Header("Children mauled")]
        [SerializeField] private TextMeshProUGUI killCountText;

        private EntityQuery _faithQuery;
        private EntityQuery _scoreQuery;
        private int _shownKills = -1;

        private void Awake()
        {
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;
            if (lowFaithVignette) lowFaithVignette.enabled = false;
        }

        private void Start()
        {
            var entityManager = World.DefaultGameObjectInjectionWorld.EntityManager;
            _faithQuery = entityManager.CreateEntityQuery(new EntityQueryBuilder(Allocator.Temp).WithAll<ElishaFaith>());
            _scoreQuery = entityManager.CreateEntityQuery(new EntityQueryBuilder(Allocator.Temp).WithAll<PlayerScore>());
        }

        private void LateUpdate()
        {
            var hasPlayers = !_scoreQuery.IsEmpty;
            if (hudRoot && hudRoot.activeSelf != hasPlayers) hudRoot.SetActive(hasPlayers);
            if (!hasPlayers) return;

            UpdateFaith();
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

        private void UpdateKillCount()
        {
            if (!killCountText) return;

            var kills = 0;
            var scores = _scoreQuery.ToComponentDataArray<PlayerScore>(Allocator.Temp);
            foreach (var score in scores) kills += score.Kills;
            if (kills == _shownKills) return;

            _shownKills = kills;
            var count = UITheme.Current.Highlight(kills.ToString("N0"));
            killCountText.text = kills == 1 ? $"{count} child mauled" : $"{count} children mauled";
        }
    }
}
