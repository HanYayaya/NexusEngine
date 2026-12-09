#if UNITY_EDITOR
using System;
using UnityEditor;

namespace NexusEngine.World.Editor
{
    [TypeDrawer]
    public sealed class DateTimeTypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(DateTime);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            string dateString = value.ToString();
            string newDateString = EditorGUILayout.TextField(memberName, dateString);
            return newDateString != dateString ? DateTime.Parse(newDateString) : value;
        }
    }
}
#endif
