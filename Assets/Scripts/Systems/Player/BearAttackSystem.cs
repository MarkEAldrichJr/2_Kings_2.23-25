using Authoring;
using Authoring.Child;
using Component;
using Component.NPCs;
using Imported.Samples.Character_Controller._1._3._12.Standard_Characters.ThirdPerson.Scripts;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Systems.Player
{
    [UpdateAfter(typeof(Animations.AnimationStateDiscoverySystem))]
    public partial struct BearAttackSystem : ISystem
    {
        private EntityQuery _bearQuery;
        private EntityQuery _childQuery;
        private ComponentLookup<Knockback> _largeChildLookup;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _bearQuery = state.GetEntityQuery(
                new EntityQueryBuilder(Allocator.Temp)
                    .WithAll<LocalTransform, BearAttack>());

            _childQuery = state.GetEntityQuery(
                new EntityQueryBuilder(Allocator.Temp)
                    .WithAll<ChildTag, LocalTransform>()
                    .WithAllRW<HitsToKill>());

            state.RequireForUpdate(_childQuery);
            state.RequireForUpdate(_bearQuery);
            _largeChildLookup = state.GetComponentLookup<Knockback>(true);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var elapsedTime = SystemAPI.Time.ElapsedTime;

            foreach (var (control, attack) in SystemAPI
                         .Query<RefRO<ThirdPersonCharacterControl>, RefRW<BearAttack>>())
            {
                if (!control.ValueRO.Attack) continue;
                if (attack.ValueRO.FrameCooldownFinishes > elapsedTime)
                    continue;

                attack.ValueRW.FrameCooldownFinishes =
                    elapsedTime + attack.ValueRO.CooldownTime;

                attack.ValueRW.FrameToHit =
                    elapsedTime + attack.ValueRO.AnimationDelay;

                attack.ValueRW.HasHit = false;
            }

            var attacks = _bearQuery.ToComponentDataArray<BearAttack>(Allocator.TempJob);
            if (!AnyAttackLandsThisFrame(attacks, elapsedTime))
            {
                attacks.Dispose();
                return;
            }

            _largeChildLookup.Update(ref state);
            var transforms = _bearQuery.ToComponentDataArray<LocalTransform>(Allocator.TempJob);
            var bearEntities = _bearQuery.ToEntityArray(Allocator.TempJob);

            //The job writes with AddNoResize, so the lists need room for every bear hitting every child.
            var maxHits = _childQuery.CalculateEntityCount() * attacks.Length;
            var killList = new NativeList<Entity>(maxHits, Allocator.TempJob);
            var knockbackRequests = new NativeList<KnockbackRequestData>(maxHits, Allocator.TempJob);

            new KillEvilChildrenJob
            {
                TimeElapsed = elapsedTime,
                BearAttacks = attacks,
                Transforms = transforms,
                BearEntities = bearEntities,
                KillList = killList.AsParallelWriter(),
                KnockbackRequests = knockbackRequests.AsParallelWriter(),
                LargeChildLookup = _largeChildLookup
            }.ScheduleParallel(_childQuery, state.Dependency).Complete();

            //If two children knock the same bear back in one frame, the last request wins.
            foreach (var request in knockbackRequests)
            {
                state.EntityManager.AddComponentData(request.Target, new KnockbackRequest
                {
                    Direction = request.Direction,
                    Force = request.Force
                });
            }
            state.EntityManager.AddComponent<KillTag>(killList.AsArray());

            attacks.Dispose();
            transforms.Dispose();
            bearEntities.Dispose();
            killList.Dispose();
            knockbackRequests.Dispose();
        }

        private static bool AnyAttackLandsThisFrame(NativeArray<BearAttack> attacks, double elapsedTime)
        {
            for (var i = 0; i < attacks.Length; i++)
            {
                if (!attacks[i].HasHit && attacks[i].FrameToHit <= elapsedTime)
                    return true;
            }
            return false;
        }
    }

    public struct KnockbackRequestData
    {
        public Entity Target;
        public float3 Direction;
        public float Force;
    }

    /// <summary>
    /// Takes all the children, gets their distance from the BearAttackEntity,
    /// and adds them to the kill list if they're close enough.
    /// </summary>
    [BurstCompile]
    [WithAll(typeof(ChildTag))]
    public partial struct KillEvilChildrenJob : IJobEntity
    {
        public double TimeElapsed;
        [ReadOnly] public NativeArray<BearAttack> BearAttacks;
        [ReadOnly] public NativeArray<LocalTransform> Transforms;
        [ReadOnly] public NativeArray<Entity> BearEntities;
        [ReadOnly] public ComponentLookup<Knockback> LargeChildLookup;
        [WriteOnly] public NativeList<Entity>.ParallelWriter KillList;
        [WriteOnly] public NativeList<KnockbackRequestData>.ParallelWriter KnockbackRequests;

        private void Execute(Entity entity, in LocalTransform transform, ref HitsToKill hits)
        {
            var isOnKillList = false;
            for (var i = 0; i < Transforms.Length; i++)
            {
                if (BearAttacks[i].HasHit) continue;
                if (BearAttacks[i].FrameToHit > TimeElapsed) continue;

                //Get position of the attack sphere
                var attackPosition = Transforms[i].Position +
                                     Transforms[i].Forward() *
                                     BearAttacks[i].DistanceForward;

                var distanceToAttack = math.distance(attackPosition, transform.Position);
                if (distanceToAttack >= BearAttacks[i].Radius) continue;

                //Large children add a knockback force when attacked.
                if (LargeChildLookup.TryGetComponent(entity, out var knockbackComp))
                {
                    // Get horizontal-only direction from child to bear (away from child)
                    var towardBear = Transforms[i].Position - transform.Position;
                    towardBear.y = 0f;
                    var horizontalDir = math.normalizesafe(towardBear, math.forward());

                    // Build a unit launch vector at the child's fixed upward angle
                    var launchAngle = math.radians(knockbackComp.LaunchAngle);
                    var knockDir = new float3(
                        horizontalDir.x * math.cos(launchAngle),
                        math.sin(launchAngle),
                        horizontalDir.z * math.cos(launchAngle)
                    );

                    KnockbackRequests.AddNoResize(new KnockbackRequestData
                    {
                        Target = BearEntities[i],
                        Direction = knockDir,
                        Force = knockbackComp.Force
                    });
                }

                hits.Value--;
                if (hits.Value > 0 || isOnKillList) continue;

                //Only list a child once, even if two bears finish it off in the same frame.
                KillList.AddNoResize(entity);
                isOnKillList = true;
            }
        }
    }


    [UpdateAfter(typeof(ObstacleAttackSystem))]
    public partial struct BearAttackResetSystem : ISystem
    {
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var elapsedTime = SystemAPI.Time.ElapsedTime;
            foreach (var attack in SystemAPI
                         .Query<RefRW<BearAttack>>())
            {
                if (!attack.ValueRO.HasHit && attack.ValueRO.FrameToHit <= elapsedTime)
                {
                    attack.ValueRW.HasHit = true;
                }
            }
        }
    }
}
