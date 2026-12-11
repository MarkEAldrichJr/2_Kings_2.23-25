using System.Collections.Generic;
using UnityEngine;

namespace Mono
{
    /// <summary>
    /// Turns a child's avatar into a physics ragdoll. A dead child stays a ragdoll until it is
    /// removed; a knocked down child is a ragdoll until it gets back up (Recover). The ragdoll is
    /// built at runtime from the humanoid rig, so the avatar prefabs need no setup.
    /// </summary>
    public class ChildRagdoll : MonoBehaviour
    {
        private const float Lifetime = 6f;
        private const int MaxRagdolls = 30;
        private const float TotalMass = 30f;
        private const float RandomSpin = 6f;

        private static readonly Queue<ChildRagdoll> DeadRagdolls = new();

        private readonly List<Rigidbody> _bodies = new();
        private readonly List<Joint> _joints = new();
        private readonly List<Collider> _colliders = new();
        private readonly List<LoosePart> _looseParts = new();
        private Transform _hips;

        /// <summary>
        /// Armor plates and spikes are plain objects that don't follow the skeleton. While the
        /// avatar is a ragdoll they ride on the chest; this remembers where to put them back.
        /// </summary>
        private struct LoosePart
        {
            public Transform Part;
            public Transform Parent;
            public Vector3 LocalPosition;
            public Quaternion LocalRotation;
            public Vector3 LocalScale;
        }

        /// <summary>
        /// A child has died: throws the avatar as a ragdoll and removes it after a while, or
        /// destroys it straight away if ragdolls are switched off in the options.
        /// </summary>
        public static void LaunchOrDestroy(GameObject avatar, Vector3 velocity)
        {
            if (!avatar) return;

            if (!TryThrow(avatar, velocity, out var ragdoll))
            {
                Destroy(avatar);
                return;
            }

            Destroy(avatar, Lifetime);
            TrackAndTrim(ragdoll);
        }

        /// <summary>
        /// A child survived a hit: throws the avatar as a ragdoll that Recover later stands back up.
        /// Returns false if ragdolls are switched off, in which case the avatar is left alone.
        /// </summary>
        public static bool Knockdown(GameObject avatar, Vector3 velocity)
        {
            return avatar && TryThrow(avatar, velocity, out _);
        }

        /// <summary>
        /// Removes the ragdoll physics and hands the avatar back to its animator.
        /// </summary>
        public static void Recover(GameObject avatar)
        {
            if (!avatar || !avatar.TryGetComponent<ChildRagdoll>(out var ragdoll)) return;

            ragdoll.RemovePhysics();
            ragdoll.ReturnLooseParts();
            Destroy(ragdoll);

            if (avatar.TryGetComponent<Animator>(out var animator)) animator.enabled = true;
            if (avatar.TryGetComponent<AnimatorAudioController>(out var audioController)) audioController.enabled = true;
        }

        /// <summary>
        /// Where a ragdolled avatar's body currently is.
        /// </summary>
        public static bool TryGetBodyPosition(GameObject avatar, out Vector3 position)
        {
            position = default;
            if (!avatar || !avatar.TryGetComponent<ChildRagdoll>(out var ragdoll) || !ragdoll._hips) return false;

            position = ragdoll._hips.position;
            return true;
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
        /// Makes the avatar a ragdoll if it isn't one already, then throws it.
        /// </summary>
        private static bool TryThrow(GameObject avatar, Vector3 velocity, out ChildRagdoll ragdoll)
        {
            ragdoll = null;
            if (!GameSettings.RagdollsEnabled) return false;
            if (!avatar.TryGetComponent<Animator>(out var animator) || !animator.isHuman) return false;

            if (!avatar.TryGetComponent(out ragdoll))
            {
                StopCharacterBehaviours(avatar);
                ragdoll = avatar.AddComponent<ChildRagdoll>();
                ragdoll.Build(animator);
            }

            ragdoll.Throw(velocity);
            return true;
        }

        /// <summary>
        /// Keeps the number of dead ragdolls bounded by removing the oldest ones.
        /// </summary>
        private static void TrackAndTrim(ChildRagdoll ragdoll)
        {
            DeadRagdolls.Enqueue(ragdoll);

            while (DeadRagdolls.Count > MaxRagdolls)
            {
                var oldest = DeadRagdolls.Dequeue();
                if (oldest) Destroy(oldest.gameObject);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => DeadRagdolls.Clear();

        private void Build(Animator animator)
        {
            _hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (!_hips) return;

            var chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (!chest) chest = animator.GetBoneTransform(HumanBodyBones.Spine);
            var head = animator.GetBoneTransform(HumanBodyBones.Head);

            var hipsBody = AddTorsoPart(_hips, chest ? chest : head, 0.25f);
            var chestBody = chest ? AddTorsoPart(chest, head, 0.25f) : hipsBody;
            if (chest) Connect(chestBody, hipsBody, 25f);

            if (head)
            {
                var headBody = AddBody(head, 0.1f);
                var headRadius = GetLocalLength(head, chest ? chest : _hips) * 0.5f;
                var headCollider = head.gameObject.AddComponent<SphereCollider>();
                headCollider.radius = headRadius;
                headCollider.center = head.InverseTransformDirection(Vector3.up) * headRadius;
                _colliders.Add(headCollider);
                Connect(headBody, chestBody, 35f);
            }

            AddLimb(animator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, chestBody);
            AddLimb(animator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, chestBody);
            AddLimb(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, hipsBody);
            AddLimb(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, hipsBody);

            AttachLooseParts(chest ? chest : _hips);
        }

        private void AttachLooseParts(Transform body)
        {
            foreach (var partRenderer in GetComponentsInChildren<MeshRenderer>())
            {
                var part = partRenderer.transform;
                if (part.IsChildOf(_hips)) continue;

                _looseParts.Add(new LoosePart
                {
                    Part = part,
                    Parent = part.parent,
                    LocalPosition = part.localPosition,
                    LocalRotation = part.localRotation,
                    LocalScale = part.localScale
                });
                part.SetParent(body, true);
            }
        }

        private void ReturnLooseParts()
        {
            foreach (var loose in _looseParts)
            {
                if (!loose.Part) continue;

                loose.Part.SetParent(loose.Parent, false);
                loose.Part.localPosition = loose.LocalPosition;
                loose.Part.localRotation = loose.LocalRotation;
                loose.Part.localScale = loose.LocalScale;
            }
            _looseParts.Clear();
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
        /// Joints go first: a Rigidbody can't be removed while a joint still depends on it.
        /// </summary>
        private void RemovePhysics()
        {
            foreach (var joint in _joints) DestroyImmediate(joint);
            foreach (var bodyCollider in _colliders) DestroyImmediate(bodyCollider);
            foreach (var body in _bodies) DestroyImmediate(body);

            _joints.Clear();
            _colliders.Clear();
            _bodies.Clear();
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
            _colliders.Add(box);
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

        private void AddCapsuleTowards(Transform bone, Transform next)
        {
            var toNext = bone.InverseTransformPoint(next.position);
            var length = toNext.magnitude;
            var capsule = bone.gameObject.AddComponent<CapsuleCollider>();
            capsule.direction = GetLargestAxis(toNext);
            capsule.center = toNext * 0.5f;
            capsule.height = length;
            capsule.radius = length * 0.2f;
            _colliders.Add(capsule);
        }

        private void Connect(Rigidbody body, Rigidbody parent, float swingLimit)
        {
            var joint = body.gameObject.AddComponent<CharacterJoint>();
            joint.connectedBody = parent;
            joint.enableProjection = true;
            joint.lowTwistLimit = new SoftJointLimit { limit = -swingLimit * 0.5f };
            joint.highTwistLimit = new SoftJointLimit { limit = swingLimit * 0.5f };
            joint.swing1Limit = new SoftJointLimit { limit = swingLimit };
            joint.swing2Limit = new SoftJointLimit { limit = swingLimit };
            _joints.Add(joint);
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
