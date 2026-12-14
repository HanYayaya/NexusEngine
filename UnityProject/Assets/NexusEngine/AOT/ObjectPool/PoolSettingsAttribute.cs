using System;

namespace NexusEngine.ObjectPool
{
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class PoolSettingsAttribute : Attribute
    {
        public int Capacity { get; set; } = 32;

        public double RetainSeconds { get; set; } = 60d;
    }
}
