using Unity.Entities;
using UnityEngine;

namespace ProjectDawn.Navigation.Hybrid
{
    public class EntityBehaviour : MonoBehaviour
    {
        protected Entity m_Entity;

        public bool IsEntityCreated => m_Entity != Entity.Null;

        public Entity GetOrCreateEntity()
        {
            if (m_Entity != Entity.Null)
                return m_Entity;

            var world = World.DefaultGameObjectInjectionWorld;
            var manager = world.EntityManager;

            m_Entity = manager.CreateEntity();
#if UNITY_6000_6_OR_NEWER
#elif UNITY_6000_5_OR_NEWER
            manager.AddComponentData(m_Entity, new EntityGuid(gameObject.GetEntityId(), EntityId.None, 0, 0));
#else
            manager.AddComponentData(m_Entity, new EntityGuid(gameObject.GetInstanceID(), 0, 0, 0));
#endif
            manager.SetName(m_Entity, name);

            return m_Entity;
        }

        void OnDestroy()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null)
                return;

            var manager = world.EntityManager;
            manager.DestroyEntity(m_Entity);

            m_Entity = Entity.Null;
        }

        void OnEnable()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null)
                return;

            var manager = world.EntityManager;
            manager.SetEnabled(m_Entity, true);
        }

        void OnDisable()
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null || m_Entity == Entity.Null)
                return;

            var manager = world.EntityManager;
            manager.SetEnabled(m_Entity, false);
        }
    }
}
