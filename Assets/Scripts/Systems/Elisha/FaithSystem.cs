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
            var isBeingMocked = !_mockingChildrenQuery.IsEmpty;

            foreach (var (faith, damage) in SystemAPI
                         .Query<RefRW<ElishaFaith>, DynamicBuffer<FaithDamageElement>>())
            {
                faith.ValueRW.TimeSinceLastDamage += deltaTime;
                var totalDamage = 0f;

                if (damage.Length > 0)
                {
                    faith.ValueRW.TimeSinceLastDamage = 0f;
                    for (var i = 0; i < damage.Length; i++)
                        totalDamage += damage[i].Damage;
                    damage.Clear();
                }

                var newFaith = faith.ValueRO.CurrentFaith - totalDamage;

                //No regen while children are mocking Elisha, so faith only falls with their hits.
                if (!isBeingMocked)
                    newFaith += GetRegenPerSecond(faith.ValueRO) * deltaTime;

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
        /// Regen scales with how full the faith bar is: the full FaithRegen rate at max faith,
        /// down to a crawl when it's almost empty.
        /// </summary>
        private static float GetRegenPerSecond(in ElishaFaith faith)
        {
            var faithRatio = math.saturate(faith.CurrentFaith / faith.FaithMax);
            return faithRatio * faith.FaithRegen;
        }
    }

    /// <summary>The run has ended. Faith ran out, unless GameWonTag is on the same entity.</summary>
    public struct GameOverTag : IComponentData { }

    /// <summary>Added next to GameOverTag when Elisha reached the city gate.</summary>
    public struct GameWonTag : IComponentData { }
}
