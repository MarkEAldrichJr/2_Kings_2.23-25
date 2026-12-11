using System.Collections.Generic;
using Authoring;
using Authoring.Elisha;
using Component;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace Mono.UI
{
    /// <summary>
    /// A strip under the faith bar showing how far along the trail Elisha is, the barriers still
    /// ahead of him and the city gate at the end. Announces the gate when it rises at halfway.
    /// </summary>
    public class TrailProgressUI : MonoBehaviour
    {
        [Tooltip("The line the markers sit on. Markers are placed along its width.")]
        [SerializeField] private RectTransform track;
        [SerializeField] private Image trackFill;
        [SerializeField] private RectTransform elishaMarker;
        [SerializeField] private Image gateMarker;
        [Tooltip("Copied for each barrier on the trail. Kept inactive.")]
        [SerializeField] private Image barrierMarkerTemplate;
        [Tooltip("Barriers further than this from the trail are left off the strip.")]
        [SerializeField] private float maxBarrierDistanceFromTrail = 4f;

        [Header("Halfway announcement")]
        [Tooltip("\"You're halfway there!\", shown when Elisha reaches the halfway point.")]
        [FormerlySerializedAs("gateBanner")]
        [SerializeField] private CanvasGroup halfwayBanner;
        [SerializeField] private float bannerDuration = 4f;

        private readonly List<float3> _trailPoints = new();
        private readonly List<float> _distanceAlong = new();
        private readonly List<Entity> _trailEntities = new();
        private readonly Dictionary<Entity, Image> _barrierMarkers = new();

        private EntityManager _entityManager;
        private EntityQuery _elishaQuery;
        private EntityQuery _barrierQuery;
        private bool _isBuilt;
        private bool _gateWasUp;
        private float _bannerStartTime = -100f;

        private void Awake()
        {
            if (barrierMarkerTemplate) barrierMarkerTemplate.gameObject.SetActive(false);
            if (halfwayBanner) halfwayBanner.gameObject.SetActive(false);
        }

        private void Start()
        {
            _entityManager = World.DefaultGameObjectInjectionWorld.EntityManager;
            _elishaQuery = _entityManager.CreateEntityQuery(new EntityQueryBuilder(Allocator.Temp)
                .WithAll<FollowTrail, TrailMilestones, LocalTransform>());
            _barrierQuery = _entityManager.CreateEntityQuery(new EntityQueryBuilder(Allocator.Temp)
                .WithAll<ObstacleTag, HitsToKill, LocalToWorld, PhysicsCollider>());
        }

        private void LateUpdate()
        {
            //Elisha and the trail arrive with the entities subscene.
            if (_elishaQuery.IsEmpty) return;
            var elisha = _elishaQuery.GetSingletonEntity();
            var milestones = _entityManager.GetComponentData<TrailMilestones>(elisha);

            if (!_isBuilt) _isBuilt = TryBuildTrail(milestones);
            if (!_isBuilt) return;

            UpdateElisha(elisha);
            UpdateBarriers();
            UpdateGate(milestones.HasGateSpawned);
        }

        /// <summary>
        /// The trail is a loop of walking points. It starts after the last point and ends on it.
        /// </summary>
        private bool TryBuildTrail(in TrailMilestones milestones)
        {
            if (!_entityManager.Exists(milestones.LastPoint)) return false;

            var current = _entityManager.GetComponentData<WalkingPoint>(milestones.LastPoint).NextPoint;
            var total = 0f;
            while (_entityManager.Exists(current) && !_trailEntities.Contains(current))
            {
                var position = _entityManager.GetComponentData<LocalToWorld>(current).Position;
                if (_trailPoints.Count > 0) total += math.distance(_trailPoints[^1], position);

                _trailEntities.Add(current);
                _trailPoints.Add(position);
                _distanceAlong.Add(total);

                if (current == milestones.LastPoint) break;
                current = _entityManager.GetComponentData<WalkingPoint>(current).NextPoint;
            }

            if (_trailPoints.Count < 2 || total <= 0f) return false;

            BuildBarrierMarkers();
            return true;
        }

        private void BuildBarrierMarkers()
        {
            if (!barrierMarkerTemplate) return;

            var barriers = _barrierQuery.ToEntityArray(Allocator.Temp);
            foreach (var barrier in barriers)
            {
                var position = _entityManager.GetComponentData<LocalToWorld>(barrier).Position;
                var along = GetDistanceAlongTrail(position, out var distanceFromTrail);
                if (distanceFromTrail > maxBarrierDistanceFromTrail) continue;

                var marker = Instantiate(barrierMarkerTemplate, barrierMarkerTemplate.transform.parent);
                marker.gameObject.SetActive(true);
                marker.name = $"Barrier Marker {_barrierMarkers.Count}";
                marker.color = GetBarrierColor(barrier);
                PlaceOnTrack(marker.rectTransform, along / _distanceAlong[^1]);
                _barrierMarkers.Add(barrier, marker);
            }

            //Keep Elisha in front of the barrier markers.
            if (elishaMarker) elishaMarker.SetAsLastSibling();
        }

        private Color GetBarrierColor(Entity barrier)
        {
            var material = _entityManager.HasComponent<Barrier>(barrier)
                ? _entityManager.GetComponentData<Barrier>(barrier).Material
                : BarrierMaterial.Wood;
            return material switch
            {
                BarrierMaterial.Cobblestone => new Color(0.72f, 0.70f, 0.64f),
                BarrierMaterial.Stone => new Color(0.50f, 0.50f, 0.52f),
                _ => new Color(0.66f, 0.44f, 0.22f)
            };
        }

        private void UpdateElisha(Entity elisha)
        {
            var target = _entityManager.GetComponentData<FollowTrail>(elisha).Target;
            var index = _trailEntities.IndexOf(target);
            var along = 0f;

            //Between the point he left and the one he is heading for.
            if (index > 0)
            {
                var position = _entityManager.GetComponentData<LocalTransform>(elisha).Position;
                var from = _trailPoints[index - 1];
                var segment = _trailPoints[index] - from;
                var t = math.saturate(math.dot(position - from, segment) / math.max(math.lengthsq(segment), 0.0001f));
                along = math.lerp(_distanceAlong[index - 1], _distanceAlong[index], t);
            }

            var fraction = along / _distanceAlong[^1];
            if (elishaMarker) PlaceOnTrack(elishaMarker, fraction);
            if (trackFill) trackFill.fillAmount = fraction;
        }

        private void UpdateBarriers()
        {
            foreach (var (barrier, marker) in _barrierMarkers)
            {
                if (!marker || !marker.gameObject.activeSelf) continue;
                if (!_entityManager.Exists(barrier)) marker.gameObject.SetActive(false);
            }
        }

        private void UpdateGate(bool isGateUp)
        {
            var theme = UITheme.Current;
            if (gateMarker) gateMarker.color = isGateUp ? theme.gold : theme.mutedText * new Color(1f, 1f, 1f, 0.5f);

            if (isGateUp && !_gateWasUp)
            {
                _bannerStartTime = Time.time;
                if (halfwayBanner) halfwayBanner.gameObject.SetActive(true);
            }
            _gateWasUp = isGateUp;

            AnimateBanner();
        }

        private void AnimateBanner()
        {
            if (!halfwayBanner || !halfwayBanner.gameObject.activeSelf) return;

            var t = (Time.time - _bannerStartTime) / bannerDuration;
            if (t >= 1f)
            {
                halfwayBanner.gameObject.SetActive(false);
                return;
            }

            //Slam in, hold, fade.
            var scale = t < 0.08f ? Mathf.Lerp(1.8f, 1f, t / 0.08f) : 1f;
            halfwayBanner.transform.localScale = Vector3.one * scale;
            halfwayBanner.alpha = t < 0.08f ? t / 0.08f : t > 0.8f ? 1f - (t - 0.8f) / 0.2f : 1f;
        }

        private float GetDistanceAlongTrail(float3 position, out float distanceFromTrail)
        {
            var best = 0f;
            distanceFromTrail = float.MaxValue;
            for (var i = 1; i < _trailPoints.Count; i++)
            {
                var from = _trailPoints[i - 1];
                var segment = _trailPoints[i] - from;
                var t = math.saturate(math.dot(position - from, segment) / math.max(math.lengthsq(segment), 0.0001f));
                var closest = from + segment * t;
                var flat = position - closest;
                flat.y = 0f;
                var distance = math.length(flat);
                if (distance >= distanceFromTrail) continue;

                distanceFromTrail = distance;
                best = math.lerp(_distanceAlong[i - 1], _distanceAlong[i], t);
            }
            return best;
        }

        private static void PlaceOnTrack(RectTransform marker, float fraction)
        {
            var anchor = new Vector2(Mathf.Clamp01(fraction), 0.5f);
            marker.anchorMin = anchor;
            marker.anchorMax = anchor;
            marker.anchoredPosition = Vector2.zero;
        }
    }
}
