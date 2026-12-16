#if UNITY_EDITOR
using System;

namespace NexusEngine.Core.Editor
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class TypeDrawerAttribute : Attribute
    {
    }
}
#endif
