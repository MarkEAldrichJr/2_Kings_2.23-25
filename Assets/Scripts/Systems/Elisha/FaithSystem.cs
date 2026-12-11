using Component;
using Component.NPCs;
using Systems.Behavior;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Systems.Elisha
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(ChildBrainDeciderSystem))]
    public partial struct FaithSystem : ISystem
    {
        private EntityQuery _mockingChildrenQuery;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<ElishaFaith>();

            _mockingChildrenQuery = state.GetEntityQuery(
                new EntityQueryBuilder(Allocator.Temp)
                    .WithAll<ChildTag, AttackFlag>());
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var gameOver = false;
            var deltaTime = SystemAPI.Time.DeltaTime;
            var mockingChildren = _mockingChildrenQuery.CalculateEntityCount();

            foreach (var faith in SystemAPI.Query<RefRW<ElishaFaith>>())
            {
                //Mocking only drains, and only no mocking recovers.
                var percentPerSecond = mockingChildren > 0
                    ? -GetDrainPercentPerSecond(faith.ValueRO, mockingChildren)
                    : GetRegenPercentPerSecond(faith.ValueRO);

                faith.ValueRW.TimeSinceLastDamage = mockingChildren > 0 ? 0f : faith.ValueRO.TimeSinceLastDamage + deltaTime;

                var newFaith = faith.ValueRO.CurrentFaith + faith.ValueRO.FaithMax * percentPerSecond / 100f * deltaTime;
                faith.ValueRW.CurrentFaith = math.clamp(newFaith, -1f, faith.ValueRO.FaithMax);

                if (faith.ValueRO.CurrentFaith < 0f)
                {
                    gameOver = true;
                }
            }

            if (gameOver)
            {
                var gameOverEntity = state.EntityManager.CreateEntity();
                state.EntityManager.AddComponent<GameOverTag>(gameOverEntity);
            }
        }

        /// <summary>
        /// Each mocking child drains a share of the bar per second, up to a ceiling.
        /// </summary>
        private static float GetDrainPercentPerSecond(in ElishaFaith faith, int mockingChildren)
        {
            return math.min(mockingChildren * faith.DrainPercentPerChild, faith.MaxDrainPercentPerSecond);
        }

        /// <summary>
        /// Faith comes back faster while the bar is more than HighFaithThreshold full.
        /// </summary>
        private static float GetRegenPercentPerSecond(in ElishaFaith faith)
        {
            var faithRatio = faith.CurrentFaith / faith.FaithMax;
            return faithRatio > faith.HighFaithThreshold ? faith.HighFaithRegenPercentPerSecond : faith.RegenPercentPerSecond;
        }
    }

    /// <summary>The run has ended. Faith ran out, unless GameWonTag is on the same entity.</summary>
    public struct GameOverTag : IComponentData { }

    /// <summary>Added next to GameOverTag when Elisha reached the city gate.</summary>
    public struct GameWonTag : IComponentData { }
}
