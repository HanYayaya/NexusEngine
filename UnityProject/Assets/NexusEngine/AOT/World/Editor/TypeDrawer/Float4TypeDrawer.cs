#if UNITY_EDITOR
using System;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace NexusEngine.World.Editor
{
    [TypeDrawer]
    public sealed class Float4TypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(float4);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            Vector4 vector = (float4)value;
            return new float4(EditorGUILayout.Vector4Field(memberName, vector));
        }
    }
}
#endif
