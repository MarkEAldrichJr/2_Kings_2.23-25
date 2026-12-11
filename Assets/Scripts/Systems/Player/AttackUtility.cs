using Authoring;
using Authoring.Child;
using Component;
using Component.NPCs;
using Systems.General;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Systems.Player
{
    /// <summary>
    /// A sphere of damage against children. Shared by the swipe, the slam and the child projectile.
    /// </summary>
    public struct ChildSphereHit
    {
        public float3 Center;
        public float Radius;
        public int Damage;

        /// <summary>The bear that gets the score. Entity.Null for none.</summary>
        public Entity Attacker;
        public int ScorePerKill;

        /// <summary>Killed children are thrown away from this point.</summary>
        public float3 PushOrigin;
        public float PushSpeed;
        public float PushUpSpeed;

        /// <summary>Large children knock the attacker back when hit. Only the swipe does this.</summary>
        public bool TriggersKnockback;
    }

    public static class AttackUtility
    {
        /// <summary>
        /// Damages every living child inside the sphere. Children that run out of hits get a
        /// KillTag and a DeathImpulse, and the attacker gets the score. Returns the number killed.
        /// </summary>
        /// <param name="childQuery">Must be ChildTag + LocalTransform + HitsToKill, without KillTag.</param>
        public static int HitChildrenInSphere(ref SystemState state, EntityQuery childQuery, in ChildSphereHit hit)
        {
            var entityManager = state.EntityManager;
            var children = childQuery.ToEntityArray(Allocator.Temp);
            var transforms = childQuery.ToComponentDataArray<LocalTransform>(Allocator.Temp);
            var killed = new NativeList<Entity>(Allocator.Temp);
            var impulses = new NativeList<float3>(Allocator.Temp);

            var radiusSq = hit.Radius * hit.Radius;
            var hasKnockback = false;
            var knockback = default(KnockbackRequest);

            for (var i = 0; i < children.Length; i++)
            {
                var childPosition = transforms[i].Position;
                if (math.distancesq(childPosition, hit.Center) >= radiusSq) continue;

                var child = children[i];
                if (hit.TriggersKnockback && entityManager.HasComponent<Knockback>(child))
                {
                    knockback = GetKnockback(entityManager.GetComponentData<Knockback>(child),
                        childPosition, hit.PushOrigin);
                    hasKnockback = true;
                }

                var hitsToKill = entityManager.GetComponentData<HitsToKill>(child);
                hitsToKill.Value -= hit.Damage;
                if (hitsToKill.Value > 0)
                {
                    entityManager.SetComponentData(child, hitsToKill);
                    KnockDown(entityManager, child, GetFlingVelocity(childPosition, hit));
                    continue;
                }

                killed.Add(child);
                impulses.Add(GetFlingVelocity(childPosition, hit));
            }

            //Structural changes from here on.
            for (var i = 0; i < killed.Length; i++)
            {
                entityManager.AddComponent<KillTag>(killed[i]);
                entityManager.AddComponentData(killed[i], new DeathImpulse { Value = impulses[i] });
            }

            if (hasKnockback && entityManager.Exists(hit.Attacker))
                entityManager.AddComponentData(hit.Attacker, knockback);

            AwardScore(entityManager, hit.Attacker, killed.Length * hit.ScorePerKill, killed.Length, 0);
            return killed.Length;
        }

        /// <summary>
        /// Takes one hit off every barrier touching the sphere and queues its hit or break effect.
        /// Returns the number of barriers destroyed.
        /// </summary>
        public static int HitBarriersInSphere(ref SystemState state, in CollisionWorld collisionWorld,
            float3 center, float radius, Entity attacker, ref NativeList<GameEffectEvent> effects)
        {
            var overlaps = new NativeList<DistanceHit>(Allocator.Temp);
            if (!collisionWorld.OverlapSphere(center, radius, ref overlaps, CollisionFilter.Default))
                return 0;

            var entityManager = state.EntityManager;
            var seen = new NativeList<Entity>(Allocator.Temp);
            var killList = new NativeList<Entity>(Allocator.Temp);
            var broken = 0;

            for (var i = 0; i < overlaps.Length; i++)
            {
                var barrier = overlaps[i].Entity;
                if (seen.Contains(barrier)) continue;
                seen.Add(barrier);

                if (!entityManager.HasComponent<ObstacleTag>(barrier) ||
                    !entityManager.HasComponent<HitsToKill>(barrier) ||
                    entityManager.HasComponent<KillTag>(barrier)) continue;

                var material = entityManager.HasComponent<Barrier>(barrier)
                    ? entityManager.GetComponentData<Barrier>(barrier).Material
                    : BarrierMaterial.Wood;

                var hitsToKill = entityManager.GetComponentData<HitsToKill>(barrier);
                hitsToKill.Value--;

                if (hitsToKill.Value > 0)
                {
                    entityManager.SetComponentData(barrier, hitsToKill);
                    effects.Add(new GameEffectEvent
                    {
                        Type = GetBarrierEffect(material, false),
                        Position = overlaps[i].Position
                    });
                    continue;
                }

                broken++;
                CollectWithChildren(entityManager, barrier, ref killList);
                effects.Add(new GameEffectEvent
                {
                    Type = GetBarrierEffect(material, true),
                    Position = entityManager.GetComponentData<LocalToWorld>(barrier).Position
                });
            }

            //Structural changes from here on.
            entityManager.AddComponent<KillTag>(killList.AsArray());
            AwardScore(entityManager, attacker, broken * ScoreValues.BarrierBroken, 0, broken);
            return broken;
        }

        /// <summary>
        /// A child that survives a hit is thrown and gets back up (ChildKnockdownSystem). Large
        /// children, the ones that knock the bear back, stay on their feet.
        /// </summary>
        private static void KnockDown(EntityManager entityManager, Entity child, float3 throwVelocity)
        {
            if (!entityManager.HasComponent<KnockedDown>(child)) return;
            if (entityManager.HasComponent<Knockback>(child)) return;

            entityManager.SetComponentData(child, new KnockedDown { ThrowVelocity = throwVelocity });
            entityManager.SetComponentEnabled<KnockedDown>(child, true);
        }

        public static void AwardScore(EntityManager entityManager, Entity bear, int points, int kills,
            int barriersBroken)
        {
            if (points == 0 && kills == 0 && barriersBroken == 0) return;
            if (!entityManager.Exists(bear) || !entityManager.HasComponent<PlayerScore>(bear)) return;

            var score = entityManager.GetComponentData<PlayerScore>(bear);
            score.Score += points;
            score.Kills += kills;
            score.BarriersBroken += barriersBroken;

            //Every attack scores a different amount per kill, so that says which attack it was.
            if (kills > 0)
            {
                switch ((points - barriersBroken * ScoreValues.BarrierBroken) / kills)
                {
                    case ScoreValues.SwipeKill: score.SwipeKills += kills; break;
                    case ScoreValues.SlamKill: score.SlamKills += kills; break;
                    case ScoreValues.DevourKill: score.DevourKills += kills; break;
                    case ScoreValues.ProjectileKill: score.ProjectileKills += kills; break;
                }
            }

            entityManager.SetComponentData(bear, score);
        }

        private static GameEffectType GetBarrierEffect(BarrierMaterial material, bool isBroken)
        {
            switch (material)
            {
                case BarrierMaterial.Cobblestone:
                    return isBroken ? GameEffectType.CobblestoneBreak : GameEffectType.CobblestoneHit;
                case BarrierMaterial.Stone:
                    return isBroken ? GameEffectType.StoneBreak : GameEffectType.StoneHit;
                default:
                    return isBroken ? GameEffectType.WoodBreak : GameEffectType.WoodHit;
            }
        }

        /// <summary>
        /// A barrier's visible pieces are child entities, possibly nested.
        /// </summary>
        private static void CollectWithChildren(EntityManager entityManager, Entity root,
            ref NativeList<Entity> result)
        {
            var start = result.Length;
            result.Add(root);

            //result doubles as the work queue: everything after 'start' still needs its children added
            for (var i = start; i < result.Length; i++)
            {
                if (!entityManager.HasBuffer<Child>(result[i])) continue;

                var children = entityManager.GetBuffer<Child>(result[i], true);
                for (var c = 0; c < children.Length; c++)
                    result.Add(children[c].Value);
            }
        }

        private static float3 GetFlingVelocity(float3 childPosition, in ChildSphereHit hit)
        {
            var away = childPosition - hit.PushOrigin;
            away.y = 0f;
            var direction = math.normalizesafe(away, math.forward());
            return direction * hit.PushSpeed + math.up() * hit.PushUpSpeed;
        }

        private static KnockbackRequest GetKnockback(in Knockback knockback, float3 childPosition,
            float3 bearPosition)
        {
            // Horizontal direction from the child to the bear, tilted up by the child's launch angle
            var towardBear = bearPosition - childPosition;
            towardBear.y = 0f;
            var horizontal = math.normalizesafe(towardBear, math.forward());
            var launchAngle = math.radians(knockback.LaunchAngle);

            return new KnockbackRequest
            {
                Direction = new float3(
                    horizontal.x * math.cos(launchAngle),
                    math.sin(launchAngle),
                    horizontal.z * math.cos(launchAngle)),
                Force = knockback.Force
            };
        }
    }
}
