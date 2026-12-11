using System.Collections.Generic;
using Authoring;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.UI;

namespace Mono
{
    /// <summary>
    /// Draws a row of pips over each barrier near this player, one pip per hit the barrier can take,
    /// emptying as it is hit. Lives on the player's UI canvas and projects through the player's camera.
    /// </summary>
    public class BarrierHealthBars : MonoBehaviour
    {
        [SerializeField] private Camera playerCamera;
        [Tooltip("Barriers farther than this from the camera get no bar.")]
        [SerializeField] private float showDistance = 40f;
        [Tooltip("Where on the barrier the bar sits, from its bottom (0) to its top (1). Below the top, so it " +
                 "stays clear of Elisha's marker while he waits at the barrier.")]
        [Range(0f, 1f)]
        [SerializeField] private float heightOnBarrier = 0.65f;
        [Tooltip("Highest the bar may sit, as a fraction of the view's height, to stay clear of the faith bar.")]
        [SerializeField] private float maxViewportY = 0.84f;

        [Header("Look")]
        [SerializeField] private float barWidth = 220f;
        [SerializeField] private float barHeight = 26f;
        [SerializeField] private float pipSpacing = 4f;
        [SerializeField] private Color fullPipColor = new(0.95f, 0.78f, 0.3f);
        [SerializeField] private Color emptyPipColor = new(0.15f, 0.12f, 0.1f, 0.85f);
        [SerializeField] private Color frameColor = new(0f, 0f, 0f, 0.6f);

        private class Bar
        {
            public RectTransform Root;
            public Image[] Pips;
            public int ShownHits = -1;
            public bool IsSeen;
        }

        private readonly Dictionary<Entity, Bar> _bars = new();
        private readonly List<Entity> _gone = new();
        private RectTransform _canvasRect;
        private EntityQuery _barrierQuery;

        private void Awake()
        {
            _canvasRect = (RectTransform)GetComponentInParent<Canvas>().transform;
        }

        private void Start()
        {
            var entityManager = World.DefaultGameObjectInjectionWorld.EntityManager;
            _barrierQuery = entityManager.CreateEntityQuery(new EntityQueryBuilder(Allocator.Temp)
                .WithAll<ObstacleTag, HitsToKill, LocalToWorld, PhysicsCollider>());
        }

        private void LateUpdate()
        {
            foreach (var bar in _bars.Values) bar.IsSeen = false;

            var entities = _barrierQuery.ToEntityArray(Allocator.Temp);
            var hits = _barrierQuery.ToComponentDataArray<HitsToKill>(Allocator.Temp);
            var transforms = _barrierQuery.ToComponentDataArray<LocalToWorld>(Allocator.Temp);
            var colliders = _barrierQuery.ToComponentDataArray<PhysicsCollider>(Allocator.Temp);
            var cameraPosition = (float3)playerCamera.transform.position;

            for (var i = 0; i < entities.Length; i++)
            {
                if (hits[i].Max <= 0 || !colliders[i].IsValid) continue;

                //Pin the bar to the face of the barrier.
                var localToWorld = transforms[i];
                var bounds = colliders[i].Value.Value.CalculateAabb(
                    new RigidTransform(localToWorld.Rotation, localToWorld.Position),
                    math.length(localToWorld.Value.c0.xyz));
                var anchor = new float3(bounds.Center.x, math.lerp(bounds.Min.y, bounds.Max.y, heightOnBarrier), bounds.Center.z);
                if (math.distance(anchor, cameraPosition) > showDistance) continue;

                //Up close a tall barrier fills the view, so keep the bar below the faith bar.
                var viewPoint = playerCamera.WorldToViewportPoint(anchor);
                if (viewPoint.z < 0f || viewPoint.x < 0f || viewPoint.x > 1f || viewPoint.y < 0f) continue;
                viewPoint.y = Mathf.Min(viewPoint.y, maxViewportY);

                if (!_bars.TryGetValue(entities[i], out var bar))
                {
                    bar = CreateBar(hits[i].Max);
                    _bars.Add(entities[i], bar);
                }

                bar.IsSeen = true;
                bar.Root.gameObject.SetActive(true);
                var canvasSize = _canvasRect.sizeDelta;
                bar.Root.anchoredPosition = new Vector2((viewPoint.x - 0.5f) * canvasSize.x, (viewPoint.y - 0.5f) * canvasSize.y);
                ShowHits(bar, hits[i].Value);
            }

            //Hide bars that are out of view, and drop the bars of barriers that were destroyed.
            _gone.Clear();
            foreach (var pair in _bars)
            {
                if (pair.Value.IsSeen) continue;
                if (entities.Contains(pair.Key)) pair.Value.Root.gameObject.SetActive(false);
                else _gone.Add(pair.Key);
            }
            foreach (var entity in _gone)
            {
                Destroy(_bars[entity].Root.gameObject);
                _bars.Remove(entity);
            }
        }

        private void ShowHits(Bar bar, int hitsLeft)
        {
            if (bar.ShownHits == hitsLeft) return;
            bar.ShownHits = hitsLeft;
            for (var p = 0; p < bar.Pips.Length; p++)
                bar.Pips[p].color = p < hitsLeft ? fullPipColor : emptyPipColor;
        }

        private Bar CreateBar(int maxHits)
        {
            var root = new GameObject("Barrier Bar", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup))
                .GetComponent<RectTransform>();
            root.SetParent(transform, false);
            root.sizeDelta = new Vector2(barWidth, barHeight);

            var frame = root.GetComponent<Image>();
            frame.color = frameColor;
            frame.raycastTarget = false;

            var layout = root.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(3, 3, 3, 3);
            layout.spacing = pipSpacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            var pips = new Image[maxHits];
            for (var p = 0; p < maxHits; p++)
            {
                pips[p] = new GameObject($"Pip {p}", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                pips[p].transform.SetParent(root, false);
                pips[p].raycastTarget = false;
            }

            return new Bar { Root = root, Pips = pips };
        }
    }
}
