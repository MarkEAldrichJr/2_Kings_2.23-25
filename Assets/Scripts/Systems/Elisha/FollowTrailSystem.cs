using Authoring;
using Authoring.Elisha;
using Component;
using ProjectDawn.Navigation;
using Systems.General;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Systems.Elisha
{
    /// <summary>
    /// Moves Elisha from walking point to walking point. Reaching the halfway point raises the
    /// city gate at the last point, sends a wave of children and makes spawns more frequent.
    /// Three quarters of the way sends another wave, and reaching the gate wins the game.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial struct FollowTrailSystem : ISystem
    {
        private const float ArrivalDistanceSq = 2f;

        private EntityQuery _followTrailQuery;
        private EntityQuery _walkPointQuery;
        private EntityQuery _playerQuery;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            var followBuilder = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<FollowTrail, LocalTransform>()
                .WithNone<RequirePlayerTag, FollowTrailStartTag>();
            _followTrailQuery = state.GetEntityQuery(followBuilder);

            var walkPointBuilder = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<WalkingPoint, LocalToWorld>();
            _walkPointQuery = state.GetEntityQuery(walkPointBuilder);
            _playerQuery = state.GetEntityQuery(new EntityQueryBuilder(Allocator.Temp).WithAll<PlayerScore>());

            state.RequireForUpdate(_followTrailQuery);
            state.RequireForUpdate(_walkPointQuery);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var reachedPoint = Entity.Null;
            var elisha = Entity.Null;

            foreach (var (trail, trans, body, entity) in SystemAPI
                         .Query<RefRW<FollowTrail>, RefRO<LocalTransform>, RefRW<AgentBody>>()
                         .WithNone<RequirePlayerTag, FollowTrailStartTag>()
                         .WithEntityAccess())
            {
                var targetPos =  state.EntityManager.GetComponentData<LocalToWorld>(trail.ValueRO.Target).Position;
                var dist = math.distancesq(targetPos, trans.ValueRO.Position);

                if (dist > ArrivalDistanceSq) continue;

                reachedPoint = trail.ValueRO.Target;
                elisha = entity;

                var nextPos = state.EntityManager.GetComponentData<WalkingPoint>(trail.ValueRO.Target).NextPoint;
                trail.ValueRW.Target = nextPos;

                targetPos = state.EntityManager.GetComponentData<LocalToWorld>(trail.ValueRO.Target).Position;
                body.ValueRW.SetDestination(targetPos);
            }

            if (reachedPoint != Entity.Null && SystemAPI.HasComponent<TrailMilestones>(elisha))
                HandleMilestone(ref state, elisha, reachedPoint);
        }

        private void HandleMilestone(ref SystemState state, Entity elisha, Entity reachedPoint)
        {
            var milestones = SystemAPI.GetComponent<TrailMilestones>(elisha);

            if (!milestones.HasGateSpawned && reachedPoint == milestones.HalfwayPoint)
            {
                milestones.HasGateSpawned = true;
                SystemAPI.SetComponent(elisha, milestones);
                SpawnCityGate(ref state, milestones);
                StartHalfwayWave(ref state);
            }
            else if (reachedPoint == milestones.ThreeQuarterPoint)
            {
                if (SystemAPI.TryGetSingleton<DifficultySettings>(out var settings))
                    QueueWave(ref state, settings.ThreeQuarterWave);
            }
            else if (milestones.HasGateSpawned && reachedPoint == milestones.LastPoint)
            {
                //Elisha has reached the city. GameOverSceneSystem tallies the scores.
                var gameEnd = state.EntityManager.CreateEntity();
                state.EntityManager.AddComponent<GameOverTag>(gameEnd);
                state.EntityManager.AddComponent<GameWonTag>(gameEnd);
            }
        }

        private void StartHalfwayWave(ref SystemState state)
        {
            if (!SystemAPI.TryGetSingleton<DifficultySettings>(out var settings)) return;

            QueueWave(ref state, settings.HalfwayWave);
            if (SystemAPI.TryGetSingletonRW<DifficultyCurrent>(out var current))
                current.ValueRW.SpawnRateMultiplier = settings.HalfwaySpawnRateMultiplier;
        }

        /// <summary>
        /// ChildWaveSystem spawns the queued children ahead of Elisha over the next few frames.
        /// The wave grows with the number of players.
        /// </summary>
        private void QueueWave(ref SystemState state, in ChildWave wave)
        {
            if (!SystemAPI.TryGetSingleton<DifficultySettings>(out var settings)) return;
            if (!SystemAPI.TryGetSingletonRW<ChildWaveState>(out var waves)) return;

            var multiplier = settings.GetPlayerSpawnMultiplier(_playerQuery.CalculateEntityCount());
            waves.ValueRW.Pending += wave.Scaled(multiplier);
        }

        /// <summary>
        /// Places the gate on the last walking point, facing back down the trail toward Elisha.
        /// </summary>
        private void SpawnCityGate(ref SystemState state, in TrailMilestones milestones)
        {
            if (!SystemAPI.TryGetSingleton<EntityPrefabComponent>(out var prefabs)) return;
            if (prefabs.CityGate == Entity.Null) return;

            var gatePosition = SystemAPI.GetComponent<LocalToWorld>(milestones.LastPoint).Position;
            var approachFrom = SystemAPI.GetComponent<LocalToWorld>(milestones.PointBeforeLast).Position;
            var facing = approachFrom - gatePosition;
            facing.y = 0f;

            if (SystemAPI.TryGetSingletonBuffer<GameEffectEvent>(out var effects))
                effects.Add(new GameEffectEvent { Type = GameEffectType.GateAppear, Position = gatePosition });

            //Structural change: no component references are used after this.
            var gate = state.EntityManager.Instantiate(prefabs.CityGate);
            var transform = state.EntityManager.GetComponentData<LocalTransform>(gate);
            transform.Position = gatePosition;
            transform.Rotation = quaternion.LookRotationSafe(math.normalizesafe(facing, math.forward()), math.up());
            state.EntityManager.SetComponentData(gate, transform);
        }
    }
}
