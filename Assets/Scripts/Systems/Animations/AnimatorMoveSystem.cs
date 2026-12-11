using Component;
using Component.NPCs;
using Unity.Entities;
using Unity.Transforms;

namespace Systems.Animations
{
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    public partial class AnimatorMoveSystem : SystemBase
    {
        protected override void OnCreate()
        {
            RequireForUpdate<AnimatorRefComponent>();
        }

        protected override void OnUpdate()
        {
            //A knocked down child's avatar is a ragdoll, and its entity follows the avatar instead.
            foreach (var (trans, animator) in SystemAPI
                         .Query<RefRO<LocalTransform>, RefRO<AnimatorRefComponent>>()
                         .WithNone<KnockedDown>())
            {
                var goTransform = animator.ValueRO.TransGo;
                //The avatar can be destroyed before its entity, for example when its scene unloads.
                if (!goTransform.Value) continue;

                goTransform.Value.position = trans.ValueRO.Position;
                goTransform.Value.rotation = trans.ValueRO.Rotation;
            }
        }
    }
}