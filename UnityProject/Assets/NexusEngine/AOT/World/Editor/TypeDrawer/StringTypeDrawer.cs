#if UNITY_EDITOR
using System;
using UnityEditor;

namespace NexusEngine.World.Editor
{
    [TypeDrawer]
    public sealed class StringTypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(string);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            return EditorGUILayout.DelayedTextField(memberName, (string)value);
        }
    }
}
#endif
