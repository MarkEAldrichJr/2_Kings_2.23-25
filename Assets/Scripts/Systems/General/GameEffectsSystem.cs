using Mono;
using Unity.Entities;
using Unity.Mathematics;

namespace Systems.General
{
    public enum GameEffectType : byte
    {
        WoodHit, WoodBreak,
        CobblestoneHit, CobblestoneBreak,
        StoneHit, StoneBreak,
        SlamImpact,
        Devour, Swallow, Spit, ProjectileImpact,
        GateAppear
    }

    /// <summary>
    /// A sound and particle effect to play this frame. Gameplay systems add these to the
    /// singleton buffer; GameEffectsSystem hands them to the GameEffects MonoBehaviour.
    /// </summary>
    [InternalBufferCapacity(0)]
    public struct GameEffectEvent : IBufferElementData
    {
        public GameEffectType Type;
        public float3 Position;
    }

    [UpdateInGroup(typeof(PresentationSystemGroup))]
    public partial class GameEffectsSystem : SystemBase
    {
        protected override void OnCreate()
        {
            var entity = EntityManager.CreateEntity();
            EntityManager.SetName(entity, "Game Effect Events");
            EntityManager.AddBuffer<GameEffectEvent>(entity);
        }

        protected override void OnUpdate()
        {
            var events = SystemAPI.GetSingletonBuffer<GameEffectEvent>();
            if (events.IsEmpty) return;

            var effects = GameEffects.Instance;
            if (effects)
            {
                for (var i = 0; i < events.Length; i++)
                    effects.Play(events[i].Type, events[i].Position);
            }

            events.Clear();
        }
    }
}
