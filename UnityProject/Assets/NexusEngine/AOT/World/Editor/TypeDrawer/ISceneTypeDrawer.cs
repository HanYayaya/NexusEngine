#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace NexusEngine.World.Editor
{
    [TypeDrawer]
    public sealed class ISceneTypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(IScene);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            Scene scene = (Scene)value;
            EditorGUILayout.ObjectField(memberName, scene.ViewGO, typeof(GameObject), true);
            return value;
        }
    }
}
#endif
