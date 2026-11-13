using Component;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Authoring
{
    public class BearAttackAuthoring : MonoBehaviour
    {
        [Header("Swipe - Timers")]
        [SerializeField] private double startTime = 0.5d;
        [SerializeField] private double attackCooldownTime = 2d;

        [Header("Swipe - Dimensions")]
        [SerializeField] private float distanceForward = 2f;
        [SerializeField] private float radius = 2f;

        [Header("Slam (attack while in the air)")]
        [SerializeField] private float slamRadius = 4.5f;
        [SerializeField] private float slamPlungeSpeed = 22f;
        [Tooltip("How hard children are thrown away from the landing spot.")]
        [SerializeField] private float slamPushSpeed = 9f;
        [Tooltip("Seconds after a slam lands before the bear can jump again, so slams cannot be spammed.")]
        [SerializeField] private float slamJumpDelay = 2f;

        [Header("Devour")]
        [SerializeField] private float devourRange = 3.25f;
        [Tooltip("Half-width of the cone in front of the bear, in degrees.")]
        [Range(5f, 90f)]
        [SerializeField] private float devourHalfAngle = 45f;
        [Tooltip("Seconds the bear can hold a child before it is swallowed.")]
        [SerializeField] private float devourHoldTime = 5f;
        [SerializeField] private float devourBiteCooldown = 0.8f;
        [SerializeField] private float spitSpeed = 26f;
        [SerializeField] private float spitAngle = 6f;

        private class BearAttackAuthoringBaker : Baker<BearAttackAuthoring>
        {
            public override void Bake(BearAttackAuthoring authoring)
            {
                var e = GetEntity(authoring, TransformUsageFlags.Dynamic);
                AddComponent(e, new BearAttack
                {
                    AnimationDelay = authoring.startTime,
                    DistanceForward = authoring.distanceForward,
                    CooldownTime = authoring.attackCooldownTime,
                    Radius = authoring.radius,
                    FrameCooldownFinishes = 0d,
                    //No attack is pending at spawn. Without this the bear lands a phantom hit on its first frame.
                    HasHit = true
                });

                AddComponent(e, new BearSlam
                {
                    Radius = authoring.slamRadius,
                    PlungeSpeed = authoring.slamPlungeSpeed,
                    PushSpeed = authoring.slamPushSpeed,
                    JumpLockTime = authoring.slamJumpDelay
                });

                AddComponent(e, new BearDevour
                {
                    Range = authoring.devourRange,
                    MinFacingDot = math.cos(math.radians(authoring.devourHalfAngle)),
                    HoldTime = authoring.devourHoldTime,
                    BiteCooldown = authoring.devourBiteCooldown,
                    SpitSpeed = authoring.spitSpeed,
                    SpitAngle = authoring.spitAngle
                });

                AddComponent<BearAnimationRequest>(e);
            }
        }
    }
}
