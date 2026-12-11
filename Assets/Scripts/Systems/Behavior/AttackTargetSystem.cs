using Component.NPCs;
using ProjectDawn.Navigation;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Systems.Behavior
{
    public partial struct AttackTargetSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            var builder = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<AgentBody, AttackFlag>();
            state.RequireForUpdate(state.GetEntityQuery(builder));
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            //A mocking child stands still. FaithSystem drains faith for every child in this state.
            foreach (var body in SystemAPI.Query<RefRW<AgentBody>>().WithAll<AttackFlag>())
                body.ValueRW.IsStopped = true;
        }
    }
}