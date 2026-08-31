#if UNITY_EDITOR
using System;
using UnityEditor;

namespace GameLogic.World
{
    [TypeDrawer]
    public sealed class BoolTypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(bool);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            return EditorGUILayout.Toggle(memberName, (bool)value);
        }
    }
}
#endif
