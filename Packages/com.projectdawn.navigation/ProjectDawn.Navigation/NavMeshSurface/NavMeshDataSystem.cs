using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Scenes;
using Unity.Transforms;
using static Unity.Entities.SystemAPI;

namespace ProjectDawn.Navigation
{
    public struct NavMeshDataInstances : IComponentData, System.IDisposable
    {
        public NativeList<UnityEngine.AI.NavMeshDataInstance> Instances;

        public void Dispose()
        {
            foreach (var instance in Instances)
                instance.Remove();
            Instances.Dispose();
        }
    }

    [UpdateInGroup(typeof(InitializationSystemGroup))]
    [UpdateAfter(typeof(SceneSystemGroup))]
    public partial struct NavMeshDataSystem : ISystem
    {
        void ISystem.OnCreate(ref Unity.Entities.SystemState state)
        {
            state.EntityManager.CreateSingleton(new NavMeshDataInstances { Instances = new(Allocator.Persistent) });
            state.RequireForUpdate<NavMeshDataInstances>();
        }

        void ISystem.OnDestroy(ref Unity.Entities.SystemState state)
        {
            var database = GetSingleton<NavMeshDataInstances>();
            database.Dispose();
        }

        void ISystem.OnUpdate(ref Unity.Entities.SystemState state)
        {
            var database = GetSingleton<NavMeshDataInstances>();

            // TODO: In case navmesh surfaces changes we need to wait for query to finish
            GetSingletonRW<NavMeshQuerySystem.Singleton>();

            var ecb = new EntityCommandBuffer(Unity.Collections.Allocator.Temp);
            foreach (var (data, transform, entity) in
                Query<NavMeshData, LocalTransform>().WithNone<NavMeshDataInstance>().WithEntityAccess())
            {
                if (data.Value == null)
                    throw new System.Exception("NavMeshSurface is missing bake data.");

                var instance = UnityEngine.AI.NavMesh.AddNavMeshData(data.Value, transform.Position, transform.Rotation);
                ecb.AddComponent(entity, new NavMeshDataInstance { Value = instance });
                database.Instances.Add(instance);
            }
            foreach (var (instance, entity) in
                Query<NavMeshDataInstance>().WithNone<NavMeshData>().WithEntityAccess())
            {
                instance.Value.Remove();
                for (int i = 0; i < database.Instances.Length; ++i)
                {
                    if (database.Instances[i].owner == instance.Value.owner)
                    {
                        database.Instances.RemoveAtSwapBack(i);
                        break;
                    }
                }
                ecb.RemoveComponent<NavMeshDataInstance>(entity);
            };
            ecb.Playback(state.EntityManager);
        }
    }
}
