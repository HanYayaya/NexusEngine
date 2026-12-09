#if UNITY_EDITOR
using System;

namespace NexusEngine.World.Editor
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class TypeDrawerAttribute : Attribute
    {
    }
}
#endif
