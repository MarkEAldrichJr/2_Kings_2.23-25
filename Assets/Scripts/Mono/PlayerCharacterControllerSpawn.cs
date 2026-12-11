using Component;
using Imported.Samples.Character_Controller._1._3._12.Standard_Characters.ThirdPerson.Scripts;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mono
{
    [RequireComponent(typeof(PlayerReferenceStorage))]
    public class PlayerCharacterControllerSpawn : MonoBehaviour
    {
        [SerializeField] private float idleWalkThreshold = 0.5f;
        [SerializeField] private float walkRunThreshold = 1.5f;
        
        private PlayerReferenceStorage _refStorage;
        private EntityManager _entityManager;
        private EntityQuery _prefabQuery;

        private void Awake() => _refStorage = GetComponent<PlayerReferenceStorage>();

        private void Start()
        {
            _entityManager = World.DefaultGameObjectInjectionWorld.EntityManager;
            _prefabQuery = _entityManager.CreateEntityQuery(
                new EntityQueryBuilder(Allocator.Temp)
                .WithAll<EntityPrefabComponent>());
        }

        /// <summary>
        /// Spawn in the three major Character Controller entities, and populate the relevant
        /// references. A player who joins while the entities subscene is still loading waits
        /// here for it, instead of being left without a bear.
        /// </summary>
        private void Update()
        {
            if (!_prefabQuery.TryGetSingleton<EntityPrefabComponent>(out var prefabs)) return;

            SpawnCharacterControllerEntities(prefabs);
            MatchCharacterToAnimatorSpawn();
            _prefabQuery.Dispose();
            enabled = false;
        }

        private void SpawnCharacterControllerEntities(EntityPrefabComponent prefabs)
        {
            _refStorage.Character = _entityManager.Instantiate(prefabs.ThirdPersonCharacter);
            _refStorage.OrbitCamera = _entityManager.Instantiate(prefabs.OrbitCamera);
            _refStorage.Player = _entityManager.Instantiate(prefabs.ThirdPersonPlayer);
                
            _entityManager.SetComponentData(_refStorage.Player, new ThirdPersonPlayer
            {
                ControlledCharacter = _refStorage.Character,
                ControlledCamera = _refStorage.OrbitCamera
            });

            _entityManager.AddComponentData(_refStorage.Character, new PlayerScore
            {
                PlayerIndex = TryGetComponent<PlayerInput>(out var playerInput) ? playerInput.playerIndex : 0
            });

            //Adding animState to Character over Player.  Character has direct reference to Ground state
            _entityManager.AddComponentData(_refStorage.Character, new AnimationStateComp{
                IdleWalkThreshold = idleWalkThreshold,
                WalkRunThreshold = walkRunThreshold
            });
        }

        private void MatchCharacterToAnimatorSpawn()
        {
            var spawnEntities = GetPlayerSpawnEntities(_entityManager);
            if (spawnEntities.Length == 0)
            {
                Debug.LogWarning("No PlayerSpawnAuthoring found in the scene. Spawning the player at the prefab's position.");
                return;
            }
            
            var spawnEntity = spawnEntities[Random.Range(0, spawnEntities.Length)];
            var spawnTransform = _entityManager.GetComponentData<LocalToWorld>(spawnEntity);
            
            _entityManager.SetComponentData(_refStorage.Character, new LocalTransform
            {
                Scale = 1f,
                Position = spawnTransform.Position,
                Rotation = spawnTransform.Rotation
            });
        }
        
        private static NativeArray<Entity> GetPlayerSpawnEntities(EntityManager entityManager)
        {
            using var query = entityManager.CreateEntityQuery(new EntityQueryBuilder(Allocator.Temp)
                            .WithAll<PlayerSpawnTag>());

            return query.ToEntityArray(Allocator.Temp);
        }
    }
}