#if UNITY_EDITOR
using System;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace NexusEngine.World.Editor
{
    [TypeDrawer]
    public sealed class Float2TypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(float2);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            Vector2 vector = (float2)value;
            return new float2(EditorGUILayout.Vector2Field(memberName, vector));
        }
    }
}
#endif
