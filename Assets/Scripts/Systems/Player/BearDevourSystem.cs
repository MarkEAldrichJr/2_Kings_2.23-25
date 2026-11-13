using Authoring;
using Component;
using Component.NPCs;
using Imported.Samples.Character_Controller._1._3._12.Standard_Characters.ThirdPerson.Scripts;
using Mono;
using Systems.General;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using UnityEngine;

namespace Systems.Player
{
    /// <summary>
    /// Devour. The first press eats the nearest child in front of the bear, whatever its hit points.
    /// A second press within the hold time fires it as a projectile; otherwise it is swallowed.
    /// Not Burst compiled: it hides and shows the child's avatar GameObject.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(FixedStepSimulationSystemGroup))]
    [UpdateBefore(typeof(BearAttackSystem))]
    public partial struct BearDevourSystem : ISystem
    {
        //Stops a double tap from eating a child and firing it in the same breath.
        private const double MinTimeBeforeSpit = 0.35d;
        private const double CooldownAfterSpit = 0.5d;
        private const float MouthForward = 1.8f;
        private const float MouthHeight = 1f;
        private const float ProjectileRadius = 1.2f;
        private const float ProjectileGravity = 12f;
        private const double ProjectileLifetime = 4d;
        private const int ProjectileMaxKills = 6;

        private EntityQuery _bearQuery;
        private EntityQuery _childQuery;

        public void OnCreate(ref SystemState state)
        {
            _bearQuery = state.GetEntityQuery(
                new EntityQueryBuilder(Allocator.Temp)
                    .WithAll<BearDevour, LocalTransform, ThirdPersonCharacterControl, BearAnimationRequest>());

            //Only children whose avatar has spawned can be eaten, because the avatar becomes the projectile.
            _childQuery = state.GetEntityQuery(
                new EntityQueryBuilder(Allocator.Temp)
                    .WithAll<ChildTag, LocalTransform, AnimatorRefComponent>()
                    .WithNone<KillTag>());

            state.RequireForUpdate(_bearQuery);
            state.RequireForUpdate<GameEffectEvent>();
        }

        public void OnUpdate(ref SystemState state)
        {
            var entityManager = state.EntityManager;
            var elapsedTime = SystemAPI.Time.ElapsedTime;
            var effects = new NativeList<GameEffectEvent>(Allocator.Temp);
            var bears = _bearQuery.ToEntityArray(Allocator.Temp);

            for (var i = 0; i < bears.Length; i++)
            {
                var bear = bears[i];
                var devour = entityManager.GetComponentData<BearDevour>(bear);
                var transform = entityManager.GetComponentData<LocalTransform>(bear);
                var mouth = transform.Position + transform.Forward() * MouthForward + math.up() * MouthHeight;

                if (devour.HasChild && elapsedTime >= devour.ExpireTime)
                {
                    //Held too long: the child is swallowed and lost.
                    var held = devour.HeldAvatar.Value;
                    if (held) Object.Destroy(held);

                    devour.HasChild = false;
                    devour.HeldAvatar = default;
                    entityManager.SetComponentData(bear, devour);
                    effects.Add(new GameEffectEvent { Type = GameEffectType.Swallow, Position = mouth });
                }

                if (!entityManager.GetComponentData<ThirdPersonCharacterControl>(bear).Devour) continue;

                if (devour.HasChild)
                {
                    if (elapsedTime < devour.CanSpitTime) continue;

                    FireChild(entityManager, bear, ref devour, transform, mouth, elapsedTime);
                    RequestAnimation(entityManager, bear, AnimationStateEnum.Spit);
                    effects.Add(new GameEffectEvent { Type = GameEffectType.Spit, Position = mouth });
                }
                else
                {
                    if (elapsedTime < devour.CooldownFinishes) continue;

                    devour.CooldownFinishes = elapsedTime + devour.BiteCooldown;
                    RequestAnimation(entityManager, bear, AnimationStateEnum.Devour);

                    if (TryFindChildInFront(entityManager, devour, transform, out var child))
                    {
                        EatChild(entityManager, bear, child, ref devour, elapsedTime);
                        effects.Add(new GameEffectEvent { Type = GameEffectType.Devour, Position = mouth });
                    }
                }

                entityManager.SetComponentData(bear, devour);
            }

            if (effects.Length > 0)
                SystemAPI.GetSingletonBuffer<GameEffectEvent>().AddRange(effects.AsArray());
        }

        private bool TryFindChildInFront(EntityManager entityManager, in BearDevour devour,
            in LocalTransform bearTransform, out Entity closestChild)
        {
            var children = _childQuery.ToEntityArray(Allocator.Temp);
            var transforms = _childQuery.ToComponentDataArray<LocalTransform>(Allocator.Temp);
            var forward = bearTransform.Forward();
            var closestDistanceSq = devour.Range * devour.Range;
            closestChild = Entity.Null;

            for (var i = 0; i < children.Length; i++)
            {
                var toChild = transforms[i].Position - bearTransform.Position;
                var distanceSq = math.lengthsq(toChild);
                if (distanceSq >= closestDistanceSq) continue;

                toChild.y = 0f;
                if (math.dot(math.normalizesafe(toChild, forward), forward) < devour.MinFacingDot) continue;

                closestDistanceSq = distanceSq;
                closestChild = children[i];
            }

            return closestChild != Entity.Null;
        }

        /// <summary>
        /// The child entity dies, but its avatar is kept hidden inside the bear to be fired later.
        /// </summary>
        private static void EatChild(EntityManager entityManager, Entity bear, Entity child,
            ref BearDevour devour, double elapsedTime)
        {
            var animator = entityManager.GetComponentData<AnimatorRefComponent>(child).AnimatorGo.Value;
            var avatar = animator ? animator.gameObject : null;
            if (avatar)
            {
                //A knocked down child is a live ragdoll. It has to stop being one before it is carried.
                ChildRagdoll.Recover(avatar);
                ChildRagdoll.StopCharacterBehaviours(avatar);
                ChildRagdoll.SetVisible(avatar, false);
            }

            devour.HasChild = avatar;
            devour.HeldAvatar = avatar;
            devour.ExpireTime = elapsedTime + devour.HoldTime;
            devour.CanSpitTime = elapsedTime + MinTimeBeforeSpit;

            //Removing the avatar reference stops KillObjectAvatars from destroying or ragdolling it.
            entityManager.RemoveComponent<AnimatorRefComponent>(child);
            entityManager.AddComponent<KillTag>(child);

            AttackUtility.AwardScore(entityManager, bear, ScoreValues.DevourKill, 1, 0);
        }

        private static void FireChild(EntityManager entityManager, Entity bear, ref BearDevour devour,
            in LocalTransform bearTransform, float3 mouth, double elapsedTime)
        {
            var avatar = devour.HeldAvatar.Value;
            devour.HasChild = false;
            devour.HeldAvatar = default;
            devour.CooldownFinishes = elapsedTime + CooldownAfterSpit;
            if (!avatar) return;

            var angle = math.radians(devour.SpitAngle);
            var direction = bearTransform.Forward() * math.cos(angle) + math.up() * math.sin(angle);

            avatar.transform.position = mouth;
            ChildRagdoll.SetVisible(avatar, true);

            var projectile = entityManager.CreateEntity();
            entityManager.SetName(projectile, "Child Projectile");
            entityManager.AddComponentData(projectile, LocalTransform.FromPosition(mouth));
            entityManager.AddComponentData(projectile, new ChildProjectile
            {
                Velocity = direction * devour.SpitSpeed,
                Gravity = ProjectileGravity,
                Radius = ProjectileRadius,
                KillsLeft = ProjectileMaxKills,
                ExpireTime = elapsedTime + ProjectileLifetime,
                Owner = bear,
                Avatar = avatar
            });
        }

        private static void RequestAnimation(EntityManager entityManager, Entity bear, AnimationStateEnum state)
        {
            var request = entityManager.GetComponentData<BearAnimationRequest>(bear);
            request.Set(state);
            entityManager.SetComponentData(bear, request);
        }
    }

    /// <summary>
    /// Flies fired children along an arc. They kill the children they pass through and stop at
    /// the first barrier or piece of terrain, which takes a hit.
    /// Not Burst compiled: it moves the avatar GameObject and turns it into a ragdoll on impact.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(BearDevourSystem))]
    public partial struct ChildProjectileSystem : ISystem
    {
        private const float SpinDegreesPerSecond = 720f;
        private const float BarrierHitRadius = 1.5f;
        private const float ImpactVelocityKept = 0.35f;
        
        //Child positions are at their feet, and the projectile flies at about chest height.
        private const float ChildCenterHeight = 0.8f;

        private EntityQuery _projectileQuery;
        private EntityQuery _childQuery;

        public void OnCreate(ref SystemState state)
        {
            _projectileQuery = state.GetEntityQuery(
                new EntityQueryBuilder(Allocator.Temp)
                    .WithAll<ChildProjectile, LocalTransform>());

            _childQuery = state.GetEntityQuery(
                new EntityQueryBuilder(Allocator.Temp)
                    .WithAll<ChildTag, LocalTransform, HitsToKill>()
                    .WithNone<KillTag>());

            state.RequireForUpdate(_projectileQuery);
            state.RequireForUpdate<PhysicsWorldSingleton>();
            state.RequireForUpdate<GameEffectEvent>();
        }

        public void OnUpdate(ref SystemState state)
        {
            var entityManager = state.EntityManager;
            var deltaTime = SystemAPI.Time.DeltaTime;
            var elapsedTime = SystemAPI.Time.ElapsedTime;
            var collisionWorld = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
            var effects = new NativeList<GameEffectEvent>(Allocator.Temp);
            var castHits = new NativeList<ColliderCastHit>(Allocator.Temp);
            var projectiles = _projectileQuery.ToEntityArray(Allocator.Temp);

            for (var i = 0; i < projectiles.Length; i++)
            {
                var entity = projectiles[i];
                var projectile = entityManager.GetComponentData<ChildProjectile>(entity);
                var avatar = projectile.Avatar.Value;
                if (!avatar)
                {
                    //The avatar went away with its scene.
                    entityManager.DestroyEntity(entity);
                    continue;
                }

                var transform = entityManager.GetComponentData<LocalTransform>(entity);
                projectile.Velocity.y -= projectile.Gravity * deltaTime;

                var step = projectile.Velocity * deltaTime;
                var stepLength = math.length(step);
                var direction = math.normalizesafe(step, math.forward());
                var hasHitWorld = TryGetWorldHit(entityManager, collisionWorld, ref castHits,
                    transform.Position, direction, stepLength, projectile.Radius * 0.5f, out var hitDistance);

                transform.Position += direction * (hasHitWorld ? hitDistance : stepLength);
                transform = transform.Rotate(quaternion.AxisAngle(math.right(),
                    math.radians(SpinDegreesPerSecond) * deltaTime));
                avatar.transform.SetPositionAndRotation(transform.Position, transform.Rotation);

                projectile.KillsLeft -= AttackUtility.HitChildrenInSphere(ref state, _childQuery,
                    new ChildSphereHit
                    {
                        Center = transform.Position - math.up() * ChildCenterHeight,
                        Radius = projectile.Radius,
                        Damage = int.MaxValue,
                        Attacker = projectile.Owner,
                        ScorePerKill = ScoreValues.ProjectileKill,
                        PushOrigin = transform.Position - direction,
                        PushSpeed = math.length(projectile.Velocity) * 0.5f,
                        PushUpSpeed = 5f
                    });

                var isFinished = hasHitWorld || projectile.KillsLeft <= 0 || elapsedTime >= projectile.ExpireTime;
                if (!isFinished)
                {
                    entityManager.SetComponentData(entity, projectile);
                    entityManager.SetComponentData(entity, transform);
                    continue;
                }

                if (hasHitWorld)
                {
                    AttackUtility.HitBarriersInSphere(ref state, collisionWorld, transform.Position,
                        BarrierHitRadius, projectile.Owner, ref effects);
                }

                effects.Add(new GameEffectEvent
                {
                    Type = GameEffectType.ProjectileImpact,
                    Position = transform.Position
                });

                var impactVelocity = (Vector3)(projectile.Velocity * ImpactVelocityKept);
                if (hasHitWorld) impactVelocity = new Vector3(-impactVelocity.x, 3f, -impactVelocity.z);
                ChildRagdoll.LaunchOrDestroy(avatar, impactVelocity);

                entityManager.DestroyEntity(entity);
            }

            if (effects.Length > 0)
                SystemAPI.GetSingletonBuffer<GameEffectEvent>().AddRange(effects.AsArray());
        }

        /// <summary>
        /// Sweeps the projectile forward and returns the nearest thing it hits that isn't a bear.
        /// </summary>
        private static bool TryGetWorldHit(EntityManager entityManager, in CollisionWorld collisionWorld,
            ref NativeList<ColliderCastHit> castHits, float3 origin, float3 direction, float distance,
            float radius, out float hitDistance)
        {
            hitDistance = distance;
            castHits.Clear();
            if (distance <= 0f) return false;
            if (!collisionWorld.SphereCastAll(origin, radius, direction, distance, ref castHits,
                    CollisionFilter.Default)) return false;

            var hasHit = false;
            for (var i = 0; i < castHits.Length; i++)
            {
                if (entityManager.HasComponent<BearTag>(castHits[i].Entity)) continue;

                var thisDistance = castHits[i].Fraction * distance;
                if (hasHit && thisDistance >= hitDistance) continue;

                hitDistance = thisDistance;
                hasHit = true;
            }

            return hasHit;
        }
    }
}
