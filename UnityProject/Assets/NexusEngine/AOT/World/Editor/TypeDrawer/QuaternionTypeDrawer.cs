#if UNITY_EDITOR
using System;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace NexusEngine.World.Editor
{
    [TypeDrawer]
    public sealed class QuaternionTypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(quaternion);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            Vector4 vector = ((quaternion)value).value;
            return new quaternion(EditorGUILayout.Vector4Field(memberName, vector));
        }
    }
}
#endif
