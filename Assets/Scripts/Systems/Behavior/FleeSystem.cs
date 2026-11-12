using Component;
using Component.NPCs;
using ProjectDawn.Navigation;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using Utility;
using Random = Unity.Mathematics.Random;

namespace Systems.Behavior
{
    internal static class FleeSettings
    {
        public const float MinFleeDistance = 5f;
        public const float MaxFleeDistance = 30f;
    }

    /// <summary>
    /// Sends fleeing children to a new random point each time they reach their destination.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial struct FleeSystem : ISystem
    {
        private Random _random;

        //Not Burst compiled: the random seed comes from the system clock.
        public void OnCreate(ref SystemState state)
        {
            _random = RandomUtility.CreateTimeSeeded(2u);

            var builder = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<FleeFlag, LocalTransform, AgentBody, ChildTag>();
            state.RequireForUpdate(state.GetEntityQuery(builder));
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            foreach (var (transform, body) in SystemAPI
                         .Query<RefRO<LocalTransform>, RefRW<AgentBody>>()
                         .WithAll<FleeFlag, ChildTag>())
            {
                //still on the way to the last flee point
                var dist = math.distancesq(transform.ValueRO.Position, body.ValueRO.Destination);
                if (dist > 0.1f) continue;

                body.ValueRW.IsStopped = true;

                if (!NavMeshUtility.TryGetRandomPoint(ref _random, transform.ValueRO.Position,
                        FleeSettings.MinFleeDistance, FleeSettings.MaxFleeDistance, out var fleePos))
                    continue;

                body.ValueRW.SetDestination(fleePos);
                body.ValueRW.IsStopped = false;
            }
        }
    }

    /// <summary>
    /// Picks the first flee point the moment a child starts fleeing.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(FleeSystem))]
    public partial struct StartFleeSystem : ISystem
    {
        private Random _random;

        //Not Burst compiled: the random seed comes from the system clock.
        public void OnCreate(ref SystemState state)
        {
            _random = RandomUtility.CreateTimeSeeded(3u);

            var builder = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<StartFleeFlag, LocalTransform, AgentBody, ChildTag>();
            state.RequireForUpdate(state.GetEntityQuery(builder));
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            foreach (var (transform, body, startFlee) in SystemAPI
                         .Query<RefRO<LocalTransform>, RefRW<AgentBody>, EnabledRefRW<StartFleeFlag>>()
                         .WithAll<ChildTag>())
            {
                startFlee.ValueRW = false;
                body.ValueRW.IsStopped = true;

                if (!NavMeshUtility.TryGetRandomPoint(ref _random, transform.ValueRO.Position,
                        FleeSettings.MinFleeDistance, FleeSettings.MaxFleeDistance, out var fleePos))
                    continue;

                body.ValueRW.SetDestination(fleePos);
                body.ValueRW.IsStopped = false;
            }
        }
    }
}
