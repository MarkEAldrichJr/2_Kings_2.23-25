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
    /// The slam. Pressing Attack in the air plunges the bear straight down. On landing, every
    /// child and barrier around the bear takes a hit, and the children it kills are thrown outward.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(FixedStepSimulationSystemGroup))]
    public partial struct BearSlamSystem : ISystem
    {
        private const float PushUpSpeed = 7f;

        private EntityQuery _childQuery;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _childQuery = state.GetEntityQuery(
                new EntityQueryBuilder(Allocator.Temp)
                    .WithAll<ChildTag, LocalTransform, HitsToKill>()
                    .WithNone<KillTag>());

            state.RequireForUpdate<BearSlam>();
            state.RequireForUpdate<PhysicsWorldSingleton>();
            state.RequireForUpdate<GameEffectEvent>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var elapsedTime = SystemAPI.Time.ElapsedTime;
            var landings = new NativeList<Entity>(Allocator.Temp);

            foreach (var (control, body, slam, animationRequest, entity) in SystemAPI
                         .Query<RefRO<ThirdPersonCharacterControl>, RefRW<KinematicCharacterBody>,
                             RefRW<BearSlam>, RefRW<BearAnimationRequest>>()
                         .WithEntityAccess())
            {
                if (slam.ValueRO.IsSlamming)
                {
                    if (!body.ValueRO.IsGrounded) continue;

                    slam.ValueRW.IsSlamming = false;
                    slam.ValueRW.JumpLockedUntil = elapsedTime + slam.ValueRO.JumpLockTime;
                    landings.Add(entity);
                    continue;
                }

                if (!control.ValueRO.Attack || body.ValueRO.IsGrounded) continue;

                slam.ValueRW.IsSlamming = true;
                body.ValueRW.RelativeVelocity = new float3(0f, -slam.ValueRO.PlungeSpeed, 0f);
                animationRequest.ValueRW.Set(AnimationStateEnum.Slam);
            }

            if (landings.Length == 0) return;

            var collisionWorld = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
            var effects = new NativeList<GameEffectEvent>(Allocator.Temp);

            for (var i = 0; i < landings.Length; i++)
            {
                var bear = landings[i];
                var slam = state.EntityManager.GetComponentData<BearSlam>(bear);
                var position = state.EntityManager.GetComponentData<LocalTransform>(bear).Position;

                effects.Add(new GameEffectEvent { Type = GameEffectType.SlamImpact, Position = position });

                AttackUtility.HitChildrenInSphere(ref state, _childQuery, new ChildSphereHit
                {
                    Center = position,
                    Radius = slam.Radius,
                    Damage = 1,
                    Attacker = bear,
                    ScorePerKill = ScoreValues.SlamKill,
                    PushOrigin = position,
                    PushSpeed = slam.PushSpeed,
                    PushUpSpeed = PushUpSpeed
                });

                AttackUtility.HitBarriersInSphere(ref state, collisionWorld, position, slam.Radius, bear,
                    ref effects);
            }

            SystemAPI.GetSingletonBuffer<GameEffectEvent>().AddRange(effects.AsArray());
        }
    }
}
