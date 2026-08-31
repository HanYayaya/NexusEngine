#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace GameLogic.World
{
    [TypeDrawer]
    public sealed class Vector4TypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(Vector4);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            return EditorGUILayout.Vector4Field(memberName, (Vector4)value);
        }
    }
}
#endif
