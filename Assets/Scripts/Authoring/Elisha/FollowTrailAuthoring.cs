using System.Collections.Generic;
using Component;
using Unity.Entities;
using UnityEngine;

namespace Authoring.Elisha
{
    public class FollowTrailAuthoring : MonoBehaviour
    {
        [SerializeField] private GameObject firstPoint;

        public class FollowTrailBaker : Baker<FollowTrailAuthoring>
        {
            public override void Bake(FollowTrailAuthoring authoring)
            {
                var entity = GetEntity(authoring, TransformUsageFlags.Dynamic);
                AddComponent(entity, new FollowTrail
                {
                    Target = GetEntity(authoring.firstPoint, TransformUsageFlags.Renderable)
                });
                AddComponent<RequirePlayerTag>(entity);
                AddComponent<FollowTrailStartTag>(entity);

                var trail = GetTrailInOrder(authoring.firstPoint);
                if (trail.Count < 3) return;

                AddComponent(entity, new TrailMilestones
                {
                    HalfwayPoint = GetEntity(trail[trail.Count / 2], TransformUsageFlags.Renderable),
                    ThreeQuarterPoint = GetEntity(trail[trail.Count * 3 / 4], TransformUsageFlags.Renderable),
                    LastPoint = GetEntity(trail[^1], TransformUsageFlags.Renderable),
                    PointBeforeLast = GetEntity(trail[^2], TransformUsageFlags.Renderable)
                });
            }

            /// <summary>
            /// Walks the linked walking points from the first one until the trail ends or loops back.
            /// </summary>
            private List<GameObject> GetTrailInOrder(GameObject firstPoint)
            {
                var trail = new List<GameObject>();
                var current = firstPoint;

                while (current != null && !trail.Contains(current))
                {
                    trail.Add(current);

                    //GetComponent also makes this bake depend on the walking point.
                    var walkingPoint = GetComponent<WalkingPointAuthoring>(current);
                    current = walkingPoint ? walkingPoint.NextPoint : null;
                }

                return trail;
            }
        }
    }

    public struct FollowTrail : IComponentData
    {
        public Entity Target;
    }

    public struct FollowTrailStartTag : IComponentData { }

    /// <summary>
    /// The points on Elisha's trail that matter to the ending. The city gate appears at
    /// LastPoint when he reaches HalfwayPoint, and reaching the gate wins the game. Reaching
    /// HalfwayPoint and ThreeQuarterPoint also sends a wave of children.
    /// </summary>
    public struct TrailMilestones : IComponentData
    {
        public Entity HalfwayPoint;
        public Entity ThreeQuarterPoint;
        public Entity LastPoint;
        public Entity PointBeforeLast;
        public bool HasGateSpawned;
    }
}
