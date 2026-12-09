#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace NexusEngine.World.Editor
{
    [TypeDrawer]
    public sealed class AnimationCurveTypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(AnimationCurve);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            return EditorGUILayout.CurveField(memberName, (AnimationCurve)value);
        }
    }
}
#endif
