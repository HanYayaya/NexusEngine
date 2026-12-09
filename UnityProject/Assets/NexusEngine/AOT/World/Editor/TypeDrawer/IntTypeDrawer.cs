#if UNITY_EDITOR
using System;
using UnityEditor;

namespace NexusEngine.World.Editor
{
    [TypeDrawer]
    public sealed class IntTypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(int);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            return EditorGUILayout.IntField(memberName, (int)value);
        }
    }
}
#endif
