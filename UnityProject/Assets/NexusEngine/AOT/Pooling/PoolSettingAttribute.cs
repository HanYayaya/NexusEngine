using System;

namespace NexusEngine.Pooling
{
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class PoolSettingAttribute : Attribute
    {
        public int Capacity { get; }
        public double ExpireTime { get; }

        public PoolSettingAttribute(int capacity, double expireTime = 0)
        {
            Capacity = capacity;
            ExpireTime = expireTime;
        }
    }
}
