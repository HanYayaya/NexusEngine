#if UNITY_EDITOR
using System;
using NexusEngine.Pooling;
using UnityEditor;
using UnityEngine;

namespace NexusEngine.Core.Editor
{
    [TypeDrawer]
    public sealed class ObjectRefTypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type)
        {
            return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ObjectRef<>);
        }

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            var entity = memberType.GetProperty("Value").GetValue(value) as Entity;
            GameObject gameObject = entity?.ViewGO;
            EditorGUILayout.ObjectField(memberName, gameObject, typeof(GameObject), true);
            return value;
        }
    }
}
#endif
