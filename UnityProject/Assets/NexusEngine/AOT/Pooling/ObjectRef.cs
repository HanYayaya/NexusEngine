namespace NexusEngine.Pooling
{
    public readonly struct ObjectRef<T> where T : PoolObject
    {
        private readonly long m_InstanceId;
        private readonly T m_Value;

        public ObjectRef(T value)
        {
            m_Value = value;
            m_InstanceId = value?.InstanceId ?? 0;
        }

        public T Value => m_InstanceId != 0 && m_Value.InstanceId == m_InstanceId ? m_Value : null;

        public static implicit operator ObjectRef<T>(T value) => new(value);
        public static implicit operator T(ObjectRef<T> reference) => reference.Value;
    }
}
