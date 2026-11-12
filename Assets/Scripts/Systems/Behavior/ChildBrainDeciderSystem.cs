using Authoring;
using Authoring.Child;
using Authoring.Elisha;
using Component;
using Component.NPCs;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using Systems.Elisha;

namespace Systems.Behavior
{
    /// <summary>
    /// Changes Child state based on distance from players and Elisha
    /// Other Systems handle behavior in each state
    /// </summary>

    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(FaithSystem))]
    public partial struct ChildBrainDeciderSystem : ISystem
    {
        private EntityQuery _childQuery;
        private EntityQuery _bearQuery;
        private EntityQuery _elishaQuery;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<ElishaFaith>();

            var childBuilder = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<ChildTag>()
                .WithAny<SneakFlag, FleeFlag, AttackFlag, MoveToTargetFlag>();
            _childQuery = state.GetEntityQuery(childBuilder);
            state.RequireForUpdate(_childQuery);

            var elishaBuilder = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<FollowTrail, LocalTransform, ElishaFaith>()
                .WithNone<RequirePlayerTag>();
            _elishaQuery = state.GetEntityQuery(elishaBuilder);
            state.RequireForUpdate(_elishaQuery);

            var bearBuilder = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<BearTag, LocalTransform, AnimationStateComp>();
            _bearQuery = state.GetEntityQuery(bearBuilder);
            state.RequireForUpdate(_bearQuery);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var bears = new BearScan
            {
                Transforms = _bearQuery.ToComponentDataArray<LocalTransform>(Allocator.Temp),
                AnimationStates = _bearQuery.ToComponentDataArray<AnimationStateComp>(Allocator.Temp)
            };
            var elishaPos = _elishaQuery.GetSingleton<LocalTransform>().Position;

            UpdateMovingChildren(ref state, bears, elishaPos);
            UpdateAttackingChildren(ref state, bears, elishaPos);
            UpdateFleeingChildren(ref state, bears);
            UpdateSneakingChildren(ref state, bears, elishaPos);

            bears.Transforms.Dispose();
            bears.AnimationStates.Dispose();
        }

        /// <summary>
        /// Children running at Elisha: flee from an upright bear, sneak past a prone one,
        /// and start attacking once close enough to Elisha.
        /// </summary>
        private void UpdateMovingChildren(ref SystemState state, BearScan bears, float3 elishaPos)
        {
            foreach (var (detection, localTransform, entity) in SystemAPI
                         .Query<RefRO<Detection>, RefRO<LocalTransform>>()
                         .WithAll<ChildTag, MoveToTargetFlag>()
                         .WithEntityAccess())
            {
                var position = localTransform.ValueRO.Position;
                bears.Scan(position, detection.ValueRO.DetectionRadius,
                    out var bearIsClose, out var dangerIsClose);
                var canFlee = !SystemAPI.HasComponent<NoFleeTag>(entity);

                if (dangerIsClose && canFlee)
                {
                    state.EntityManager.SetComponentEnabled<MoveToTargetFlag>(entity, false);
                    StartFleeing(ref state, entity);
                    continue;
                }

                if (bearIsClose && !dangerIsClose)
                {
                    state.EntityManager.SetComponentEnabled<MoveToTargetFlag>(entity, false);
                    state.EntityManager.SetComponentEnabled<SneakFlag>(entity, true);
                    continue;
                }

                //Children that can't flee ignore upright bears and keep heading for Elisha.
                var distToElisha = math.distance(position, elishaPos);
                if (distToElisha < detection.ValueRO.AttackRadius * 0.5f)
                {
                    state.EntityManager.SetComponentEnabled<MoveToTargetFlag>(entity, false);
                    state.EntityManager.SetComponentEnabled<AttackFlag>(entity, true);
                }
            }
        }

        /// <summary>
        /// Children mocking Elisha: chase him if he gets away, flee if an upright bear shows up.
        /// </summary>
        private void UpdateAttackingChildren(ref SystemState state, BearScan bears, float3 elishaPos)
        {
            foreach (var (detection, localTransform, entity) in SystemAPI
                         .Query<RefRO<Detection>, RefRO<LocalTransform>>()
                         .WithAll<ChildTag, AttackFlag>()
                         .WithEntityAccess())
            {
                var position = localTransform.ValueRO.Position;
                var distToElisha = math.distance(elishaPos, position);
                if (distToElisha > detection.ValueRO.DetectionRadius)
                {
                    state.EntityManager.SetComponentEnabled<MoveToTargetFlag>(entity, true);
                    state.EntityManager.SetComponentEnabled<AttackFlag>(entity, false);
                    continue;
                }

                bears.Scan(position, detection.ValueRO.DetectionRadius, out _, out var dangerIsClose);
                if (!dangerIsClose || SystemAPI.HasComponent<NoFleeTag>(entity)) continue;

                state.EntityManager.SetComponentEnabled<AttackFlag>(entity, false);
                StartFleeing(ref state, entity);
            }
        }

        /// <summary>
        /// Fleeing children: go back to chasing Elisha once every bear is out of range.
        /// </summary>
        private void UpdateFleeingChildren(ref SystemState state, BearScan bears)
        {
            foreach (var (detection, localTransform, entity) in SystemAPI
                         .Query<RefRO<Detection>, RefRO<LocalTransform>>()
                         .WithAll<ChildTag, FleeFlag>()
                         .WithEntityAccess())
            {
                bears.Scan(localTransform.ValueRO.Position, detection.ValueRO.DetectionRadius,
                    out var bearIsClose, out _);
                if (bearIsClose) continue;

                state.EntityManager.SetComponentEnabled<MoveToTargetFlag>(entity, true);
                state.EntityManager.SetComponentEnabled<FleeFlag>(entity, false);
            }
        }

        /// <summary>
        /// Children sneaking past a prone bear: flee if a bear stands up, keep sneaking while
        /// a prone bear is near, otherwise go back to attacking or chasing Elisha.
        /// </summary>
        private void UpdateSneakingChildren(ref SystemState state, BearScan bears, float3 elishaPos)
        {
            foreach (var (detection, localTransform, entity) in SystemAPI
                         .Query<RefRO<Detection>, RefRO<LocalTransform>>()
                         .WithAll<ChildTag, SneakFlag>()
                         .WithEntityAccess())
            {
                var position = localTransform.ValueRO.Position;
                bears.Scan(position, detection.ValueRO.DetectionRadius,
                    out var bearIsClose, out var dangerIsClose);

                if (dangerIsClose)
                {
                    if (SystemAPI.HasComponent<NoFleeTag>(entity)) continue;

                    state.EntityManager.SetComponentEnabled<SneakFlag>(entity, false);
                    StartFleeing(ref state, entity);
                    continue;
                }

                if (bearIsClose) continue;

                //if within range of elisha, start mocking
                var distToElisha = math.distance(position, elishaPos);
                if (distToElisha < detection.ValueRO.AttackRadius)
                    state.EntityManager.SetComponentEnabled<AttackFlag>(entity, true);
                else
                    state.EntityManager.SetComponentEnabled<MoveToTargetFlag>(entity, true);

                state.EntityManager.SetComponentEnabled<SneakFlag>(entity, false);
            }
        }

        private static void StartFleeing(ref SystemState state, Entity child)
        {
            state.EntityManager.SetComponentEnabled<FleeFlag>(child, true);
            state.EntityManager.SetComponentEnabled<StartFleeFlag>(child, true);
        }

        /// <summary>
        /// Snapshot of every bear's position and animation state for this frame.
        /// </summary>
        private struct BearScan
        {
            public NativeArray<LocalTransform> Transforms;
            public NativeArray<AnimationStateComp> AnimationStates;

            /// <param name="position">Where to measure from.</param>
            /// <param name="radius">How close a bear needs to be to count.</param>
            /// <param name="bearIsClose">Any bear is within the radius.</param>
            /// <param name="dangerIsClose">A bear that isn't prone is within the radius.</param>
            public void Scan(float3 position, float radius, out bool bearIsClose, out bool dangerIsClose)
            {
                bearIsClose = false;
                dangerIsClose = false;
                var radiusSq = radius * radius;

                for (var i = 0; i < Transforms.Length; i++)
                {
                    if (math.distancesq(Transforms[i].Position, position) >= radiusSq) continue;

                    bearIsClose = true;
                    if (AnimationStates[i].Value != AnimationStateEnum.Prone)
                        dangerIsClose = true;
                }
            }
        }
    }
}
