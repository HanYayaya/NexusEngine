using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameLogic.Combat.GAS.Editor
{
    [CustomEditor(typeof(GameplayEffectConfig))]
    internal sealed class GameplayEffectConfigEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            return new GameplayEffectConfigEditorView((GameplayEffectConfig)target);
        }
    }

    internal sealed class GameplayEffectConfigEditorView : VisualElement
    {
        private const string StyleSheetPath =
            "Assets/GameScripts/GASLite/Editor/Window/GASLiteEditorWindow.uss";
        private const string IdPath = "m_Id";
        private const string DebugNamePath = "m_DebugName";
        private const string DurationPolicyPath = "m_DurationPolicy";
        private const string DurationPath = "m_Duration";
        private const string ModifiersPath = "m_Modifiers";
        private const string GrantedTagsPath = "m_GrantedTags";
        private const string SourceRequirementsPath = "m_SourceRequirements";
        private const string TargetRequirementsPath = "m_TargetRequirements";

        private readonly GameplayEffectConfig m_Effect;
        private readonly SerializedObject m_SerializedObject;
        private readonly Action m_OnDisplayNameChanged;
        private readonly List<int> m_ModifierItems = new List<int>();
        private readonly List<GameplayTagListEditor> m_TagEditors = new List<GameplayTagListEditor>();

        private PropertyField m_IdField;
        private HelpBox m_IdValidation;
        private PropertyField m_DurationField;
        private Button m_ModifiersTab;
        private Button m_TagsTab;
        private VisualElement m_ModifiersPage;
        private VisualElement m_TagsPage;
        private VisualElement m_ModifierMasterDetail;
        private ListView m_ModifierList;
        private VisualElement m_ModifierDetails;
        private int m_SelectedModifierIndex = -1;

        internal GameplayEffectConfigEditorView(
            GameplayEffectConfig effect,
            Action onDisplayNameChanged = null,
            bool embedded = false)
        {
            m_Effect = effect;
            m_SerializedObject = new SerializedObject(effect);
            m_OnDisplayNameChanged = onDisplayNameChanged;

            AddToClassList("gas-effect-editor");
            if (embedded)
            {
                AddToClassList("gas-effect-editor--embedded");
            }
            StyleSheet styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleSheetPath);
            if (styleSheet != null)
            {
                styleSheets.Add(styleSheet);
            }

            Add(CreateOverview());
            Add(CreateContentSection());
            this.Bind(m_SerializedObject);

            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                Undo.undoRedoPerformed += OnUndoRedo;
                EditorApplication.projectChanged += RefreshIdValidation;
            });
            RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                Undo.undoRedoPerformed -= OnUndoRedo;
                EditorApplication.projectChanged -= RefreshIdValidation;
            });
        }

        private VisualElement CreateOverview()
        {
            var overview = new VisualElement();
            overview.AddToClassList("gas-effect-overview");
            overview.Add(CreateIdentityPane());
            return overview;
        }

        private VisualElement CreateIdentityPane()
        {
            var pane = new VisualElement();
            pane.AddToClassList("gas-effect-config-pane");

            var fields = new VisualElement();
            fields.AddToClassList("gas-ability-basic-fields");
            var nameField = new PropertyField(m_SerializedObject.FindProperty(DebugNamePath), "Name");
            nameField.RegisterCallback<SerializedPropertyChangeEvent>(_ => schedule.Execute(() =>
            {
                m_SerializedObject.Update();
                m_OnDisplayNameChanged?.Invoke();
            }));
            fields.Add(nameField);

            m_IdField = new PropertyField(m_SerializedObject.FindProperty(IdPath), "Id");
            m_IdField.AddToClassList("gas-ability-id-field");
            m_IdField.RegisterCallback<SerializedPropertyChangeEvent>(_ => schedule.Execute(RefreshIdValidation));
            fields.Add(m_IdField);

            var policyField = new PropertyField(m_SerializedObject.FindProperty(DurationPolicyPath), "Duration Policy");
            policyField.RegisterCallback<SerializedPropertyChangeEvent>(_ => schedule.Execute(UpdateDurationVisibility));
            fields.Add(policyField);

            m_DurationField = new PropertyField(m_SerializedObject.FindProperty(DurationPath), "Duration");
            fields.Add(m_DurationField);
            pane.Add(fields);

            m_IdValidation = new HelpBox(string.Empty, HelpBoxMessageType.Error);
            m_IdValidation.AddToClassList("gas-id-validation");
            pane.Add(m_IdValidation);
            RefreshIdValidation();
            UpdateDurationVisibility();
            return pane;
        }

        private VisualElement CreateContentSection()
        {
            var section = new VisualElement();
            section.AddToClassList("gas-ability-section");
            section.AddToClassList("gas-ability-tab-section");
            section.AddToClassList("gas-effect-content-section");

            var tabs = new VisualElement();
            tabs.AddToClassList("gas-ability-tab-bar");
            m_ModifiersTab = new Button(() => SelectPage(true)) { text = "Modifiers" };
            m_ModifiersTab.AddToClassList("gas-ability-tab");
            tabs.Add(m_ModifiersTab);
            m_TagsTab = new Button(() => SelectPage(false)) { text = "Tags & Requirements" };
            m_TagsTab.AddToClassList("gas-ability-tab");
            tabs.Add(m_TagsTab);
            section.Add(tabs);

            var pages = new VisualElement();
            pages.AddToClassList("gas-ability-tab-pages");
            m_ModifiersPage = CreateModifiersPage();
            m_TagsPage = CreateTagsPage();
            pages.Add(m_ModifiersPage);
            pages.Add(m_TagsPage);
            section.Add(pages);
            SelectPage(true);
            return section;
        }

        private VisualElement CreateModifiersPage()
        {
            var page = new VisualElement();
            page.AddToClassList("gas-ability-tab-page");

            m_ModifierMasterDetail = new VisualElement();
            m_ModifierMasterDetail.AddToClassList("gas-feature-master-detail");

            var listPane = new VisualElement();
            listPane.AddToClassList("gas-feature-list-pane");
            listPane.AddToClassList("gas-effect-modifier-list-pane");
            m_ModifierList = new ListView
            {
                itemsSource = m_ModifierItems,
                fixedItemHeight = 36f,
                selectionType = SelectionType.Single,
                reorderable = true,
                reorderMode = ListViewReorderMode.Animated,
                showBorder = false,
                showAlternatingRowBackgrounds = AlternatingRowBackground.None,
                makeItem = CreateModifierRow,
                bindItem = BindModifierRow,
            };
            m_ModifierList.AddToClassList("gas-feature-list");
            m_ModifierList.selectionChanged += _ =>
            {
                m_SelectedModifierIndex = m_ModifierList.selectedIndex;
                RebuildModifierDetails();
            };
            m_ModifierList.itemIndexChanged += OnModifierMoved;
            listPane.Add(m_ModifierList);

            var addButton = new Button(AddModifier) { text = "+ Add Modifier" };
            addButton.AddToClassList("gas-feature-add-button");
            listPane.Add(addButton);
            m_ModifierMasterDetail.Add(listPane);

            var detailScroll = new ScrollView(ScrollViewMode.Vertical);
            detailScroll.AddToClassList("gas-feature-details");
            m_ModifierDetails = new VisualElement();
            m_ModifierDetails.RegisterCallback<SerializedPropertyChangeEvent>(_ => schedule.Execute(() =>
            {
                m_SerializedObject.Update();
                if (m_SelectedModifierIndex >= 0 && m_SelectedModifierIndex < m_ModifierItems.Count)
                {
                    m_ModifierList.RefreshItem(m_SelectedModifierIndex);
                }
            }));
            detailScroll.Add(m_ModifierDetails);
            m_ModifierMasterDetail.Add(detailScroll);
            page.Add(m_ModifierMasterDetail);
            page.RegisterCallback<GeometryChangedEvent>(evt =>
                m_ModifierMasterDetail.EnableInClassList("gas-feature-master-detail--stacked", evt.newRect.width > 0f && evt.newRect.width < 480f));

            RebuildModifierItems();
            return page;
        }

        private VisualElement CreateTagsPage()
        {
            var page = new ScrollView(ScrollViewMode.Vertical);
            page.AddToClassList("gas-ability-tab-page");
            page.AddToClassList("gas-effect-tags-page");
            GameplayTagListEditor grantedTags = CreateTagListEditor(
                "Granted Tags",
                m_SerializedObject.FindProperty(GrantedTagsPath),
                true);
            grantedTags.AddToClassList("gas-effect-granted-tags");
            grantedTags.AddToClassList("gas-effect-tags-section");
            page.Add(grantedTags);
            page.Add(CreateRequirementsCard("Source Requirements", SourceRequirementsPath));
            page.Add(CreateRequirementsCard("Target Requirements", TargetRequirementsPath));
            return page;
        }

        private GameplayTagListEditor CreateTagListEditor(
            string title,
            SerializedProperty property,
            bool collapsible = false)
        {
            var editor = new GameplayTagListEditor(m_SerializedObject, property.propertyPath, title, collapsible);
            m_TagEditors.Add(editor);
            return editor;
        }

        private VisualElement CreateRequirementsCard(string title, string path)
        {
            var foldout = new Foldout { text = title, value = true };
            foldout.AddToClassList("gas-effect-property-card");
            foldout.AddToClassList("gas-effect-requirement-foldout");
            foldout.AddToClassList("gas-effect-tags-section");
            foldout.RegisterValueChangedCallback(evt =>
                foldout.EnableInClassList("gas-effect-tags-section--collapsed", !evt.newValue));

            SerializedProperty requirements = m_SerializedObject.FindProperty(path);
            var columns = new VisualElement();
            columns.AddToClassList("gas-effect-requirement-columns");
            GameplayTagListEditor requiredTags = CreateTagListEditor(
                "Required Tags",
                requirements.FindPropertyRelative("m_RequiredTags"));
            requiredTags.AddToClassList("gas-tag-list-editor--leading");
            columns.Add(requiredTags);
            columns.Add(CreateTagListEditor("Blocked Tags", requirements.FindPropertyRelative("m_BlockedTags")));
            columns.RegisterCallback<GeometryChangedEvent>(evt =>
                columns.EnableInClassList("gas-effect-requirement-columns--stacked", evt.newRect.width > 0f && evt.newRect.width < 440f));
            foldout.Add(columns);
            return foldout;
        }

        private void SelectPage(bool showModifiers)
        {
            m_ModifiersTab.EnableInClassList("gas-ability-tab--active", showModifiers);
            m_TagsTab.EnableInClassList("gas-ability-tab--active", !showModifiers);
            m_ModifiersPage.style.display = showModifiers ? DisplayStyle.Flex : DisplayStyle.None;
            m_TagsPage.style.display = showModifiers ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private static VisualElement CreateModifierRow()
        {
            var row = new VisualElement();
            row.AddToClassList("gas-feature-row");
            var label = new Label { name = "label" };
            label.AddToClassList("gas-feature-row-title");
            row.Add(label);
            return row;
        }

        private void BindModifierRow(VisualElement row, int visualIndex)
        {
            int modifierIndex = m_ModifierItems[visualIndex];
            SerializedProperty modifier = m_SerializedObject.FindProperty(ModifiersPath).GetArrayElementAtIndex(modifierIndex);
            var attribute = modifier.FindPropertyRelative("m_Attribute").objectReferenceValue as AttributeConfig;
            int operationIndex = modifier.FindPropertyRelative("m_Operation").enumValueIndex;
            string operation = modifier.FindPropertyRelative("m_Operation").enumDisplayNames[operationIndex];
            string attributeName = attribute == null
                ? "None"
                : string.IsNullOrWhiteSpace(attribute.Name) ? attribute.name : attribute.Name;
            row.Q<Label>("label").text = $"{attributeName} · {operation}";
        }

        private void RebuildModifierItems(int selectedIndex = -1)
        {
            m_SerializedObject.Update();
            SerializedProperty modifiers = m_SerializedObject.FindProperty(ModifiersPath);
            m_ModifierItems.Clear();
            for (int i = 0; i < modifiers.arraySize; i++)
            {
                m_ModifierItems.Add(i);
            }

            m_ModifiersTab.text = $"Modifiers ({modifiers.arraySize})";
            m_ModifierList.Rebuild();
            if (modifiers.arraySize == 0)
            {
                m_SelectedModifierIndex = -1;
                m_ModifierList.ClearSelection();
            }
            else
            {
                m_SelectedModifierIndex = Mathf.Clamp(selectedIndex >= 0 ? selectedIndex : m_SelectedModifierIndex, 0, modifiers.arraySize - 1);
                m_ModifierList.selectedIndex = m_SelectedModifierIndex;
            }

            RebuildModifierDetails();
        }

        private void RebuildModifierDetails()
        {
            m_ModifierDetails.Unbind();
            m_ModifierDetails.Clear();
            m_SerializedObject.Update();
            SerializedProperty modifiers = m_SerializedObject.FindProperty(ModifiersPath);
            if (m_SelectedModifierIndex < 0 || m_SelectedModifierIndex >= modifiers.arraySize)
            {
                var empty = new Label("Add a modifier to change an Attribute when this effect is applied.");
                empty.AddToClassList("gas-inline-empty-state");
                m_ModifierDetails.Add(empty);
                return;
            }

            SerializedProperty modifier = modifiers.GetArrayElementAtIndex(m_SelectedModifierIndex);
            var header = new VisualElement();
            header.AddToClassList("gas-card-header");
            var title = new Label("Modifier");
            title.AddToClassList("gas-card-title");
            header.Add(title);
            var actions = new VisualElement();
            actions.AddToClassList("gas-card-actions");
            var duplicate = new Button(DuplicateSelectedModifier) { text = "Duplicate" };
            duplicate.AddToClassList("gas-compact-button");
            actions.Add(duplicate);
            var remove = new Button(RemoveSelectedModifier) { text = "Delete" };
            remove.AddToClassList("gas-compact-button");
            actions.Add(remove);
            header.Add(actions);
            m_ModifierDetails.Add(header);

            var fields = new VisualElement();
            fields.AddToClassList("gas-property-group");
            fields.Add(new PropertyField(modifier.FindPropertyRelative("m_Attribute"), "Attribute"));
            fields.Add(new PropertyField(modifier.FindPropertyRelative("m_Operation"), "Operation"));
            fields.Add(new PropertyField(modifier.FindPropertyRelative("m_Priority"), "Priority"));
            m_ModifierDetails.Add(fields);
            m_ModifierDetails.Add(CreateMagnitudeEditor(modifier.FindPropertyRelative("m_Magnitude")));
            m_ModifierDetails.Bind(m_SerializedObject);
        }

        private VisualElement CreateMagnitudeEditor(SerializedProperty magnitude)
        {
            var content = new VisualElement();
            content.AddToClassList("gas-managed-reference-card");
            content.AddToClassList("gas-effect-magnitude-card");

            var header = new VisualElement();
            header.AddToClassList("gas-card-header");
            var title = new Label($"Magnitude · {ManagedReferenceTypeMenu.GetDisplayName(magnitude)}");
            title.AddToClassList("gas-card-title");
            header.Add(title);
            Type currentType = magnitude.managedReferenceValue?.GetType();
            var select = new Button
            {
                text = currentType == null ? "Select" : "Replace",
            };
            select.clicked += () => ManagedReferenceTypeMenu.Show<ModifierMagnitudeConfig>(
                select,
                SetMagnitudeType,
                currentType,
                currentType == null ? "Select" : "Replace");
            select.AddToClassList("gas-compact-button");
            header.Add(select);
            content.Add(header);

            if (magnitude.managedReferenceValue != null)
            {
                content.Add(CreateDirectChildFields(magnitude));
            }
            return content;
        }

        private static VisualElement CreateDirectChildFields(SerializedProperty parent)
        {
            var content = new VisualElement();
            content.AddToClassList("gas-property-group");
            SerializedProperty iterator = parent.Copy();
            SerializedProperty end = iterator.GetEndProperty();
            bool hasChild = iterator.NextVisible(true);
            while (hasChild && !SerializedProperty.EqualContents(iterator, end))
            {
                if (iterator.depth == parent.depth + 1)
                {
                    content.Add(new PropertyField(iterator.Copy()));
                }
                hasChild = iterator.NextVisible(false);
            }
            return content;
        }

        private void AddModifier()
        {
            Undo.RecordObject(m_Effect, "Add Gameplay Effect Modifier");
            m_SerializedObject.Update();
            SerializedProperty modifiers = m_SerializedObject.FindProperty(ModifiersPath);
            int index = modifiers.arraySize;
            modifiers.InsertArrayElementAtIndex(index);
            SerializedProperty modifier = modifiers.GetArrayElementAtIndex(index);
            modifier.FindPropertyRelative("m_Attribute").objectReferenceValue = null;
            modifier.FindPropertyRelative("m_Operation").enumValueIndex = 0;
            modifier.FindPropertyRelative("m_Magnitude").managedReferenceValue = new ConstantMagnitudeConfig();
            modifier.FindPropertyRelative("m_Priority").intValue = 0;
            m_SerializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(m_Effect);
            RebuildModifierItems(index);
        }

        private void DuplicateSelectedModifier()
        {
            Undo.RecordObject(m_Effect, "Duplicate Gameplay Effect Modifier");
            m_SerializedObject.Update();
            SerializedProperty modifiers = m_SerializedObject.FindProperty(ModifiersPath);
            int newIndex = m_SelectedModifierIndex + 1;
            modifiers.InsertArrayElementAtIndex(m_SelectedModifierIndex);
            modifiers.MoveArrayElement(m_SelectedModifierIndex + 1, newIndex);
            m_SerializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(m_Effect);
            RebuildModifierItems(newIndex);
        }

        private void RemoveSelectedModifier()
        {
            Undo.RecordObject(m_Effect, "Delete Gameplay Effect Modifier");
            m_SerializedObject.Update();
            SerializedProperty modifiers = m_SerializedObject.FindProperty(ModifiersPath);
            modifiers.DeleteArrayElementAtIndex(m_SelectedModifierIndex);
            m_SerializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(m_Effect);
            RebuildModifierItems(Mathf.Min(m_SelectedModifierIndex, modifiers.arraySize - 1));
        }

        private void OnModifierMoved(int previousIndex, int newIndex)
        {
            Undo.RecordObject(m_Effect, "Reorder Gameplay Effect Modifiers");
            m_SerializedObject.Update();
            m_SerializedObject.FindProperty(ModifiersPath).MoveArrayElement(previousIndex, newIndex);
            m_SerializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(m_Effect);
            RebuildModifierItems(newIndex);
        }

        private void SetMagnitudeType(Type type)
        {
            m_SerializedObject.Update();
            SerializedProperty modifiers = m_SerializedObject.FindProperty(ModifiersPath);
            if (m_SelectedModifierIndex < 0 || m_SelectedModifierIndex >= modifiers.arraySize)
            {
                return;
            }

            SerializedProperty magnitude = modifiers.GetArrayElementAtIndex(m_SelectedModifierIndex).FindPropertyRelative("m_Magnitude");
            if (magnitude.managedReferenceValue?.GetType() == type)
            {
                return;
            }

            Undo.RecordObject(m_Effect, "Change Modifier Magnitude");
            magnitude.managedReferenceValue = ManagedReferenceTypeMenu.Create(type);
            m_SerializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(m_Effect);
            RebuildModifierDetails();
        }

        private void UpdateDurationVisibility()
        {
            if (m_DurationField == null || m_Effect == null)
            {
                return;
            }

            m_SerializedObject.UpdateIfRequiredOrScript();
            GameplayEffectDurationPolicy policy = (GameplayEffectDurationPolicy)m_SerializedObject.FindProperty(DurationPolicyPath).enumValueIndex;
            m_DurationField.style.display = policy == GameplayEffectDurationPolicy.Duration ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void RefreshIdValidation()
        {
            if (m_Effect == null || m_IdField == null || m_IdValidation == null)
            {
                return;
            }

            m_SerializedObject.UpdateIfRequiredOrScript();
            long effectId = m_SerializedObject.FindProperty(IdPath).longValue;
            var duplicates = new List<string>();
            var visited = new HashSet<int>();
            var assetPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CollectAssetPaths("t:GameplayEffectConfig", assetPaths);
            CollectAssetPaths("t:AbilityConfig", assetPaths);
            foreach (string path in assetPaths)
            {
                UnityEngine.Object[] assets =
                    AssetDatabase.LoadAllAssetsAtPath(path);
                for (int j = 0; j < assets.Length; j++)
                {
                    if (!(assets[j] is GameplayEffectConfig other) ||
                        other == m_Effect ||
                        !visited.Add(other.GetInstanceID()) ||
                        other.Id != effectId)
                    {
                        continue;
                    }

                    duplicates.Add(other.name);
                }
            }

            bool isDuplicate = duplicates.Count > 0;
            m_IdField.EnableInClassList("gas-field--error", isDuplicate);
            m_IdValidation.style.display = isDuplicate ? DisplayStyle.Flex : DisplayStyle.None;
            if (isDuplicate)
            {
                m_IdValidation.text = $"Gameplay Effect Id {effectId} is already used by: {string.Join(", ", duplicates)}";
            }
        }

        private static void CollectAssetPaths(
            string filter,
            HashSet<string> paths)
        {
            string[] guids = AssetDatabase.FindAssets(filter);
            for (int i = 0; i < guids.Length; i++)
            {
                paths.Add(AssetDatabase.GUIDToAssetPath(guids[i]));
            }
        }

        private void OnUndoRedo()
        {
            if (m_Effect == null)
            {
                return;
            }

            m_SerializedObject.Update();
            UpdateDurationVisibility();
            RefreshIdValidation();
            RebuildModifierItems(m_SelectedModifierIndex);
            for (int i = 0; i < m_TagEditors.Count; i++)
            {
                m_TagEditors[i].Refresh();
            }
            m_OnDisplayNameChanged?.Invoke();
        }

        private sealed class GameplayTagListEditor : VisualElement
        {
            private readonly SerializedObject m_SerializedObject;
            private readonly string m_PropertyPath;
            private readonly string m_Title;
            private readonly List<int> m_Items = new List<int>();
            private readonly Label m_Header;
            private readonly Label m_EmptyState;
            private readonly ListView m_List;
            private readonly VisualElement m_Content;
            private readonly Foldout m_Foldout;
            private readonly Button m_AddButton;

            internal GameplayTagListEditor(
                SerializedObject serializedObject,
                string propertyPath,
                string title,
                bool collapsible)
            {
                m_SerializedObject = serializedObject;
                m_PropertyPath = propertyPath;
                m_Title = title;
                AddToClassList("gas-tag-list-editor");

                m_AddButton = new Button(AddTag) { text = "+ Add Tag" };
                m_AddButton.AddToClassList("gas-tag-list-add");
                if (collapsible)
                {
                    m_Foldout = new Foldout { text = title, value = true };
                    m_Foldout.AddToClassList("gas-tag-list-foldout");
                    m_Foldout.RegisterValueChangedCallback(evt =>
                    {
                        EnableInClassList("gas-tag-list-editor--collapsed", !evt.newValue);
                        EnableInClassList("gas-effect-tags-section--collapsed", !evt.newValue);
                    });
                    Add(m_Foldout);
                    m_AddButton.AddToClassList("gas-tag-list-add--foldout");
                    Add(m_AddButton);
                }
                else
                {
                    var header = new VisualElement();
                    header.AddToClassList("gas-tag-list-header");
                    m_Header = new Label();
                    m_Header.AddToClassList("gas-tag-list-title");
                    header.Add(m_Header);
                    header.Add(m_AddButton);
                    Add(header);
                }

                m_Content = new VisualElement();
                m_Content.AddToClassList("gas-tag-list-content");
                m_List = new ListView
                {
                    itemsSource = m_Items,
                    fixedItemHeight = 30f,
                    selectionType = SelectionType.None,
                    showBorder = false,
                    showAlternatingRowBackgrounds = AlternatingRowBackground.None,
                    makeItem = CreateRow,
                    bindItem = BindRow,
                };
                m_List.AddToClassList("gas-tag-list");
                m_Content.Add(m_List);

                m_EmptyState = new Label("No Tags");
                m_EmptyState.AddToClassList("gas-tag-list-empty");
                m_Content.Add(m_EmptyState);
                if (m_Foldout != null)
                {
                    m_Foldout.Add(m_Content);
                }
                else
                {
                    Add(m_Content);
                }
                Refresh();
            }

            internal void Refresh()
            {
                if (m_SerializedObject.targetObject == null)
                {
                    return;
                }

                m_SerializedObject.UpdateIfRequiredOrScript();
                SerializedProperty tags = m_SerializedObject.FindProperty(m_PropertyPath);
                m_Items.Clear();
                for (int i = 0; i < tags.arraySize; i++)
                {
                    m_Items.Add(i);
                }

                string title = $"{m_Title} ({tags.arraySize})";
                if (m_Foldout != null)
                {
                    m_Foldout.text = title;
                }
                else
                {
                    m_Header.text = title;
                }
                m_List.Rebuild();
                m_List.style.display = tags.arraySize > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                m_EmptyState.style.display = tags.arraySize == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }

            private VisualElement CreateRow()
            {
                var row = new GameplayTagRow();
                row.Value.ValueChanged += value => SetTag(row.Index, value);
                row.DeleteButton.clicked += () => RemoveTag(row.Index);
                return row;
            }

            private void BindRow(VisualElement element, int visualIndex)
            {
                var row = (GameplayTagRow)element;
                row.Index = m_Items[visualIndex];
                m_SerializedObject.UpdateIfRequiredOrScript();
                SerializedProperty tag = GetTags().GetArrayElementAtIndex(row.Index);
                row.Value.SetValueWithoutNotify(tag.FindPropertyRelative("m_Id").longValue);
            }

            private void AddTag()
            {
                if (m_Foldout != null)
                {
                    m_Foldout.value = true;
                }
                GameplayTagPicker.Show(m_AddButton, 0, value =>
                {
                    if (value == 0 || m_SerializedObject.targetObject == null)
                    {
                        return;
                    } 

                    m_SerializedObject.UpdateIfRequiredOrScript();
                    Undo.RecordObject(m_SerializedObject.targetObject, "Add Gameplay Effect Tag");
                    SerializedProperty tags = GetTags();
                    int index = tags.arraySize;
                    tags.InsertArrayElementAtIndex(index);
                    tags.GetArrayElementAtIndex(index).FindPropertyRelative("m_Id").longValue = value;
                    SaveAndRefresh();
                });
            }

            private void RemoveTag(int index)
            {
                m_SerializedObject.UpdateIfRequiredOrScript();
                SerializedProperty tags = GetTags();
                if (index < 0 || index >= tags.arraySize)
                {
                    return;
                }

                Undo.RecordObject(m_SerializedObject.targetObject, "Delete Gameplay Effect Tag");
                tags.DeleteArrayElementAtIndex(index);
                SaveAndRefresh();
            }

            private void SetTag(int index, long value)
            {
                if (value == 0)
                {
                    RemoveTag(index);
                    return;
                }

                m_SerializedObject.UpdateIfRequiredOrScript();
                SerializedProperty tags = GetTags();
                if (index < 0 || index >= tags.arraySize)
                {
                    return;
                }

                SerializedProperty tagId = tags.GetArrayElementAtIndex(index).FindPropertyRelative("m_Id");
                if (tagId.longValue == value)
                {
                    return;
                }

                Undo.RecordObject(m_SerializedObject.targetObject, "Change Gameplay Effect Tag");
                tagId.longValue = value;
                m_SerializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(m_SerializedObject.targetObject);
            }

            private SerializedProperty GetTags()
            {
                return m_SerializedObject.FindProperty(m_PropertyPath);
            }

            private void SaveAndRefresh()
            {
                m_SerializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(m_SerializedObject.targetObject);
                Refresh();
            }

            private sealed class GameplayTagRow : VisualElement
            {
                internal readonly GameplayTagField Value;
                internal readonly Button DeleteButton;
                internal int Index;

                internal GameplayTagRow()
                {
                    AddToClassList("gas-tag-list-row");
                    Value = new GameplayTagField();
                    Value.AddToClassList("gas-tag-list-value");
                    Add(Value);
                    DeleteButton = new Button { text = "×", tooltip = "Delete Tag" };
                    DeleteButton.AddToClassList("gas-tag-list-remove");
                    Add(DeleteButton);
                }
            }
        }
    }
}
