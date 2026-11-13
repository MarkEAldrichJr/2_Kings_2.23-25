using Unity.Entities;

namespace Component.NPCs
{
    public struct MoveToTargetFlag : IComponentData, IEnableableComponent {}

    public struct AttackFlag : IComponentData, IEnableableComponent
    {
        public float TimeSinceLastAttack;
        public float AttackDamage;
        public float TimeBetweenAttacks;
    }
    public struct FleeFlag : IComponentData, IEnableableComponent {}
    public struct StartFleeFlag : IComponentData, IEnableableComponent {}
    public struct SneakFlag : IComponentData, IEnableableComponent {}
    /// <summary>
    /// A child that survived a hit: thrown as a ragdoll, then gets back up. While enabled the
    /// child has no other state and its entity follows the ragdoll.
    /// </summary>
    public struct KnockedDown : IComponentData, IEnableableComponent
    {
        public Unity.Mathematics.float3 ThrowVelocity;
        public double RecoverTime;

        /// <summary>False until ChildKnockdownSystem has started the throw. Reset by every new hit.</summary>
        public bool HasBeenThrown;
    }

    public struct Detection : IComponentData
    {
        public float DetectionRadius;
        public float AttackRadius;
    }
}