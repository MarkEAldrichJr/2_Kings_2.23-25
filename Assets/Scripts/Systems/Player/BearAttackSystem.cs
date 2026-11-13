using Authoring;
using Component;
using Component.NPCs;
using Imported.Samples.Character_Controller._1._3._12.Standard_Characters.ThirdPerson.Scripts;
using Systems.General;
using Unity.Burst;
using Unity.CharacterController;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Systems.Player
{
    /// <summary>
    /// The swipe. Pressing Attack on the ground arms it; after the wind-up it lands once on every
    /// child and barrier inside the attack sphere. Attacking in the air is the slam instead.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(BearSlamSystem))]
    public partial struct BearAttackSystem : ISystem
    {
        private const float PushSpeed = 6f;
        private const float PushUpSpeed = 4.5f;

        private EntityQuery _bearQuery;
        private EntityQuery _childQuery;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _bearQuery = state.GetEntityQuery(
                new EntityQueryBuilder(Allocator.Temp)
                    .WithAll<LocalTransform, BearAttack>());

            _childQuery = state.GetEntityQuery(
                new EntityQueryBuilder(Allocator.Temp)
                    .WithAll<ChildTag, LocalTransform, HitsToKill>()
                    .WithNone<KillTag>());

            state.RequireForUpdate(_bearQuery);
            state.RequireForUpdate<PhysicsWorldSingleton>();
            state.RequireForUpdate<GameEffectEvent>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var elapsedTime = SystemAPI.Time.ElapsedTime;

            foreach (var (control, body, slam, attack, animationRequest) in SystemAPI
                         .Query<RefRO<ThirdPersonCharacterControl>, RefRO<KinematicCharacterBody>,
                             RefRO<BearSlam>, RefRW<BearAttack>, RefRW<BearAnimationRequest>>())
            {
                if (!control.ValueRO.Attack) continue;
                if (!body.ValueRO.IsGrounded || slam.ValueRO.IsSlamming) continue;
                if (attack.ValueRO.FrameCooldownFinishes > elapsedTime) continue;

                attack.ValueRW.FrameCooldownFinishes = elapsedTime + attack.ValueRO.CooldownTime;
                attack.ValueRW.FrameToHit = elapsedTime + attack.ValueRO.AnimationDelay;
                attack.ValueRW.HasHit = false;
                animationRequest.ValueRW.Set(AnimationStateEnum.Attack);
            }

            var collisionWorld = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
            var effects = new NativeList<GameEffectEvent>(Allocator.Temp);
            var bears = _bearQuery.ToEntityArray(Allocator.Temp);

            for (var i = 0; i < bears.Length; i++)
            {
                var bear = bears[i];
                var attack = state.EntityManager.GetComponentData<BearAttack>(bear);
                if (attack.HasHit || attack.FrameToHit > elapsedTime) continue;

                attack.HasHit = true;
                state.EntityManager.SetComponentData(bear, attack);

                var transform = state.EntityManager.GetComponentData<LocalTransform>(bear);
                var center = transform.Position + transform.Forward() * attack.DistanceForward;

                AttackUtility.HitChildrenInSphere(ref state, _childQuery, new ChildSphereHit
                {
                    Center = center,
                    Radius = attack.Radius,
                    Damage = 1,
                    Attacker = bear,
                    ScorePerKill = ScoreValues.SwipeKill,
                    PushOrigin = transform.Position,
                    PushSpeed = PushSpeed,
                    PushUpSpeed = PushUpSpeed,
                    TriggersKnockback = true
                });

                AttackUtility.HitBarriersInSphere(ref state, collisionWorld, center, attack.Radius, bear,
                    ref effects);
            }

            if (effects.Length > 0)
                SystemAPI.GetSingletonBuffer<GameEffectEvent>().AddRange(effects.AsArray());
        }
    }

    /// <summary>
    /// Attack and Devour presses are latched by the fixed-step input system so none are lost.
    /// This clears them once every attack system has had its look.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(BearAttackSystem))]
    public partial struct BearInputResetSystem : ISystem
    {
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            foreach (var control in SystemAPI.Query<RefRW<ThirdPersonCharacterControl>>().WithAll<BearAttack>())
            {
                control.ValueRW.Attack = false;
                control.ValueRW.Devour = false;
            }
        }
    }
}
