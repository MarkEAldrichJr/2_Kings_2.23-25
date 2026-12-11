using Authoring;
using Authoring.Elisha;
using Component;
using Component.NPCs;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine.AI;
using Utility;
using Random = Unity.Mathematics.Random;

namespace Systems
{
    /// <summary>
    /// Spawns the milestone waves. FollowTrailSystem queues the halfway and three-quarter waves,
    /// which appear at random spots 20–50 m ahead of Elisha along the trail. This system queues
    /// the final wave when the last barrier before the gate is destroyed; it pours out of the
    /// city from behind the gate. Queued children appear a few per frame, so a big wave doesn't
    /// stall a single frame. Every wave grows with the number of players.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial struct ChildWaveSystem : ISystem
    {
        private const int MaxSpawnsPerFrame = 4;
        //A barrier counts as on the trail within this distance of it, like the trail strip in the HUD.
        private const float MaxBarrierDistanceFromTrail = 4f;
        //Wave children scatter this far to either side of the trail.
        private const float SpreadFromTrail = 9f;
        private const float NavMeshSampleRadius = 6f;
        private const int MaxPlacementAttempts = 8;
        //The final wave appears this far behind the gate, in meters.
        private const float MinDistanceBehindGate = 6f;
        private const float MaxDistanceBehindGate = 22f;

        private EntityQuery _elishaQuery;
        private EntityQuery _barrierQuery;
        private EntityQuery _playerQuery;
        private Random _random;

        //Not Burst compiled: the random seed comes from the system clock, and NavMesh is managed.
        public void OnCreate(ref SystemState state)
        {
            _random = RandomUtility.CreateTimeSeeded(7u);

            _elishaQuery = state.GetEntityQuery(new EntityQueryBuilder(Allocator.Temp)
                .WithAll<FollowTrail, TrailMilestones, LocalTransform>());
            _barrierQuery = state.GetEntityQuery(new EntityQueryBuilder(Allocator.Temp)
                .WithAll<Barrier, LocalToWorld>());
            _playerQuery = state.GetEntityQuery(new EntityQueryBuilder(Allocator.Temp).WithAll<PlayerScore>());

            state.RequireForUpdate<ChildWaveState>();
            state.RequireForUpdate<DifficultySettings>();
            state.RequireForUpdate<EntityPrefabComponent>();
            state.RequireForUpdate(_elishaQuery);
        }

        public void OnUpdate(ref SystemState state)
        {
            var elisha = _elishaQuery.GetSingletonEntity();
            var milestones = SystemAPI.GetComponent<TrailMilestones>(elisha);
            var waves = SystemAPI.GetSingleton<ChildWaveState>();
            var settings = SystemAPI.GetSingleton<DifficultySettings>();

            if (!waves.HasFoundLastBarrier && TryFindLastBarrier(ref state, milestones, out var lastBarrier))
            {
                waves.HasFoundLastBarrier = true;
                waves.LastBarrier = lastBarrier;
            }

            if (waves.HasFoundLastBarrier && !waves.HasSentFinalWave && waves.LastBarrier != Entity.Null &&
                (!SystemAPI.Exists(waves.LastBarrier) || SystemAPI.HasComponent<KillTag>(waves.LastBarrier)))
            {
                waves.HasSentFinalWave = true;
                var multiplier = settings.GetPlayerSpawnMultiplier(_playerQuery.CalculateEntityCount());
                waves.PendingFromGate += settings.FinalWave.Scaled(multiplier);
            }

            //Only spawn once the run has started: before that Elisha is waiting for a player.
            var hasStarted = !SystemAPI.HasComponent<RequirePlayerTag>(elisha) &&
                             !SystemAPI.HasComponent<FollowTrailStartTag>(elisha);
            var toSpawn = hasStarted ? math.min(waves.Pending.Total + waves.PendingFromGate.Total, MaxSpawnsPerFrame) : 0;

            var prefabs = SystemAPI.GetSingleton<EntityPrefabComponent>();
            var elishaPosition = SystemAPI.GetComponent<LocalTransform>(elisha).Position;
            var target = SystemAPI.GetComponent<FollowTrail>(elisha).Target;
            var spawns = new NativeList<(Entity Prefab, float3 Position)>(toSpawn, Allocator.Temp);

            for (var i = 0; i < toSpawn; i++)
            {
                if (waves.PendingFromGate.Total > 0)
                {
                    var prefab = TakeNextChild(ref waves.PendingFromGate, prefabs);
                    if (TryGetSpotBehindGate(ref state, milestones, out var position))
                        spawns.Add((prefab, position));
                }
                else
                {
                    var prefab = TakeNextChild(ref waves.Pending, prefabs);
                    if (TryGetSpotAhead(ref state, elishaPosition, target, milestones.LastPoint,
                            settings.WaveDistanceAhead, out var position))
                        spawns.Add((prefab, position));
                }
            }

            SystemAPI.SetSingleton(waves);

            //Structural changes last: nothing above is read through a component reference after this.
            foreach (var (prefab, position) in spawns)
            {
                var child = state.EntityManager.Instantiate(prefab);
                var transform = state.EntityManager.GetComponentData<LocalTransform>(child);
                transform.Position = position;
                state.EntityManager.SetComponentData(child, transform);
            }
        }

        /// <summary>
        /// Takes one child off the wave, cycling through the kinds so a big wave arrives mixed.
        /// </summary>
        private Entity TakeNextChild(ref ChildWave wave, in EntityPrefabComponent prefabs)
        {
            var total = wave.Total;
            var roll = _random.NextInt(0, total);

            if ((roll -= wave.Base) < 0) { wave.Base--; return prefabs.BaseChild; }
            if ((roll -= wave.Fast) < 0) { wave.Fast--; return prefabs.FastChild; }
            if ((roll -= wave.Tanky) < 0) { wave.Tanky--; return prefabs.TankyChild; }
            wave.Large--;
            return prefabs.LargeChild;
        }

        /// <summary>
        /// A NavMesh spot a random distance ahead of Elisha along the trail, scattered to the sides.
        /// The trail ends at the gate, so spots past it bunch up around the gate.
        /// </summary>
        private bool TryGetSpotAhead(ref SystemState state, float3 elishaPosition, Entity target, Entity lastPoint,
            float2 distanceAhead, out float3 spot)
        {
            for (var attempt = 0; attempt < MaxPlacementAttempts; attempt++)
            {
                var onTrail = WalkAlongTrail(ref state, elishaPosition, target, lastPoint,
                    _random.NextFloat(distanceAhead.x, distanceAhead.y));
                var offset = _random.NextFloat2Direction() * _random.NextFloat(0f, SpreadFromTrail);
                var candidate = onTrail + new float3(offset.x, 0f, offset.y);

                if (!NavMesh.SamplePosition(candidate, out var hit, NavMeshSampleRadius, NavMesh.AllAreas)) continue;
                spot = hit.position;
                return true;
            }

            spot = default;
            return false;
        }

        /// <summary>
        /// A NavMesh spot inside the city: behind the gate, on the side away from the trail.
        /// </summary>
        private bool TryGetSpotBehindGate(ref SystemState state, in TrailMilestones milestones, out float3 spot)
        {
            spot = default;
            if (!SystemAPI.Exists(milestones.LastPoint) || !SystemAPI.Exists(milestones.PointBeforeLast)) return false;

            var gate = SystemAPI.GetComponent<LocalToWorld>(milestones.LastPoint).Position;
            var approach = SystemAPI.GetComponent<LocalToWorld>(milestones.PointBeforeLast).Position;
            var intoCity = math.normalizesafe(new float3(gate.x - approach.x, 0f, gate.z - approach.z), math.forward());
            var across = new float3(intoCity.z, 0f, -intoCity.x);

            for (var attempt = 0; attempt < MaxPlacementAttempts; attempt++)
            {
                var candidate = gate +
                                intoCity * _random.NextFloat(MinDistanceBehindGate, MaxDistanceBehindGate) +
                                across * _random.NextFloat(-SpreadFromTrail, SpreadFromTrail);
                if (!NavMesh.SamplePosition(candidate, out var hit, NavMeshSampleRadius, NavMesh.AllAreas)) continue;

                //Snapping back onto the trail side would defeat the point, so keep only spots behind the gate.
                if (math.dot((float3)hit.position - gate, intoCity) < 1f) continue;
                spot = hit.position;
                return true;
            }

            return false;
        }

        private float3 WalkAlongTrail(ref SystemState state, float3 from, Entity next, Entity lastPoint, float distance)
        {
            //The trail is a loop, so stop at the gate even if the walk would go round again.
            for (var i = 0; i < 200 && SystemAPI.Exists(next); i++)
            {
                var nextPosition = SystemAPI.GetComponent<LocalToWorld>(next).Position;
                var leg = math.distance(from.xz, nextPosition.xz);
                if (leg >= distance) return math.lerp(from, nextPosition, distance / leg);

                distance -= leg;
                from = nextPosition;
                if (next == lastPoint) break;
                next = SystemAPI.GetComponent<WalkingPoint>(next).NextPoint;
            }

            return from;
        }

        /// <summary>
        /// The barrier on the trail closest to the gate, measured along the trail.
        /// Waits until the barriers have loaded with the subscene.
        /// </summary>
        private bool TryFindLastBarrier(ref SystemState state, in TrailMilestones milestones, out Entity lastBarrier)
        {
            lastBarrier = Entity.Null;
            if (_barrierQuery.IsEmpty || !SystemAPI.Exists(milestones.LastPoint)) return false;

            //The trail runs from the point after the last one round to the last one.
            var points = new NativeList<float3>(64, Allocator.Temp);
            var current = SystemAPI.GetComponent<WalkingPoint>(milestones.LastPoint).NextPoint;
            for (var i = 0; i < 500 && SystemAPI.Exists(current); i++)
            {
                points.Add(SystemAPI.GetComponent<LocalToWorld>(current).Position);
                if (current == milestones.LastPoint) break;
                current = SystemAPI.GetComponent<WalkingPoint>(current).NextPoint;
            }
            if (points.Length < 2) return false;

            var furthestAlong = -1f;
            var barriers = _barrierQuery.ToEntityArray(Allocator.Temp);
            foreach (var barrier in barriers)
            {
                var position = SystemAPI.GetComponent<LocalToWorld>(barrier).Position.xz;
                for (var segment = 0; segment < points.Length - 1; segment++)
                {
                    var a = points[segment].xz;
                    var b = points[segment + 1].xz;
                    var ab = b - a;
                    var t = math.saturate(math.dot(position - a, ab) / math.max(math.lengthsq(ab), 0.0001f));
                    if (math.distance(position, a + ab * t) > MaxBarrierDistanceFromTrail) continue;

                    var along = segment + t;
                    if (along <= furthestAlong) continue;
                    furthestAlong = along;
                    lastBarrier = barrier;
                }
            }

            //Found means looked: with no barrier on the trail there is simply no final wave.
            return true;
        }
    }
}
