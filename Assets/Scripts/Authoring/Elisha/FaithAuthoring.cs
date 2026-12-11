using Component;
using Unity.Entities;
using UnityEngine;

namespace Authoring.Elisha
{
    /// <summary>
    /// Elisha's faith: it drains while children mock him and comes back only when nobody is.
    /// Every rate is a percentage of the full bar per second, so they don't depend on maxFaith.
    /// </summary>
    public class FaithAuthoring : MonoBehaviour
    {
        [SerializeField] private float maxFaith = 100f;

        [Header("Recovery (only while nobody is mocking him)")]
        [Tooltip("Percent of the full bar regained per second.")]
        [SerializeField] private float regenPercentPerSecond = 5f;
        [Tooltip("Percent of the full bar regained per second while faith is above the threshold below.")]
        [SerializeField] private float highFaithRegenPercentPerSecond = 10f;
        [Tooltip("Above this percent of the full bar, the faster recovery applies.")]
        [Range(0f, 100f)]
        [SerializeField] private float highFaithThresholdPercent = 50f;

        [Header("Drain (while children mock him)")]
        [Tooltip("Percent of the full bar each mocking child drains per second.")]
        [SerializeField] private float drainPercentPerChild = 3f;
        [Tooltip("However many children mock him, faith never drains faster than this percent per second.")]
        [SerializeField] private float maxDrainPercentPerSecond = 20f;

        private class FaithAuthoringBaker : Baker<FaithAuthoring>
        {
            public override void Bake(FaithAuthoring authoring)
            {
                var entity = GetEntity(authoring, TransformUsageFlags.None);
                AddComponent(entity, new ElishaFaith
                {
                    CurrentFaith = authoring.maxFaith,
                    FaithMax = authoring.maxFaith,
                    RegenPercentPerSecond = authoring.regenPercentPerSecond,
                    HighFaithRegenPercentPerSecond = authoring.highFaithRegenPercentPerSecond,
                    HighFaithThreshold = authoring.highFaithThresholdPercent / 100f,
                    DrainPercentPerChild = authoring.drainPercentPerChild,
                    MaxDrainPercentPerSecond = authoring.maxDrainPercentPerSecond,
                    TimeSinceLastDamage = 5f
                });
            }
        }
    }
}
