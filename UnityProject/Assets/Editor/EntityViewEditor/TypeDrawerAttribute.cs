#if UNITY_EDITOR
using System;

namespace GameLogic.World
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class TypeDrawerAttribute : Attribute
    {
    }
}
#endif
