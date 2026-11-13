using Component;
using Component.NPCs;
using Mono;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Systems.General
{
    /// <summary>
    /// The velocity a killed child's ragdoll is thrown with.
    /// </summary>
    public struct DeathImpulse : IComponentData
    {
        public float3 Value;
    }
    
    [UpdateInGroup(typeof(LateSimulationSystemGroup))]
    [UpdateBefore(typeof(KillEntities))]
    public partial class KillObjectAvatars : SystemBase
    {
        protected override void OnUpdate()
        {
            foreach (var (animatorRef, entity) in SystemAPI
                         .Query<RefRO<AnimatorRefComponent>>()
                         .WithAll<KillTag>()
                         .WithEntityAccess())
            {
                var animator = animatorRef.ValueRO.AnimatorGo.Value;
                if (!animator) continue;

                //Children killed by a bear are thrown as ragdolls. Everything else just disappears.
                if (SystemAPI.HasComponent<DeathImpulse>(entity))
                    ChildRagdoll.LaunchOrDestroy(animator.gameObject, SystemAPI.GetComponent<DeathImpulse>(entity).Value);
                else
                    Object.Destroy(animator.gameObject);
            }
        }
    }

    [UpdateInGroup(typeof(LateSimulationSystemGroup))]
    [UpdateAfter(typeof(KillObjectAvatars))]
    public partial struct KillEntities : ISystem
    {
        private EntityQuery _killQuery;
        
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            var builder = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<KillTag>();
            _killQuery = state.GetEntityQuery(builder);
            
            state.RequireForUpdate<KillTag>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            //Destroying by array also takes each entity's linked children (a bear's camera target,
            //for example). Destroying by query throws when those children aren't in the query.
            var killed = _killQuery.ToEntityArray(Allocator.Temp);
            state.EntityManager.DestroyEntity(killed);
        }
    }
}