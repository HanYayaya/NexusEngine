#if UNITY_EDITOR
using System;
using UnityEditor;

namespace NexusEngine.World.Editor
{
    [TypeDrawer]
    public sealed class CharTypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(char);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            string text = EditorGUILayout.TextField(memberName, ((char)value).ToString());
            return text.Length > 0 ? text[0] : default(char);
        }
    }
}
#endif
