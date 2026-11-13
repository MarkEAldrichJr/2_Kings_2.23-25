using Component;
using Component.NPCs;
using Mono;
using ProjectDawn.Navigation;
using Systems.Player;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.AI;

namespace Systems.Behavior
{
    /// <summary>
    /// Children that survive a hit are thrown as ragdolls, lie where they land, then get back up
    /// and go for Elisha again. AttackUtility enables KnockedDown; this system does the rest.
    /// Not Burst compiled: it drives the avatar's ragdoll.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(BearAttackSystem))]
    public partial struct ChildKnockdownSystem : ISystem
    {
        private const double KnockdownDuration = 2.5d;
        private const float NavMeshSnapDistance = 10f;

        private EntityQuery _knockedDownQuery;

        public void OnCreate(ref SystemState state)
        {
            _knockedDownQuery = state.GetEntityQuery(
                new EntityQueryBuilder(Allocator.Temp)
                    .WithAll<ChildTag, KnockedDown, LocalTransform, AgentBody>()
                    .WithNone<KillTag>());

            state.RequireForUpdate(_knockedDownQuery);
        }

        public void OnUpdate(ref SystemState state)
        {
            var entityManager = state.EntityManager;
            var elapsedTime = SystemAPI.Time.ElapsedTime;
            var children = _knockedDownQuery.ToEntityArray(Allocator.Temp);

            for (var i = 0; i < children.Length; i++)
            {
                var child = children[i];
                var knockedDown = entityManager.GetComponentData<KnockedDown>(child);
                var avatar = GetAvatar(entityManager, child);

                if (!knockedDown.HasBeenThrown)
                {
                    knockedDown.HasBeenThrown = true;
                    knockedDown.RecoverTime = elapsedTime + KnockdownDuration;
                    entityManager.SetComponentData(child, knockedDown);

                    StopActing(entityManager, child);
                    ChildRagdoll.Knockdown(avatar, knockedDown.ThrowVelocity);
                }
                else if (elapsedTime < knockedDown.RecoverTime)
                {
                    //Keep the entity on the ragdoll, so attacks hit the child where it is lying.
                    if (ChildRagdoll.TryGetBodyPosition(avatar, out var bodyPosition))
                        SetPosition(entityManager, child, bodyPosition);
                }
                else
                {
                    ChildRagdoll.Recover(avatar);
                    GetBackUp(entityManager, child);
                }
            }
        }

        private static GameObject GetAvatar(EntityManager entityManager, Entity child)
        {
            if (!entityManager.HasComponent<AnimatorRefComponent>(child)) return null;

            var animator = entityManager.GetComponentData<AnimatorRefComponent>(child).AnimatorGo.Value;
            return animator ? animator.gameObject : null;
        }

        /// <summary>
        /// With every state flag off, none of the behavior systems touch the child.
        /// </summary>
        private static void StopActing(EntityManager entityManager, Entity child)
        {
            entityManager.SetComponentEnabled<MoveToTargetFlag>(child, false);
            entityManager.SetComponentEnabled<AttackFlag>(child, false);
            entityManager.SetComponentEnabled<FleeFlag>(child, false);
            entityManager.SetComponentEnabled<StartFleeFlag>(child, false);
            entityManager.SetComponentEnabled<SneakFlag>(child, false);

            var body = entityManager.GetComponentData<AgentBody>(child);
            body.IsStopped = true;
            body.Velocity = float3.zero;
            entityManager.SetComponentData(child, body);
        }

        /// <summary>
        /// Puts the child back on the NavMesh where it landed and sends it after Elisha again.
        /// </summary>
        private static void GetBackUp(EntityManager entityManager, Entity child)
        {
            var position = entityManager.GetComponentData<LocalTransform>(child).Position;
            if (NavMesh.SamplePosition(position, out var navHit, NavMeshSnapDistance, NavMesh.AllAreas))
                SetPosition(entityManager, child, navHit.position);

            var body = entityManager.GetComponentData<AgentBody>(child);
            body.IsStopped = false;
            entityManager.SetComponentData(child, body);

            entityManager.SetComponentEnabled<MoveToTargetFlag>(child, true);
            entityManager.SetComponentEnabled<KnockedDown>(child, false);
        }

        private static void SetPosition(EntityManager entityManager, Entity child, float3 position)
        {
            var transform = entityManager.GetComponentData<LocalTransform>(child);
            transform.Position = position;
            entityManager.SetComponentData(child, transform);
        }
    }
}
