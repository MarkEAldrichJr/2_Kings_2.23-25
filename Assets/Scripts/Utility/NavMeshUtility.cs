using Unity.Mathematics;
using UnityEngine.AI;
using Random = Unity.Mathematics.Random;

namespace Utility
{
    public static class NavMeshUtility
    {
        private const int MaxAttempts = 30;
        private const float SampleRadius = 15f;

        /// <summary>
        /// Picks a random point on the NavMesh in a ring around <paramref name="origin"/>.
        /// Returns false if no valid point was found after a handful of attempts.
        /// </summary>
        public static bool TryGetRandomPoint(ref Random random, float3 origin, float minDistance,
            float maxDistance, out float3 point)
        {
            for (var i = 0; i < MaxAttempts; i++)
            {
                var direction = random.NextFloat2Direction();
                var distance = random.NextFloat(minDistance, maxDistance);
                var target = origin + new float3(direction.x * distance, 0f, direction.y * distance);

                if (!NavMesh.SamplePosition(target, out var navHit, SampleRadius, NavMesh.AllAreas)) continue;

                point = navHit.position;
                return true;
            }

            point = origin;
            return false;
        }
    }

    public static class RandomUtility
    {
        /// <summary>
        /// Creates a Random seeded from the system clock. The salt keeps systems that are
        /// created on the same tick from sharing a sequence. Not Burst compatible; call it
        /// from a non-Burst OnCreate.
        /// </summary>
        public static Random CreateTimeSeeded(uint salt)
        {
            var seed = math.hash(new uint2((uint)System.DateTime.Now.Ticks, salt));
            return new Random(math.max(seed, 1u));
        }
    }
}
