using Component;
using Unity.Entities;

namespace Systems.Animations
{
    /// <summary>
    /// Pushes animation state changes to the GameObject animators, then clears the changed flag.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(AnimationStateDiscoverySystem))]
    public partial class AnimationSystem : SystemBase
    {
        protected override void OnUpdate()
        {
            foreach (var (animationState, animRef) in SystemAPI
                         .Query<RefRW<AnimationStateComp>, RefRO<AnimatorRefComponent>>())
            { 
                if (!animationState.ValueRO.HasChangedThisFrame) continue;

                var animator = animRef.ValueRO.AnimatorGo.Value;
                animator.ChangeAnimation(animationState.ValueRO.Value);

                animationState.ValueRW.HasChangedThisFrame = false;
            }
        }
    }
}