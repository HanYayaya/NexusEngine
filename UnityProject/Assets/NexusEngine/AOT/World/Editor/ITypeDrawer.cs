#if UNITY_EDITOR
using System;

namespace NexusEngine.World.Editor
{
    public interface ITypeDrawer
    {
        bool HandlesType(Type type);

        object DrawAndGetNewValue(Type memberType, string memberName, object value, object target);
    }
}
#endif
