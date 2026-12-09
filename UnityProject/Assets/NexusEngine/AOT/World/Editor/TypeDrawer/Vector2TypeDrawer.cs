#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace NexusEngine.World.Editor
{
    [TypeDrawer]
    public sealed class Vector2TypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(Vector2);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            return EditorGUILayout.Vector2Field(memberName, (Vector2)value);
        }
    }
}
#endif
