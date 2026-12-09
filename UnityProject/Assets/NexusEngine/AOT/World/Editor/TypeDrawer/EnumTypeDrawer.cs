#if UNITY_EDITOR
using System;
using UnityEditor;

namespace NexusEngine.World.Editor
{
    [TypeDrawer]
    public sealed class EnumTypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type.IsEnum;

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            if (memberType.IsDefined(typeof(FlagsAttribute), false))
            {
                return EditorGUILayout.EnumFlagsField(memberName, (Enum)value);
            }

            return EditorGUILayout.EnumPopup(memberName, (Enum)value);
        }
    }
}
#endif
