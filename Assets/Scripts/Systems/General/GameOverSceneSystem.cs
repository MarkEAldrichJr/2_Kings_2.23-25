using Mono;
using Systems.Elisha;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using UnityEngine.SceneManagement;

namespace Systems.General
{
    /// <summary>
    /// Ends the run: records every player's score, then loads the victory or game over scene.
    /// Runs before the bears are destroyed at the end of the frame, so their scores are still there.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(GameOverKillEveryoneSystem))]
    public partial struct GameOverSceneSystem : ISystem
    {
        private const string VictorySceneName = "VictoryScene";
        private const string GameOverSceneName = "GameOverScene";

        private EntityQuery _gameOverQuery;
        private EntityQuery _gameWonQuery;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _gameOverQuery = state.GetEntityQuery(
                new EntityQueryBuilder(Allocator.Temp).WithAll<GameOverTag>());
            _gameWonQuery = state.GetEntityQuery(
                new EntityQueryBuilder(Allocator.Temp).WithAll<GameWonTag>());

            state.RequireForUpdate(_gameOverQuery);
        }

        public void OnUpdate(ref SystemState state)
        {
            var won = !_gameWonQuery.IsEmpty;

            GameResult.Capture(state.EntityManager, won);
            SceneManager.LoadScene(won ? VictorySceneName : GameOverSceneName);
            state.EntityManager.DestroyEntity(_gameOverQuery);
        }
    }
}
