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
                AddComponent<InitializeTag>(entity);
                AddComponent<RequirePlayerTag>(entity);
                AddComponent<FollowTrailStartTag>(entity);
            }
        }
    }

    public struct FollowTrail : IComponentData
    {
        public Entity Target;
    }

    public struct FollowTrailStartTag : IComponentData { }
}