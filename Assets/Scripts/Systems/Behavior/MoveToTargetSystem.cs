using Component;
using Component.NPCs;
using ProjectDawn.Navigation;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Systems.Behavior
{
    public partial struct MoveToTargetSystem : ISystem
    {
        private EntityQuery _elishaQuery;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            var builder = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<MoveToTargetFlag, AgentBody, AgentLocomotion, MoveSpeeds>();
            state.RequireForUpdate(state.GetEntityQuery(builder));

            var elishaBuilder = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<ElishaFaith, LocalTransform, AnimationStateComp>()
                .WithNone<RequirePlayerTag>();
            _elishaQuery = state.GetEntityQuery(elishaBuilder);
            state.RequireForUpdate(_elishaQuery);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var elishaPos = _elishaQuery.GetSingleton<LocalTransform>().Position;

            foreach (var (body, locomotion, speed) in SystemAPI
                         .Query<RefRW<AgentBody>, RefRW<AgentLocomotion>, RefRO<MoveSpeeds>>()
                         .WithAll<MoveToTargetFlag>())
            {
                var dist = math.distancesq(body.ValueRO.Destination, elishaPos);
                if (dist < 0.2f) continue;

                body.ValueRW.SetDestination(elishaPos);
                body.ValueRW.IsStopped = false;
                locomotion.ValueRW.Speed = speed.ValueRO.RunSpeed;
            }
        }
    }
}
