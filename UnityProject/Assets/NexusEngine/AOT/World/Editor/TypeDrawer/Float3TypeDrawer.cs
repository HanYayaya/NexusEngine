#if UNITY_EDITOR
using System;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace NexusEngine.World.Editor
{
    [TypeDrawer]
    public sealed class Float3TypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(float3);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            Vector3 vector = (float3)value;
            return new float3(EditorGUILayout.Vector3Field(memberName, vector));
        }
    }
}
#endif
