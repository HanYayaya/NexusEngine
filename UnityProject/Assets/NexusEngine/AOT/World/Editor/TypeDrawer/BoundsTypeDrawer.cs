#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace NexusEngine.World.Editor
{
    [TypeDrawer]
    public sealed class BoundsTypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(Bounds);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            return EditorGUILayout.BoundsField(memberName, (Bounds)value);
        }
    }
}
#endif
