#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace NexusEngine.World.Editor
{
    [TypeDrawer]
    public sealed class Vector3TypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(Vector3);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            return EditorGUILayout.Vector3Field(memberName, (Vector3)value);
        }
    }
}
#endif
