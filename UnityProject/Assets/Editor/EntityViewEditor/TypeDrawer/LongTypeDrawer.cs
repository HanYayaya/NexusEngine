#if UNITY_EDITOR
using System;
using UnityEditor;

namespace GameLogic.World
{
    [TypeDrawer]
    public sealed class LongTypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(long);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            return EditorGUILayout.LongField(memberName, (long)value);
        }
    }
}
#endif
