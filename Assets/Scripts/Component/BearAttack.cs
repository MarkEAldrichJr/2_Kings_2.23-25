using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Component
{
    /// <summary>
    /// The swipe: one hit in a sphere in front of the bear, a short wind-up after the button press.
    /// </summary>
    public struct BearAttack : IComponentData
    {
        public double AnimationDelay; //start damaging AFTER windup
        public double FrameToHit;

        public double CooldownTime;
        public double FrameCooldownFinishes;

        public bool HasHit;

        public float DistanceForward;
        public float Radius;
    }

    /// <summary>
    /// The slam: attacking in the air plunges the bear down and hits everything around the landing spot.
    /// </summary>
    public struct BearSlam : IComponentData
    {
        public float Radius;
        public float PlungeSpeed;
        public float PushSpeed;
        public float JumpLockTime;     //seconds after a slam lands before the bear can jump again

        public bool IsSlamming;
        public double JumpLockedUntil;
    }

    /// <summary>
    /// Devour: eat the child in front of the bear, then fire it as a projectile before HoldTime runs out.
    /// </summary>
    public struct BearDevour : IComponentData
    {
        public float Range;
        public float MinFacingDot;     //how directly in front the child has to be
        public float HoldTime;         //seconds before a held child is swallowed for good
        public float BiteCooldown;
        public float SpitSpeed;
        public float SpitAngle;        //degrees above the bear's forward

        public bool HasChild;
        public double ExpireTime;
        public double CanSpitTime;
        public double CooldownFinishes;
        public UnityObjectRef<GameObject> HeldAvatar;
    }

    /// <summary>
    /// A devoured child in flight. Kills the children it passes through and damages the barrier it hits.
    /// </summary>
    public struct ChildProjectile : IComponentData
    {
        public float3 Velocity;
        public float Gravity;
        public float Radius;
        public int KillsLeft;
        public double ExpireTime;
        public Entity Owner;
        public UnityObjectRef<GameObject> Avatar;
    }

    /// <summary>
    /// One-shot animation asked for by an attack system, picked up by AnimationStateDiscoverySystem.
    /// </summary>
    public struct BearAnimationRequest : IComponentData
    {
        public AnimationStateEnum Value;
        public bool Pending;

        public void Set(AnimationStateEnum state)
        {
            Value = state;
            Pending = true;
        }
    }

    public struct ChildTag: IComponentData { }
}
