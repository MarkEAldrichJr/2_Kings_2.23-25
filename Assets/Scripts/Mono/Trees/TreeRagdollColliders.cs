using Component;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using UnityEngine;
using CapsuleCollider = UnityEngine.CapsuleCollider;

namespace Mono.Trees
{
    /// <summary>
    /// The trees live in the entities subscene, so their colliders are Unity Physics shapes that the
    /// GameObject ragdolls (PhysX) cannot see. Once the subscene has loaded, this gives every tree a
    /// static PhysX capsule of the same size, so thrown children bounce off trunks instead of
    /// passing through them.
    /// </summary>
    public class TreeRagdollColliders : MonoBehaviour
    {
        [Tooltip("Layer of the PhysX tree capsules. It must collide with the ragdoll bones' layer.")]
        [SerializeField] private int colliderLayer;

        private EntityQuery _treeQuery;
        private bool _isBuilt;

        private void Start()
        {
            var entityManager = World.DefaultGameObjectInjectionWorld.EntityManager;
            _treeQuery = entityManager.CreateEntityQuery(new EntityQueryBuilder(Allocator.Temp)
                .WithAll<TreeTag, PhysicsCollider, LocalToWorld>());
        }

        //The subscene streams in after the scene starts, so wait for the trees to exist.
        private void Update()
        {
            if (_isBuilt || _treeQuery.IsEmpty) return;

            var colliders = _treeQuery.ToComponentDataArray<PhysicsCollider>(Allocator.Temp);
            var transforms = _treeQuery.ToComponentDataArray<LocalToWorld>(Allocator.Temp);

            for (var i = 0; i < colliders.Length; i++)
            {
                if (!colliders[i].IsValid) continue;
                var localToWorld = transforms[i];
                var uniformScale = math.length(localToWorld.Value.c0.xyz);
                var bounds = colliders[i].Value.Value.CalculateAabb(
                    new RigidTransform(localToWorld.Rotation, localToWorld.Position), uniformScale);
                AddCapsule(i, bounds.Center, bounds.Extents);
            }

            _isBuilt = true;
            enabled = false;
        }

        //The trees stand upright, so the world-space bounds give the trunk's radius and height.
        private void AddCapsule(int index, Vector3 center, Vector3 size)
        {
            var tree = new GameObject($"Tree Collider {index}") { layer = colliderLayer };
            tree.transform.SetParent(transform, false);
            tree.transform.position = center;

            var capsule = tree.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.radius = Mathf.Min(size.x, size.z) * 0.5f;
            capsule.height = size.y;
        }
    }
}
