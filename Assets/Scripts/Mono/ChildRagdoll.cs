using System.Collections.Generic;
using UnityEngine;

namespace Mono
{
    /// <summary>
    /// Turns a child's avatar into a physics ragdoll when it dies. The ragdoll is built at runtime
    /// from the humanoid rig, so the avatar prefabs need no setup, and it removes itself after a while.
    /// </summary>
    public class ChildRagdoll : MonoBehaviour
    {
        private const float Lifetime = 6f;
        private const int MaxRagdolls = 30;
        private const float TotalMass = 30f;
        private const float RandomSpin = 6f;

        private static readonly Queue<ChildRagdoll> ActiveRagdolls = new();

        private readonly List<Rigidbody> _bodies = new();

        /// <summary>
        /// Throws the avatar as a ragdoll, or destroys it if ragdolls are switched off in the options.
        /// </summary>
        public static void LaunchOrDestroy(GameObject avatar, Vector3 velocity)
        {
            if (!avatar) return;

            if (!GameSettings.RagdollsEnabled || !avatar.TryGetComponent<Animator>(out var animator) ||
                !animator.isHuman)
            {
                Destroy(avatar);
                return;
            }

            StopCharacterBehaviours(avatar);

            var ragdoll = avatar.AddComponent<ChildRagdoll>();
            ragdoll.Build(animator);
            ragdoll.Throw(velocity);
            Destroy(avatar, Lifetime);

            TrackAndTrim(ragdoll);
        }

        /// <summary>
        /// Stops the animator and the looping character sounds on an avatar that is no longer alive.
        /// </summary>
        public static void StopCharacterBehaviours(GameObject avatar)
        {
            if (avatar.TryGetComponent<Animator>(out var animator)) animator.enabled = false;
            if (avatar.TryGetComponent<AnimatorAudioController>(out var audioController)) audioController.enabled = false;
            if (avatar.TryGetComponent<AudioSource>(out var audioSource)) audioSource.Stop();
        }

        /// <summary>
        /// Hides or shows an avatar without deactivating it, so its OnEnable scripts don't run again.
        /// </summary>
        public static void SetVisible(GameObject avatar, bool isVisible)
        {
            foreach (var avatarRenderer in avatar.GetComponentsInChildren<Renderer>())
                avatarRenderer.enabled = isVisible;
        }

        /// <summary>
        /// Keeps the number of live ragdolls bounded by removing the oldest ones.
        /// </summary>
        private static void TrackAndTrim(ChildRagdoll ragdoll)
        {
            ActiveRagdolls.Enqueue(ragdoll);

            while (ActiveRagdolls.Count > MaxRagdolls)
            {
                var oldest = ActiveRagdolls.Dequeue();
                if (oldest) Destroy(oldest.gameObject);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ActiveRagdolls.Clear();

        private void Build(Animator animator)
        {
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (!hips) return;

            var chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (!chest) chest = animator.GetBoneTransform(HumanBodyBones.Spine);
            var head = animator.GetBoneTransform(HumanBodyBones.Head);

            var hipsBody = AddTorsoPart(hips, chest ? chest : head, 0.25f);
            var chestBody = chest ? AddTorsoPart(chest, head, 0.25f) : hipsBody;
            if (chest) Connect(chestBody, hipsBody, 25f);

            if (head)
            {
                var headBody = AddBody(head, 0.1f);
                var headRadius = GetLocalLength(head, chest ? chest : hips) * 0.5f;
                var headCollider = head.gameObject.AddComponent<SphereCollider>();
                headCollider.radius = headRadius;
                headCollider.center = head.InverseTransformDirection(Vector3.up) * headRadius;
                Connect(headBody, chestBody, 35f);
            }

            AddLimb(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, chestBody);
            AddLimb(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, chestBody);
            AddLimb(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, hipsBody);
            AddLimb(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, hipsBody);
        }

        private void Throw(Vector3 velocity)
        {
            foreach (var body in _bodies)
            {
                body.linearVelocity = velocity;
                body.angularVelocity = Random.insideUnitSphere * RandomSpin;
            }
        }

        /// <summary>
        /// Upper and lower segment of an arm or leg, each a capsule running to the next joint.
        /// </summary>
        private void AddLimb(Animator animator, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end,
            Rigidbody attachedTo)
        {
            var upperBone = animator.GetBoneTransform(upper);
            var lowerBone = animator.GetBoneTransform(lower);
            var endBone = animator.GetBoneTransform(end);
            if (!upperBone || !lowerBone) return;

            var upperBody = AddBody(upperBone, 0.06f);
            AddCapsuleTowards(upperBone, lowerBone);
            Connect(upperBody, attachedTo, 60f);

            if (!endBone) return;

            var lowerBody = AddBody(lowerBone, 0.04f);
            AddCapsuleTowards(lowerBone, endBone);
            Connect(lowerBody, upperBody, 50f);
        }

        private Rigidbody AddTorsoPart(Transform bone, Transform next, float massFraction)
        {
            var body = AddBody(bone, massFraction);
            var box = bone.gameObject.AddComponent<BoxCollider>();
            var length = next ? GetLocalLength(bone, next) : 0.2f;

            //A cube as tall as the distance to the next bone.
            var toNext = next ? bone.InverseTransformPoint(next.position) : Vector3.up * length;
            box.center = toNext * 0.5f;
            box.size = Vector3.one * length;
            return body;
        }

        private Rigidbody AddBody(Transform bone, float massFraction)
        {
            var body = bone.gameObject.AddComponent<Rigidbody>();
            body.mass = TotalMass * massFraction;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            _bodies.Add(body);
            return body;
        }

        private static void AddCapsuleTowards(Transform bone, Transform next)
        {
            var toNext = bone.InverseTransformPoint(next.position);
            var length = toNext.magnitude;
            var capsule = bone.gameObject.AddComponent<CapsuleCollider>();
            capsule.direction = GetLargestAxis(toNext);
            capsule.center = toNext * 0.5f;
            capsule.height = length;
            capsule.radius = length * 0.2f;
        }

        private static void Connect(Rigidbody body, Rigidbody parent, float swingLimit)
        {
            var joint = body.gameObject.AddComponent<CharacterJoint>();
            joint.connectedBody = parent;
            joint.enableProjection = true;
            joint.lowTwistLimit = new SoftJointLimit { limit = -swingLimit * 0.5f };
            joint.highTwistLimit = new SoftJointLimit { limit = swingLimit * 0.5f };
            joint.swing1Limit = new SoftJointLimit { limit = swingLimit };
            joint.swing2Limit = new SoftJointLimit { limit = swingLimit };
        }

        private static float GetLocalLength(Transform bone, Transform other)
        {
            return bone.InverseTransformPoint(other.position).magnitude;
        }

        private static int GetLargestAxis(Vector3 vector)
        {
            var x = Mathf.Abs(vector.x);
            var y = Mathf.Abs(vector.y);
            var z = Mathf.Abs(vector.z);
            if (x >= y && x >= z) return 0;
            return y >= z ? 1 : 2;
        }
    }
}
