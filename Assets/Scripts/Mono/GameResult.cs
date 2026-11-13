using System.Collections.Generic;
using Component;
using Unity.Collections;
using Unity.Entities;

namespace Mono
{
    /// <summary>
    /// The outcome of the last run. Captured when the game ends, before the bears are destroyed,
    /// and read by the end screens.
    /// </summary>
    public static class GameResult
    {
        public struct PlayerResult
        {
            public int PlayerIndex;
            public int Score;
            public int Kills;
            public int BarriersBroken;
        }

        public static bool HasResult { get; private set; }
        public static bool Won { get; private set; }
        public static IReadOnlyList<PlayerResult> Players => PlayerResults;

        private static readonly List<PlayerResult> PlayerResults = new();

        public static void Capture(EntityManager entityManager, bool won)
        {
            var query = entityManager.CreateEntityQuery(typeof(PlayerScore));
            var scores = query.ToComponentDataArray<PlayerScore>(Allocator.Temp);
            query.Dispose();

            PlayerResults.Clear();
            foreach (var score in scores)
            {
                PlayerResults.Add(new PlayerResult
                {
                    PlayerIndex = score.PlayerIndex,
                    Score = score.Score,
                    Kills = score.Kills,
                    BarriersBroken = score.BarriersBroken
                });
            }
            PlayerResults.Sort((a, b) => a.PlayerIndex.CompareTo(b.PlayerIndex));

            Won = won;
            HasResult = true;
        }
    }
}
