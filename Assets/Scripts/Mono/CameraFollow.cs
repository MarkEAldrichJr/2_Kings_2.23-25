using Unity.Entities;
using Unity.Transforms;
using UnityEngine;

namespace Mono
{
    public class CameraFollow : MonoBehaviour
    {
        private PlayerReferenceStorage _playerRef;
        private EntityManager _entityMgr;
        
        private void Awake()
        {
            _playerRef = GetComponent<PlayerReferenceStorage>();
            _entityMgr = World.DefaultGameObjectInjectionWorld.EntityManager;
        }

        private void LateUpdate()
        {
            //The camera entity doesn't exist until the player has spawned, or after a game over.
            if (!_entityMgr.Exists(_playerRef.OrbitCamera)) return;
            
            var targetTrans = _entityMgr.GetComponentData<LocalTransform>(_playerRef.OrbitCamera);

            _playerRef.GetPlayerCamera.transform.position = targetTrans.Position;
            _playerRef.GetPlayerCamera.transform.rotation = targetTrans.Rotation;
        }
    }
}