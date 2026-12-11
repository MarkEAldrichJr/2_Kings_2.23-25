using System;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Authoring
{
    public class DifficultyAuthoring : MonoBehaviour
    {
        [SerializeField] private float initialSpawnTime;
        [Tooltip("The time between spawns is multiplied by this after every spawn. Closer to 1 = slower ramp.")]
        [SerializeField] private float spawnTimeDropPerSpawn = 0.99f;
        [Tooltip("The time between spawns never drops below this many seconds.")]
        [SerializeField] private float minSpawnTime = 1f;
        [SerializeField] private float minSpawnDistance;
        [SerializeField] private float maxSpawnDistance;
        
        [Header("Enemy Spawn Chance")]
        [Range(0f, 1f)]
        [SerializeField] private float spawnBaseChance = 0.55f;
        [Range(0f, 1f)]
        [SerializeField] private float spawnFastChance = 0.75f;
        [Range(0f, 1f)]
        [SerializeField] private float spawnTankyChance = 0.95f;

        [Header("More players")]
        [Tooltip("Normal spawns and milestone waves are multiplied by this once for every player after the first.")]
        [SerializeField] private float perPlayerSpawnMultiplier = 1.3f;
        [Tooltip("However many players join, spawns are never multiplied by more than this.")]
        [SerializeField] private float maxPlayerSpawnMultiplier = 3f;

        [Header("Milestone waves")]
        [Tooltip("From the halfway point on, children spawn this many times as often.")]
        [SerializeField] private float halfwaySpawnRateMultiplier = 1.1f;
        [Tooltip("Wave children appear this far ahead of Elisha along the trail, in meters.")]
        [SerializeField] private Vector2 waveDistanceAhead = new(20f, 50f);
        [Tooltip("Sent when Elisha reaches the halfway point.")]
        [SerializeField] private ChildWave halfwayWave = new() { Base = 20 };
        [Tooltip("Sent when Elisha reaches three quarters of the way.")]
        [SerializeField] private ChildWave threeQuarterWave = new() { Fast = 5, Tanky = 10 };
        [Tooltip("Sent when the last barrier before the gate is destroyed. These come out of the city, from behind the gate.")]
        [SerializeField] private ChildWave finalWave = new() { Base = 50, Fast = 20, Tanky = 10, Large = 20 };
        
        public class DifficultyBaker : Baker<DifficultyAuthoring>
        {
            public override void Bake(DifficultyAuthoring authoring)
            {
                var entity = GetEntity(authoring, TransformUsageFlags.None);
                
                AddComponent(entity, new DifficultySettings
                {
                    SpawnTimerRateChange = authoring.spawnTimeDropPerSpawn,
                    MinSpawnTime = authoring.minSpawnTime,
                    MinMaxSpawnDistance = new float2(authoring.minSpawnDistance, authoring.maxSpawnDistance),
                    SpawnBaseChance = authoring.spawnBaseChance,
                    SpawnFastChance = authoring.spawnFastChance,
                    SpawnTankyChance = authoring.spawnTankyChance,
                    PerPlayerSpawnMultiplier = math.max(authoring.perPlayerSpawnMultiplier, 0.01f),
                    MaxPlayerSpawnMultiplier = math.max(authoring.maxPlayerSpawnMultiplier, 0.01f),
                    HalfwaySpawnRateMultiplier = math.max(authoring.halfwaySpawnRateMultiplier, 0.01f),
                    WaveDistanceAhead = authoring.waveDistanceAhead,
                    HalfwayWave = authoring.halfwayWave,
                    ThreeQuarterWave = authoring.threeQuarterWave,
                    FinalWave = authoring.finalWave
                });
                
                AddComponent(entity, new DifficultyCurrent
                {
                    SpawnFrame = authoring.initialSpawnTime,
                    TimeToSpawnNext = authoring.initialSpawnTime,
                    SpawnRateMultiplier = 1f
                });

                AddComponent<ChildWaveState>(entity);
            }
        }
    }

    public struct DifficultySettings : IComponentData
    {
        public float SpawnTimerRateChange;
        public float MinSpawnTime;
        public float2 MinMaxSpawnDistance;
        public float SpawnBaseChance;
        public float SpawnFastChance;
        public float SpawnTankyChance;
        public float PerPlayerSpawnMultiplier;
        public float MaxPlayerSpawnMultiplier;
        public float HalfwaySpawnRateMultiplier;
        public float2 WaveDistanceAhead;
        public ChildWave HalfwayWave;
        public ChildWave ThreeQuarterWave;
        public ChildWave FinalWave;

        /// <summary>
        /// How much more spawning there is for this many players: one player is 1, and every
        /// player after that multiplies it by PerPlayerSpawnMultiplier, up to the maximum.
        /// </summary>
        public float GetPlayerSpawnMultiplier(int playerCount)
        {
            var extraPlayers = math.max(playerCount - 1, 0);
            return math.min(math.pow(PerPlayerSpawnMultiplier, extraPlayers), MaxPlayerSpawnMultiplier);
        }
    }

    /// <summary>
    /// How many of each child a milestone wave sends.
    /// </summary>
    [Serializable]
    public struct ChildWave
    {
        [Tooltip("Regular children.")]
        public int Base;
        [Tooltip("Speed children.")]
        public int Fast;
        [Tooltip("Armored children (metal plates).")]
        public int Tanky;
        [Tooltip("Spiky children (large, with spikes).")]
        public int Large;

        public int Total => Base + Fast + Tanky + Large;

        /// <summary>Every count multiplied and rounded to the nearest child.</summary>
        public ChildWave Scaled(float multiplier) => new()
        {
            Base = (int)math.round(Base * multiplier),
            Fast = (int)math.round(Fast * multiplier),
            Tanky = (int)math.round(Tanky * multiplier),
            Large = (int)math.round(Large * multiplier)
        };

        public static ChildWave operator +(ChildWave a, ChildWave b) => new()
        {
            Base = a.Base + b.Base, Fast = a.Fast + b.Fast, Tanky = a.Tanky + b.Tanky, Large = a.Large + b.Large
        };
    }

    /// <summary>
    /// Milestone waves still to spawn, and the barrier whose destruction sends the final wave.
    /// Lives on the difficulty entity, so a new run starts it fresh.
    /// </summary>
    public struct ChildWaveState : IComponentData
    {
        /// <summary>Spawn ahead of Elisha along the trail.</summary>
        public ChildWave Pending;
        /// <summary>Spawn behind the city gate, so they come out of the city.</summary>
        public ChildWave PendingFromGate;
        public Entity LastBarrier;
        public bool HasFoundLastBarrier;
        public bool HasSentFinalWave;
    }

    public struct DifficultyCurrent : IComponentData
    {
        public double SpawnFrame;
        public double TimeToSpawnNext;
        /// <summary>Divides the time between spawns. Raised at the halfway point.</summary>
        public float SpawnRateMultiplier;
    }
}
