namespace NexusEngine.World
{
    public struct EntityRef<T> where T : Entity
    {
        private readonly long m_InstanceId;
        private T m_Entity;

        private EntityRef(T entity)
        {
            if (entity == null)
            {
                m_InstanceId = 0;
                m_Entity = null;
                return;
            }

            m_InstanceId = entity.InstanceId;
            m_Entity = entity;
        }

        private T Unwrap
        {
            get
            {
                if (m_Entity == null)
                {
                    return null;
                }

                if (m_Entity.InstanceId != m_InstanceId)
                {
                    m_Entity = null;
                }

                return m_Entity;
            }
        }

        public static implicit operator EntityRef<T>(T entity)
        {
            return new EntityRef<T>(entity);
        }

        public static implicit operator T(EntityRef<T> entityRef)
        {
            return entityRef.Unwrap;
        }
    }
}
