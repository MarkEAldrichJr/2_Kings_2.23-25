using Authoring;
using Component;
using Mono;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;

namespace Systems.Animations
{
    [UpdateInGroup(typeof(InitializationSystemGroup))]
    public partial class AnimatorSpawnSystem : SystemBase
    {
        private EntityManager _entityManager;
        private EntityQuery _entityQuery;
        
        protected override void OnCreate()
        {
            _entityManager = World.EntityManager;
            _entityQuery = EntityManager.CreateEntityQuery(
                new EntityQueryBuilder(Allocator.Temp)
                    .WithAll<AnimationGameObjectPrefab, LocalTransform>());
            
            RequireForUpdate(_entityQuery);
        }

        protected override void OnUpdate()
        {
            var entities = _entityQuery.ToEntityArray(Allocator.Temp);
            var prefabs = _entityQuery.ToComponentDataArray<AnimationGameObjectPrefab>(Allocator.Temp);
            var transforms = _entityQuery.ToComponentDataArray<LocalTransform>(Allocator.Temp);

            for (var i = 0; i < entities.Length; i++)
            {
                var newBody = (GameObject)Object.Instantiate(prefabs[i].Prefab,
                    transforms[i].Position, transforms[i].Rotation);
                
                _entityManager.AddComponentData(entities[i], new AnimatorRefComponent
                {
                    AnimatorGo = newBody.GetComponent<AnimatorController>(),
                    TransGo = newBody.transform
                });
                
                _entityManager.AddComponentData(entities[i], new AudioRefComponent
                {
                    AudioControllerGo = newBody.GetComponent<AnimatorAudioController>()
                });

                //The new avatar starts in its default pose. Push the entity's current state to it,
                //in case that state was decided before the avatar existed.
                if (_entityManager.HasComponent<AnimationStateComp>(entities[i]))
                {
                    var animationState = _entityManager.GetComponentData<AnimationStateComp>(entities[i]);
                    animationState.HasChangedThisFrame = true;
                    _entityManager.SetComponentData(entities[i], animationState);
                }
            }
            
            _entityManager.RemoveComponent<AnimationGameObjectPrefab>(_entityQuery);

            entities.Dispose();
            transforms.Dispose();
            prefabs.Dispose();
        }
    }
}