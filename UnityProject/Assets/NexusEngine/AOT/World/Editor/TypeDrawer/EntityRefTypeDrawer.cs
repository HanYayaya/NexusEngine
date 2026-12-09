#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace NexusEngine.World.Editor
{
    [TypeDrawer]
    public sealed class EntityRefTypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type)
        {
            return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(EntityRef<>);
        }

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            FieldInfo fieldInfo = memberType.GetField("m_Entity", BindingFlags.NonPublic | BindingFlags.Instance);
            Entity entity = (Entity)fieldInfo.GetValue(value);
            GameObject gameObject = entity?.ViewGO;
            EditorGUILayout.ObjectField(memberName, gameObject, typeof(GameObject), true);
            return value;
        }
    }
}
#endif
