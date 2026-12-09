#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;

namespace NexusEngine.World.Editor
{
    [TypeDrawer]
    public sealed class DictionaryIntLongTypeDrawer : ITypeDrawer
    {
        public bool HandlesType(Type type) => type == typeof(Dictionary<int, long>);

        public object DrawAndGetNewValue(Type memberType, string memberName, object value, object target)
        {
            Dictionary<int, long> dictionary = value as Dictionary<int, long>;
            EditorGUILayout.LabelField($"{memberName}:");
            foreach ((int key, long entryValue) in dictionary)
            {
                if (entryValue == 0)
                {
                    continue;
                }

                EditorGUILayout.LongField($"    {key} :", entryValue);
            }

            return value;
        }
    }
}
#endif
