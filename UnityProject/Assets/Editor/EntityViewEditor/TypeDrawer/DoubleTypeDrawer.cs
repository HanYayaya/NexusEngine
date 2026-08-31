#if UNITY_EDITOR
using System;
using UnityEditor;

namespace GameLogic.World
{
    [TypeDrawer]
    public sealed class DoubleTypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(double);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            return EditorGUILayout.DoubleField(memberName, (double)value);
        }
    }
}
#endif
