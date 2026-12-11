#if ENABLE_ASTAR_PATHFINDING_PROJECT
using Unity.Entities;
using Unity.Transforms;
using Unity.Collections;
using Unity.Burst;
using static Unity.Entities.SystemAPI;
using Unity.Mathematics;
using Pathfinding.ECS;
using Unity.Collections.LowLevel.Unsafe;

namespace ProjectDawn.Navigation.Astar
{
    /// <summary>
    /// System that forces agents to stay within NavMesh surface.
    /// </summary>
    [BurstCompile]
    [RequireMatchingQueriesForUpdate]
    [UpdateInGroup(typeof(AgentDisplacementSystemGroup))]
    [UpdateAfter(typeof(AgentColliderSystem))]
    public partial struct AstarDisplacementSystem : ISystem
    {
        EntityQuery m_Query;
        ComponentTypeHandle<AgentAstarPath> PathTypeHandleRO;
        ComponentTypeHandle<LocalTransform> LocalTransformTypeHandleRO;
        ComponentTypeHandle<MovementState> MovementStateTypeHandleRW;
        ComponentTypeHandle<AgentShape> ShapeTypeHandleRO;
        ComponentTypeHandle<AgentBody> BodyTypeHandleRW;

        void ISystem.OnCreate(ref SystemState state)
        {
            m_Query = QueryBuilder()
                .WithAll<AgentAstarPath>()
                .WithAll<LocalTransform>()
                .WithAllRW<MovementState>()
                .WithAll<AgentShape>()
                .WithAllRW<AgentBody>()
                .WithAllRW<AgentManagedRef>()
                .WithNone<LinkTraversal>()
                .Build();

            PathTypeHandleRO = state.GetComponentTypeHandle<AgentAstarPath>(true);
            LocalTransformTypeHandleRO = state.GetComponentTypeHandle<LocalTransform>(true);
            MovementStateTypeHandleRW = state.GetComponentTypeHandle<MovementState>(false);
            ShapeTypeHandleRO = state.GetComponentTypeHandle<AgentShape>(true);
            BodyTypeHandleRW = state.GetComponentTypeHandle<AgentBody>(false);
        }

        void ISystem.OnDestroy(ref SystemState state)
        {

        }

        [BurstCompile]
        void ISystem.OnUpdate(ref SystemState state)
        {
            PathTypeHandleRO.Update(ref state);
            LocalTransformTypeHandleRO.Update(ref state);
            MovementStateTypeHandleRW.Update(ref state);
            ShapeTypeHandleRO.Update(ref state);
            BodyTypeHandleRW.Update(ref state);

            state.Dependency = new AstarDisplacementJob
            {
                PathTypeHandleRO = PathTypeHandleRO,
                LocalTransformTypeHandleRO = LocalTransformTypeHandleRO,
                MovementStateTypeHandleRW = MovementStateTypeHandleRW,
                ShapeTypeHandleRO = ShapeTypeHandleRO,
                BodyTypeHandleRW = BodyTypeHandleRW,
            }.ScheduleParallel(m_Query, state.Dependency);
        }

        struct AstarDisplacementJob : IJobChunk
        {
            [ReadOnly]
            public ComponentTypeHandle<AgentAstarPath> PathTypeHandleRO;
            [ReadOnly]
            public ComponentTypeHandle<LocalTransform> LocalTransformTypeHandleRO;
            public ComponentTypeHandle<MovementState> MovementStateTypeHandleRW;
            [ReadOnly]
            public ComponentTypeHandle<AgentShape> ShapeTypeHandleRO;
            public ComponentTypeHandle<AgentBody> BodyTypeHandleRW;

            [NativeDisableContainerSafetyRestriction]
            NativeArray<int> m_IndicesScratch;
            [NativeDisableContainerSafetyRestriction]
            NativeList<float3> m_NextCornersScratch;

            static float3 ClampToNavmesh(float3 position, float3 closestOnNavmesh, in AgentCylinderShape shape, in AgentMovementPlane movementPlane)
            {
                // Don't clamp the elevation except to make sure it's not too far below the navmesh.
                var clamped2D = movementPlane.value.ToPlane(closestOnNavmesh, out float clampedElevation);
                movementPlane.value.ToPlane(position, out float currentElevation);
                currentElevation = math.max(currentElevation, clampedElevation - shape.height * 0.4f);
                position = movementPlane.value.ToWorld(clamped2D, currentElevation);
                return position;
            }

            public void Execute(in ArchetypeChunk chunk, int unfilteredChunkIndex, bool useEnabledMask, in Unity.Burst.Intrinsics.v128 chunkEnabledMask)
            {
                if (!m_IndicesScratch.IsCreated)
                {
                    m_NextCornersScratch = new NativeList<float3>(Allocator.Temp);
                    m_IndicesScratch = new NativeArray<int>(8, Allocator.Temp);
                }

                unsafe
                {
                    var paths = (AgentAstarPath*) chunk.GetNativeArray(ref PathTypeHandleRO).GetUnsafeReadOnlyPtr();
                    var localTransforms = (LocalTransform*) chunk.GetNativeArray(ref LocalTransformTypeHandleRO).GetUnsafeReadOnlyPtr();
                    var movementStates = (MovementState*) chunk.GetNativeArray(ref MovementStateTypeHandleRW).GetUnsafePtr();
                    var shapes = (AgentShape*) chunk.GetNativeArray(ref ShapeTypeHandleRO).GetUnsafeReadOnlyPtr();
                    var bodies = (AgentBody*) chunk.GetNativeArray(ref BodyTypeHandleRW).GetUnsafePtr();

                    for (int i = 0; i < chunk.Count; i++)
                    {
                        if (bodies[i].IsStopped)
                            continue;

                        if (paths[i].Grounded == Grounded.None)
                            continue;

                        var gg = AstarPath.active.data.gridGraph;
                        if (gg != null && gg.Linecast(movementStates[i].closestOnNavmesh, localTransforms[i].Position, out var hit))
                        {
                            if (paths[i].Grounded == Grounded.XZ)
                                localTransforms[i].Position.xz = ((float3)hit.point).xz;
                            else
                                localTransforms[i].Position = hit.point;
                        }

                        var rg = AstarPath.active.data.recastGraph;
                        if (rg != null && rg.Linecast(movementStates[i].closestOnNavmesh, localTransforms[i].Position, null, out var rhit))
                        {
                            if (paths[i].Grounded == Grounded.XZ)
                                localTransforms[i].Position.xz = ((float3)rhit.point).xz;
                            else
                                localTransforms[i].Position = rhit.point;
                        }
                    }
                }

                m_NextCornersScratch.Dispose();
                m_IndicesScratch.Dispose();
            }
        }
    }
}
#endif
