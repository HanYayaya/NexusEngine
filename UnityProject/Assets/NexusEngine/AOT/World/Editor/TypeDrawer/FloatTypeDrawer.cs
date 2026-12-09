#if UNITY_EDITOR
using System;
using UnityEditor;

namespace NexusEngine.World.Editor
{
    [TypeDrawer]
    public sealed class FloatTypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(float);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            return EditorGUILayout.FloatField(memberName, (float)value);
        }
    }
}
#endif
