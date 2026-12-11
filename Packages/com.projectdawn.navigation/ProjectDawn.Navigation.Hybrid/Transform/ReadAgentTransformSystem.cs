using Unity.Entities;
using Unity.Transforms;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Jobs;
using static Unity.Entities.SystemAPI;
using Unity.Jobs;
using Unity.Collections.LowLevel.Unsafe;

namespace ProjectDawn.Navigation.Hybrid
{
    [BurstCompile]
    [RequireMatchingQueriesForUpdate]
    [UpdateInGroup(typeof(SimulationSystemGroup), OrderLast = true)]
    [UpdateAfter(typeof(EndSimulationEntityCommandBufferSystem))]
    public partial struct ReadAgentTransformSystem : ISystem
    {
        EntityQuery m_Query;
        ComponentLookup<LocalTransform> m_TransformLookup;
        TransformAccessArray m_TransformAccessArray;

        public void OnCreate(ref SystemState state)
        {
            m_Query = QueryBuilder()
                .WithAll<Agent>()
                .WithAll<AgentBody>()
#if UNITY_6000_6_OR_NEWER
                .WithAllRW<AgentTransformHandle>()
#else
                .WithAllRW<Transform>()
#endif
                .WithAll<LocalTransform>()
                .Build();
            m_TransformLookup = state.GetComponentLookup<LocalTransform>(true);
            m_TransformAccessArray = new TransformAccessArray(0);
        }

        void ISystem.OnDestroy(ref SystemState state)
        {
            m_TransformAccessArray.Dispose();
        }

        public void OnUpdate(ref SystemState state)
        {
#if UNITY_6000_6_OR_NEWER
            var t = GetSingleton<AgentTransforms>();
            var entities = t.Entities.AsArray();
            var transformAcessArray = t.TransformAccessArray;
#else
            var entities = m_Query.ToEntityArray(Allocator.TempJob);
            var transformAcessArray = m_Query.GetTransformAccessArray();
#endif

            m_TransformLookup.Update(ref state);

            state.Dependency = new ReadAgentTransformJob
            {
                Entities = entities,
                TransformLookup = m_TransformLookup,
            }.Schedule(transformAcessArray, state.Dependency);
        }

        [BurstCompile]
        struct ReadAgentTransformJob : IJobParallelForTransform
        {
#if !UNITY_6000_6_OR_NEWER
            [DeallocateOnJobCompletion]
#endif
            public NativeArray<Entity> Entities;

            [ReadOnly]
            public ComponentLookup<LocalTransform> TransformLookup;

            public void Execute(int index, TransformAccess transformAccess)
            {
                Entity entity = Entities[index];

                var transform = TransformLookup[entity];
                transformAccess.position = transform.Position;
                transformAccess.rotation = transform.Rotation;
            }
        }
    }
}
