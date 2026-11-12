using Component;
using Unity.Entities;
using UnityEngine;

namespace Authoring.Elisha
{
    public class FaithAuthoring : MonoBehaviour
    {
        [SerializeField] private float maxFaith = 100f;
        [Tooltip("Faith regained per second at full faith. Regen slows as faith drops and stops while children mock Elisha.")]
        [SerializeField] private float faithRegen = 0.3f;
        
        private class FaithAuthoringBaker : Baker<FaithAuthoring>
        {
            public override void Bake(FaithAuthoring authoring)
            {
                var entity = GetEntity(authoring, TransformUsageFlags.None);
                AddComponent(entity, new ElishaFaith
                {
                    CurrentFaith = authoring.maxFaith,
                    FaithMax = authoring.maxFaith,
                    FaithRegen = authoring.faithRegen,
                    TimeSinceLastDamage = 5f
                });
                AddBuffer<FaithDamageElement>(entity);
            }
        }
    }
}