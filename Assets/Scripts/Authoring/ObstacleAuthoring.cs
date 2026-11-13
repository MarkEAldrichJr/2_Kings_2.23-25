using Unity.Entities;
using UnityEngine;

namespace Authoring
{
    public class ObstacleAuthoring : MonoBehaviour
    {
        [Tooltip("Picks the hit and break effects. Hits to destroy are set on HitsToKillAuthoring.")]
        [SerializeField] private BarrierMaterial material = BarrierMaterial.Wood;

        private class ObstacleBaker : Baker<ObstacleAuthoring>
        {
            public override void Bake(ObstacleAuthoring authoring)
            {
                var entity = GetEntity(TransformUsageFlags.Renderable);
                AddComponent<ObstacleTag>(entity);
                AddComponent(entity, new Barrier { Material = authoring.material });
            }
        }
    }

    public struct ObstacleTag: IComponentData { }

    public struct Barrier : IComponentData
    {
        public BarrierMaterial Material;
    }

    public enum BarrierMaterial : byte
    {
        Wood, Cobblestone, Stone
    }
}
