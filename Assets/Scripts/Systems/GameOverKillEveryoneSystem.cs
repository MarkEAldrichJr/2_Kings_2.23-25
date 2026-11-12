using Authoring;
using Component;
using Component.NPCs;
using Systems.Elisha;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Systems
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(FaithSystem))]
    public partial struct GameOverKillEveryoneSystem : ISystem
    {
        private EntityQuery _query;
        
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            var builder = new EntityQueryBuilder(Allocator.Temp)
                //Includes characters that spawned this frame and don't have their avatar yet.
                .WithAny<AnimatorRefComponent, AnimationGameObjectPrefab>()
                .WithNone<KillTag>();
            _query = state.GetEntityQuery(builder);
            state.RequireForUpdate(_query);
            state.RequireForUpdate<GameOverTag>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.EntityManager.AddComponent<KillTag>(_query);
        }
    }
}