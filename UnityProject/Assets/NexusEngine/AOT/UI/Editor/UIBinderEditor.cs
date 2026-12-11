using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace NexusEngine.UI.Editor
{
    [CustomEditor(typeof(UIBinder))]
    public sealed class UIBinderEditor : UnityEditor.Editor
    {
        private SerializedProperty m_Components;
        private ReorderableList m_List;

        private void OnEnable()
        {
            m_Components = serializedObject.FindProperty("m_Components");
            m_List = new ReorderableList(serializedObject, m_Components, true, true, true, true)
            {
                elementHeight = EditorGUIUtility.singleLineHeight + 4f,
                drawHeaderCallback = rect => EditorGUI.LabelField(rect, "索引 / 节点名称 / 组件引用"),
                drawElementCallback = DrawElement,
                drawNoneElementCallback = rect => EditorGUI.LabelField(rect, "暂无绑定，点击 + 添加组件引用。"),
                onAddCallback = AddElement,
                onRemoveCallback = RemoveElement
            };
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));
            }

            m_List.DoLayoutList();
            EditorGUILayout.HelpBox("绑定按索引访问，调整列表顺序后请同步更新取值索引。", MessageType.Info);
            serializedObject.ApplyModifiedProperties();
        }

        private void DrawElement(Rect rect, int index, bool isActive, bool isFocused)
        {
            var element = m_Components.GetArrayElementAtIndex(index);
            var component = element.objectReferenceValue as Component;
            const float indexWidth = 40f;
            const float spacing = 6f;
            float nameWidth = Mathf.Min(130f, rect.width * 0.35f);

            rect.y += 2f;
            rect.height = EditorGUIUtility.singleLineHeight;
            var indexRect = new Rect(rect.x, rect.y, indexWidth, rect.height);
            var nameRect = new Rect(indexRect.xMax + spacing, rect.y, nameWidth, rect.height);
            var referenceRect = new Rect(nameRect.xMax + spacing, rect.y,
                rect.xMax - nameRect.xMax - spacing, rect.height);

            EditorGUI.LabelField(indexRect, index.ToString());
            EditorGUI.LabelField(nameRect, component != null ? component.gameObject.name : "空引用");
            EditorGUI.PropertyField(referenceRect, element, GUIContent.none);
        }

        private void AddElement(ReorderableList list)
        {
            int index = m_Components.arraySize;
            m_Components.arraySize++;
            m_Components.GetArrayElementAtIndex(index).objectReferenceValue = null;
            list.index = index;
        }

        private void RemoveElement(ReorderableList list)
        {
            int index = list.index;
            if (index < 0 || index >= m_Components.arraySize)
            {
                return;
            }

            int previousSize = m_Components.arraySize;
            m_Components.DeleteArrayElementAtIndex(index);
            if (m_Components.arraySize == previousSize)
            {
                // Unity 的对象引用数组可能先清空引用，再次删除才移除槽位。
                m_Components.DeleteArrayElementAtIndex(index);
            }

            list.index = Mathf.Min(index, m_Components.arraySize - 1);
        }
    }
}
