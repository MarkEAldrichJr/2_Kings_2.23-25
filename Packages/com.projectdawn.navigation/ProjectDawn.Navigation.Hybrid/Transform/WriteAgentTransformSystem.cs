using Unity.Entities;
using Unity.Transforms;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Jobs;
using static Unity.Entities.SystemAPI;
using Unity.Jobs;
using Unity.Collections.LowLevel.Unsafe;
using System;

namespace ProjectDawn.Navigation.Hybrid
{
#if UNITY_6000_6_OR_NEWER
    public struct AgentTransforms : IComponentData, IDisposable
    {
        public TransformAccessArray TransformAccessArray;
        public NativeList<Entity> Entities;
        public NativeHashMap<Entity, int> EntityToIndex;

        public void Add(Entity entity, TransformHandle handle)
        {
            EntityToIndex.Add(entity, TransformAccessArray.length);
            TransformAccessArray.Add(handle);
            Entities.Add(entity);
        }

        public void Dispose()
        {
            TransformAccessArray.Dispose();
            Entities.Dispose();
            EntityToIndex.Dispose();
        }

        public void Remove(Entity entity)
        {
            if (!EntityToIndex.TryGetValue(entity, out int index))
                return;

            EntityToIndex.Remove(entity);
            TransformAccessArray.RemoveAtSwapBack(index);
            Entities.RemoveAtSwapBack(index);
        }
    }

    public struct AgentTransformAccess : IComponentData, ICleanupComponentData { }
#endif

    [BurstCompile]
    [RequireMatchingQueriesForUpdate]
    [UpdateInGroup(typeof(SimulationSystemGroup), OrderFirst = true)]
    [UpdateBefore(typeof(FixedStepSimulationSystemGroup))]
    public partial struct WriteAgentTransformSystem : ISystem
    {
        EntityQuery m_Query;
        ComponentLookup<LocalTransform> m_TransformLookup;

        TransformAccessArray m_TransformAccessArray;

        public void OnCreate(ref SystemState state)
        {
            m_Query = QueryBuilder()
                .WithAll<Agent>()
#if UNITY_6000_6_OR_NEWER
                .WithAll<AgentTransformHandle>()
#else
                .WithAll<Transform>()
#endif
                .WithAllRW<LocalTransform>()
                .Build();
            m_TransformLookup = state.GetComponentLookup<LocalTransform>();
#if UNITY_6000_6_OR_NEWER
            state.EntityManager.CreateSingleton(new AgentTransforms
            {
                TransformAccessArray = new TransformAccessArray(0),
                Entities = new NativeList<Entity>(Allocator.Persistent),
                EntityToIndex = new NativeHashMap<Entity, int>(0, Allocator.Persistent),
            });
#endif
        }

        void ISystem.OnDestroy(ref SystemState state)
        {
#if UNITY_6000_6_OR_NEWER
            GetSingletonRW<AgentTransforms>().ValueRW.Dispose();
#endif
        }

        public void OnUpdate(ref SystemState state)
        {
#if UNITY_6000_6_OR_NEWER
            var t = GetSingletonRW<AgentTransforms>();
            var ecb = new EntityCommandBuffer(Allocator.Temp);
            foreach (var (transformHandle, entity) in Query<AgentTransformHandle>().WithEntityAccess().WithNone<AgentTransformAccess>())
            {
                t.ValueRW.Add(entity, transformHandle.Value);
                ecb.AddComponent<AgentTransformAccess>(entity);
            }
            foreach (var (transformHandle, entity) in Query<AgentTransformAccess>().WithEntityAccess().WithNone<AgentTransformHandle>())
            {
                t.ValueRW.Remove(entity);
                ecb.RemoveComponent<AgentTransformAccess>(entity);
            }
            ecb.Playback(state.EntityManager);
            t = GetSingletonRW<AgentTransforms>();

            var entities = t.ValueRW.Entities.AsArray();
            var transformAcessArray = t.ValueRW.TransformAccessArray;
#else
            var entities = m_Query.ToEntityArray(Allocator.TempJob);
            var transformAcessArray = m_Query.GetTransformAccessArray();
#endif

            m_TransformLookup.Update(ref state);

            state.Dependency = new WriteAgentTransformJob
            {
                Entities = entities,
                TransformLookup = m_TransformLookup,
            }.Schedule(transformAcessArray, state.Dependency);
        }

        [BurstCompile]
        struct WriteAgentTransformJob : IJobParallelForTransform
        {
#if !UNITY_6000_6_OR_NEWER
            [DeallocateOnJobCompletion]
#endif
            public NativeArray<Entity> Entities;

            [NativeDisableParallelForRestriction]
            public ComponentLookup<LocalTransform> TransformLookup;

            public void Execute(int index, [ReadOnly] TransformAccess transformAccess)
            {
                Entity entity = Entities[index];

                var transform = TransformLookup[entity];
                transform.Position = transformAccess.position;
                transform.Rotation = transformAccess.rotation;
                TransformLookup[entity] = transform;
            }
        }
    }
}
