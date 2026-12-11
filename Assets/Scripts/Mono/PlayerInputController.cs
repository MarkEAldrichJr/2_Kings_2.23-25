using Imported.Samples.Character_Controller._1._3._12.Standard_Characters.Common.Scripts;
using Imported.Samples.Character_Controller._1._3._12.Standard_Characters.ThirdPerson.Scripts;
using Mono.UI;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Mono
{
    [RequireComponent(typeof(PlayerInput))]
    public class PlayerInputController : MonoBehaviour
    {
        //Ignore button presses right after joining, so the join button doesn't also attack or jump.
        private const float ButtonInputDelay = 0.1f;

        private PlayerReferenceStorage _playerRef;
        private EntityManager _entityManager;
        private EntityQuery _fixedTickQuery;

        private float _timeSinceSpawn;

        //Input messages can arrive before Start, so everything they touch is set up here.
        private void Awake()
        {
            _playerRef = GetComponent<PlayerReferenceStorage>();
            _entityManager = World.DefaultGameObjectInjectionWorld.EntityManager;
            _fixedTickQuery = _entityManager.CreateEntityQuery(
                            new EntityQueryBuilder(Allocator.Temp)
                                .WithAll<FixedTickSystem.FixedTickSingleton>());
        }

        private void Update()
        {
            if (_timeSinceSpawn > 1f) return;
            _timeSinceSpawn += Time.deltaTime;
        }

        public void OnMove(InputValue value)
        {
            if (!TryGetInputs(out var inputs)) return;

            inputs.MoveInput = value.Get<Vector2>();
            _entityManager.SetComponentData(_playerRef.Player, inputs);
        }

        public void OnLook(InputValue value)
        {
            if (!TryGetInputs(out var inputs)) return;

            var look = value.Get<Vector2>() * GameSettings.LookSensitivity;
            if (GameSettings.InvertLookY) look.y = -look.y;
            inputs.CameraLookInput = look;
            _entityManager.SetComponentData(_playerRef.Player, inputs);
        }

        public void OnAttack(InputValue value)
        {
            if (_timeSinceSpawn < ButtonInputDelay || PauseMenu.BlocksGameplayInput) return;
            if (!TryGetInputs(out var inputs) || !TryGetFixedTick(out var tick)) return;

            inputs.AttackPressed.Set(tick);
            _entityManager.SetComponentData(_playerRef.Player, inputs);
        }

        public void OnDevour(InputValue value)
        {
            if (_timeSinceSpawn < ButtonInputDelay || PauseMenu.BlocksGameplayInput) return;
            if (!TryGetInputs(out var inputs) || !TryGetFixedTick(out var tick)) return;
            
            inputs.DevourPressed.Set(tick);
            _entityManager.SetComponentData(_playerRef.Player, inputs);
        }
        
        public void OnJump(InputValue value)
        {
            if (_timeSinceSpawn < ButtonInputDelay || PauseMenu.BlocksGameplayInput) return;
            if (!TryGetInputs(out var inputs) || !TryGetFixedTick(out var tick)) return;

            inputs.JumpPressed.Set(tick);
            _entityManager.SetComponentData(_playerRef.Player, inputs);
        }

        /// <summary>
        /// The player entity is missing before the character has spawned and after a game over.
        /// </summary>
        private bool TryGetInputs(out ThirdPersonPlayerInputs inputs)
        {
            if (!_entityManager.Exists(_playerRef.Player))
            {
                inputs = default;
                return false;
            }

            inputs = _entityManager.GetComponentData<ThirdPersonPlayerInputs>(_playerRef.Player);
            return true;
        }

        private bool TryGetFixedTick(out uint tick)
        {
            var hasTick = _fixedTickQuery.TryGetSingleton<FixedTickSystem.FixedTickSingleton>(out var singleton);
            tick = singleton.Tick;
            return hasTick;
        }
    }
}
