using Authoring;
using Authoring.Elisha;
using Component;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using Utility;
using Random = Unity.Mathematics.Random;

namespace Systems
{
    public partial struct ChildSpawnerSystem : ISystem
    {
        private const float MaxFrameTimeToSpawn = 1f / 30f;

        private EntityQuery _elishaQuery;
        private EntityQuery _playerQuery;
        private Random _random;

        //Not Burst compiled: the random seed comes from the system clock.
        public void OnCreate(ref SystemState state)
        {
            _random = RandomUtility.CreateTimeSeeded(1u);

            state.RequireForUpdate<DifficultySettings>();
            state.RequireForUpdate<DifficultyCurrent>();
            state.RequireForUpdate<EntityPrefabComponent>();

            var elishaBuilder = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<FollowTrail, LocalTransform>()
                .WithNone<RequirePlayerTag>();
            _elishaQuery = state.GetEntityQuery(elishaBuilder);
            _playerQuery = state.GetEntityQuery(new EntityQueryBuilder(Allocator.Temp).WithAll<PlayerScore>());
            state.RequireForUpdate(_elishaQuery);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            //stop spawning if the framerate drops too low.
            if (SystemAPI.Time.DeltaTime > MaxFrameTimeToSpawn) return;

            var currentTime = SystemAPI.Time.ElapsedTime;
            var settings = SystemAPI.GetSingleton<DifficultySettings>();
            var current = SystemAPI.GetSingletonRW<DifficultyCurrent>();

            if (currentTime < current.ValueRO.SpawnFrame) return;

            var timeToSpawnNext = math.max(
                current.ValueRO.TimeToSpawnNext * settings.SpawnTimerRateChange,
                (double)settings.MinSpawnTime);
            current.ValueRW.TimeToSpawnNext = timeToSpawnNext;
            //More players and the halfway boost both shorten the wait, without changing the ramp itself.
            var rateMultiplier = math.max(current.ValueRO.SpawnRateMultiplier, 0.01f) *
                                 settings.GetPlayerSpawnMultiplier(_playerQuery.CalculateEntityCount());
            current.ValueRW.SpawnFrame = currentTime + timeToSpawnNext / rateMultiplier;

            var elishaPos = _elishaQuery.GetSingleton<LocalTransform>().Position;
            if (!NavMeshUtility.TryGetRandomPoint(ref _random, elishaPos,
                    settings.MinMaxSpawnDistance.x, settings.MinMaxSpawnDistance.y, out var spawnPos))
                return;

            var prefabs = SystemAPI.GetSingleton<EntityPrefabComponent>();
            var prefab = PickChildPrefab(ref _random, settings, prefabs);

            //Structural change: nothing above may be read through a RefRW after this point.
            var spawn = state.EntityManager.Instantiate(prefab);
            var trans = state.EntityManager.GetComponentData<LocalTransform>(spawn);
            trans.Position = spawnPos;
            state.EntityManager.SetComponentData(spawn, trans);
        }

        public static Entity PickChildPrefab(ref Random random, in DifficultySettings settings,
            in EntityPrefabComponent prefabs)
        {
            var roll = random.NextFloat(0f, 1f);

            if (roll < settings.SpawnBaseChance) return prefabs.BaseChild;
            if (roll < settings.SpawnFastChance) return prefabs.FastChild;
            if (roll < settings.SpawnTankyChance) return prefabs.TankyChild;
            return prefabs.LargeChild;
        }
    }
}
