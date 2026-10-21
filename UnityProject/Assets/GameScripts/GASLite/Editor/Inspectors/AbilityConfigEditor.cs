using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameLogic.Combat.GAS.Editor
{
    [CustomEditor(typeof(AbilityConfig), true)]
    internal sealed class AbilityConfigEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            return new AbilityConfigEditorView((AbilityConfig)target);
        }
    }

    internal sealed class AbilityConfigEditorView : VisualElement
    {
        private enum BehaviorPage
        {
            Cost,
            Cooldown,
            Features,
        }

        private const string StyleSheetPath =
            "Assets/GameScripts/GASLite/Editor/Window/GASLiteEditorWindow.uss";
        private const string IdPath = "m_Id";
        private const string DebugNamePath = "m_DebugName";
        private const string MaxLevelPath = "m_MaxLevel";
        private const string ActivationTargetPath = "m_ActivationTarget";
        private const string FeaturesPath = "m_Features";
        private const string CostEffectPath = "m_CostEffect";
        private const string CooldownEffectPath = "m_CooldownEffect";
        private static bool s_SaveAssetsScheduled;

        private readonly AbilityConfig m_Ability;
        private readonly SerializedObject m_SerializedObject;
        private readonly Action m_OnDisplayNameChanged;
        private readonly Action<GameplayEffectConfig> m_OnOpenEffect;
        private readonly List<int> m_FeatureItems = new List<int>();

        private PropertyField m_IdField;
        private HelpBox m_IdValidation;
        private VisualElement m_ActivationTargetContent;
        private VisualElement m_Overview;
        private VisualElement m_CostEffectCard;
        private VisualElement m_CooldownEffectCard;
        private Button m_CostTab;
        private Button m_CooldownTab;
        private Button m_FeaturesTab;
        private VisualElement m_FeaturesPage;
        private VisualElement m_FeatureMasterDetail;
        private ListView m_FeatureList;
        private VisualElement m_FeatureDetails;
        private int m_SelectedFeatureIndex = -1;

        internal AbilityConfigEditorView(
            AbilityConfig ability,
            Action onDisplayNameChanged = null,
            Action<GameplayEffectConfig> onOpenEffect = null)
        {
            m_Ability = ability;
            m_SerializedObject = new SerializedObject(ability);
            m_OnDisplayNameChanged = onDisplayNameChanged;
            m_OnOpenEffect = onOpenEffect;
            AddToClassList("gas-ability-editor");
            StyleSheet styleSheet =
                AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleSheetPath);
            if (styleSheet != null)
            {
                styleSheets.Add(styleSheet);
            }

            Add(CreateOverview());
            Add(CreateBehaviorSection());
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
            m_Overview = new VisualElement();
            m_Overview.AddToClassList("gas-ability-overview");
            m_Overview.Add(CreateHeader());
            return m_Overview;
        }

        private VisualElement CreateHeader()
        {
            var header = new VisualElement();
            header.AddToClassList("gas-ability-config-pane");

            var fields = new VisualElement();
            fields.AddToClassList("gas-ability-basic-fields");

            var debugName = new PropertyField(
                m_SerializedObject.FindProperty(DebugNamePath),
                "Name");
            debugName.AddToClassList("gas-ability-name-field");
            debugName.RegisterCallback<SerializedPropertyChangeEvent>(_ =>
            {
                schedule.Execute(() =>
                {
                    m_SerializedObject.Update();
                    m_OnDisplayNameChanged?.Invoke();
                });
            });
            fields.Add(debugName);

            var maxLevel = new PropertyField(
                m_SerializedObject.FindProperty(MaxLevelPath),
                "Max Level");
            maxLevel.AddToClassList("gas-ability-level-field");
            fields.Add(maxLevel);

            m_IdField = new PropertyField(
                m_SerializedObject.FindProperty(IdPath),
                "Id");
            m_IdField.AddToClassList("gas-ability-id-field");
            m_IdField.RegisterCallback<SerializedPropertyChangeEvent>(_ =>
                schedule.Execute(RefreshIdValidation));
            fields.Add(m_IdField);

            AddAbilitySpecificFields(fields);

            m_ActivationTargetContent = new VisualElement();
            m_ActivationTargetContent.AddToClassList(
                "gas-activation-target-field");
            fields.Add(m_ActivationTargetContent);
            RebuildActivationTarget();

            header.Add(fields);
            m_IdValidation = new HelpBox(
                string.Empty,
                HelpBoxMessageType.Error);
            m_IdValidation.AddToClassList("gas-id-validation");
            header.Add(m_IdValidation);
            RefreshIdValidation();
            return header;
        }

        private void AddAbilitySpecificFields(VisualElement fields)
        {
            SerializedProperty iterator = m_SerializedObject.GetIterator();
            bool enterChildren = true;
            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (iterator.depth == 0 &&
                    !IsBaseAbilityProperty(iterator.propertyPath))
                {
                    fields.Add(new PropertyField(iterator.Copy()));
                }
            }
        }

        private static bool IsBaseAbilityProperty(string path)
        {
            return path == "m_Script" ||
                   path == IdPath ||
                   path == DebugNamePath ||
                   path == MaxLevelPath ||
                   path == ActivationTargetPath ||
                   path == FeaturesPath ||
                   path == CostEffectPath ||
                   path == CooldownEffectPath;
        }

        private void RebuildActivationTarget()
        {
            m_ActivationTargetContent.Unbind();
            m_ActivationTargetContent.Clear();
            m_SerializedObject.Update();
            SerializedProperty activationTarget =
                m_SerializedObject.FindProperty(ActivationTargetPath);
            bool hasTargetConfig =
                activationTarget.managedReferenceValue != null;

            Type currentType =
                activationTarget.managedReferenceValue?.GetType();
            List<Type> targetTypes = ManagedReferenceTypeMenu
                .GetSelectableTypes<AbilityActivationTargetConfig>();
            int currentIndex = targetTypes.IndexOf(currentType);
            if (currentIndex < 0)
            {
                currentIndex = 0;
            }

            if (targetTypes.Count > 0)
            {
                var targetType = new PopupField<Type>(
                    "Target",
                    targetTypes,
                    currentIndex)
                {
                    formatSelectedValueCallback =
                        ManagedReferenceTypeMenu.GetMenuDisplayName,
                    formatListItemCallback =
                        ManagedReferenceTypeMenu.GetMenuDisplayName,
                };
                targetType.AddToClassList(
                    "gas-activation-target-popup");
                targetType.RegisterValueChangedCallback(evt =>
                    SetActivationTargetType(evt.newValue));
                m_ActivationTargetContent.Add(targetType);
            }

            if (hasTargetConfig)
            {
                VisualElement fields =
                    CreateDirectChildFields(activationTarget);
                if (fields.childCount > 0)
                {
                    m_ActivationTargetContent.Add(fields);
                }
            }

            m_ActivationTargetContent.Bind(m_SerializedObject);
        }

        private VisualElement CreateBehaviorSection()
        {
            var section = new VisualElement();
            section.AddToClassList("gas-ability-section");
            section.AddToClassList("gas-ability-tab-section");

            var tabs = new VisualElement();
            tabs.AddToClassList("gas-ability-tab-bar");
            m_CostTab = CreateBehaviorTab(
                "Cost",
                BehaviorPage.Cost);
            tabs.Add(m_CostTab);
            m_CooldownTab = CreateBehaviorTab(
                "Cooldown",
                BehaviorPage.Cooldown);
            tabs.Add(m_CooldownTab);
            m_FeaturesTab = CreateBehaviorTab(
                "Features",
                BehaviorPage.Features);
            tabs.Add(m_FeaturesTab);
            section.Add(tabs);

            var pages = new VisualElement();
            pages.AddToClassList("gas-ability-tab-pages");

            m_CostEffectCard = CreateEffectCard(
                "Cost Effect",
                CostEffectPath);
            m_CostEffectCard.AddToClassList("gas-ability-tab-page");
            m_CostEffectCard.AddToClassList(
                "gas-activation-effect-card");
            pages.Add(m_CostEffectCard);

            m_CooldownEffectCard = CreateEffectCard(
                "Cooldown Effect",
                CooldownEffectPath);
            m_CooldownEffectCard.AddToClassList("gas-ability-tab-page");
            m_CooldownEffectCard.AddToClassList(
                "gas-activation-effect-card");
            pages.Add(m_CooldownEffectCard);

            m_FeaturesPage = CreateFeaturesPage();
            pages.Add(m_FeaturesPage);
            section.Add(pages);
            SelectBehaviorPage(BehaviorPage.Features);
            return section;
        }

        private Button CreateBehaviorTab(string text, BehaviorPage page)
        {
            var tab = new Button(() => SelectBehaviorPage(page))
            {
                text = text,
            };
            tab.AddToClassList("gas-ability-tab");
            return tab;
        }

        private void SelectBehaviorPage(BehaviorPage page)
        {
            bool showCost = page == BehaviorPage.Cost;
            bool showCooldown = page == BehaviorPage.Cooldown;
            bool showFeatures = page == BehaviorPage.Features;
            m_CostTab.EnableInClassList(
                "gas-ability-tab--active",
                showCost);
            m_CooldownTab.EnableInClassList(
                "gas-ability-tab--active",
                showCooldown);
            m_FeaturesTab.EnableInClassList(
                "gas-ability-tab--active",
                showFeatures);
            m_CostEffectCard.style.display = showCost
                ? DisplayStyle.Flex
                : DisplayStyle.None;
            m_CooldownEffectCard.style.display = showCooldown
                ? DisplayStyle.Flex
                : DisplayStyle.None;
            m_FeaturesPage.style.display = showFeatures
                ? DisplayStyle.Flex
                : DisplayStyle.None;
            if (showFeatures)
            {
                schedule.Execute(() =>
                    UpdateFeatureLayout(m_FeaturesPage.resolvedStyle.width));
            }
        }

        private VisualElement CreateFeaturesPage()
        {
            var page = new VisualElement();
            page.AddToClassList("gas-ability-tab-page");

            m_FeatureMasterDetail = new VisualElement();
            m_FeatureMasterDetail.AddToClassList(
                "gas-feature-master-detail");

            var listPane = new VisualElement();
            listPane.AddToClassList("gas-feature-list-pane");

            m_FeatureList = new ListView
            {
                itemsSource = m_FeatureItems,
                fixedItemHeight = 36f,
                selectionType = SelectionType.Single,
                reorderable = true,
                reorderMode = ListViewReorderMode.Animated,
                showBorder = false,
                showAlternatingRowBackgrounds =
                    AlternatingRowBackground.None,
                makeItem = CreateFeatureRow,
                bindItem = BindFeatureRow,
            };
            m_FeatureList.AddToClassList("gas-feature-list");
            m_FeatureList.selectionChanged += _ =>
            {
                m_SelectedFeatureIndex = m_FeatureList.selectedIndex;
                RebuildFeatureDetails();
            };
            m_FeatureList.itemIndexChanged += OnFeatureMoved;
            listPane.Add(m_FeatureList);

            var addButton = new Button
            {
                text = "+ Add Feature",
            };
            addButton.clicked += () =>
                ManagedReferenceTypeMenu.Show<AbilityFeatureConfig>(
                    addButton,
                    AddFeature,
                    actionLabel: "Add Feature");
            addButton.AddToClassList("gas-feature-add-button");
            listPane.Add(addButton);
            m_FeatureMasterDetail.Add(listPane);

            m_FeatureDetails = new VisualElement();
            m_FeatureDetails.AddToClassList("gas-feature-details");
            m_FeatureDetails.RegisterCallback<
                SerializedPropertyChangeEvent>(_ =>
            {
                schedule.Execute(() =>
                {
                    m_SerializedObject.Update();
                    if (m_SelectedFeatureIndex >= 0 &&
                        m_SelectedFeatureIndex < m_FeatureItems.Count)
                    {
                        m_FeatureList.RefreshItem(
                            m_SelectedFeatureIndex);
                    }
                });
            });
            m_FeatureMasterDetail.Add(m_FeatureDetails);
            page.Add(m_FeatureMasterDetail);

            page.RegisterCallback<GeometryChangedEvent>(evt =>
                UpdateFeatureLayout(evt.newRect.width));

            RebuildFeatureItems();
            return page;
        }

        private void UpdateFeatureLayout(float width)
        {
            if (width <= 0f)
            {
                return;
            }

            m_FeatureMasterDetail.EnableInClassList(
                "gas-feature-master-detail--stacked",
                width < 640f);
        }

        private VisualElement CreateEffectCard(string title, string path)
        {
            var card = new VisualElement();
            card.AddToClassList("gas-effect-card");
            RebuildEffectCard(card, title, path);
            return card;
        }

        private void RebuildEffectCard(
            VisualElement card,
            string title,
            string path)
        {
            card.Unbind();
            card.Clear();
            m_SerializedObject.Update();
            SerializedProperty property =
                m_SerializedObject.FindProperty(path);

            var header = new VisualElement();
            header.AddToClassList("gas-card-header");

            var titleLabel = new Label(title);
            titleLabel.AddToClassList("gas-card-title");
            header.Add(titleLabel);

            Func<SerializedProperty> resolveProperty = () =>
                m_SerializedObject.FindProperty(path);
            AddEffectActions(
                header,
                resolveProperty,
                title,
                () => RebuildEffectCard(card, title, path));

            card.Add(header);
            if (property.objectReferenceValue is GameplayEffectConfig effect)
            {
                card.Add(CreateInlineEffectScroll(effect));
            }
        }

        private static VisualElement CreateFeatureRow()
        {
            var row = new VisualElement();
            row.AddToClassList("gas-feature-row");

            var type = new Label();
            type.name = "type";
            type.AddToClassList("gas-feature-row-title");
            row.Add(type);
            return row;
        }

        private void BindFeatureRow(VisualElement row, int visualIndex)
        {
            int featureIndex = m_FeatureItems[visualIndex];
            SerializedProperty features =
                m_SerializedObject.FindProperty(FeaturesPath);
            SerializedProperty feature =
                features.GetArrayElementAtIndex(featureIndex);

            row.Q<Label>("type").text =
                GetFeatureDisplayName(feature);
        }

        private void RebuildFeatureItems(int selectedIndex = -1)
        {
            m_SerializedObject.Update();
            SerializedProperty features =
                m_SerializedObject.FindProperty(FeaturesPath);

            m_FeatureItems.Clear();
            for (int i = 0; i < features.arraySize; i++)
            {
                m_FeatureItems.Add(i);
            }

            m_FeatureList.style.height = Mathf.Clamp(
                features.arraySize * 36f + 2f,
                38f,
                218f);
            m_FeatureList.Rebuild();

            if (features.arraySize == 0)
            {
                m_SelectedFeatureIndex = -1;
                m_FeatureList.ClearSelection();
            }
            else
            {
                m_SelectedFeatureIndex = Mathf.Clamp(
                    selectedIndex >= 0
                        ? selectedIndex
                        : m_SelectedFeatureIndex,
                    0,
                    features.arraySize - 1);
                m_FeatureList.selectedIndex = m_SelectedFeatureIndex;
            }

            RebuildFeatureDetails();
        }

        private void RebuildFeatureDetails()
        {
            m_FeatureDetails.Unbind();
            m_FeatureDetails.Clear();
            m_SerializedObject.Update();
            SerializedProperty features =
                m_SerializedObject.FindProperty(FeaturesPath);

            if (m_SelectedFeatureIndex < 0 ||
                m_SelectedFeatureIndex >= features.arraySize)
            {
                var empty = new Label(
                    "Add a feature to extend the ability hit behavior.");
                empty.AddToClassList("gas-inline-empty-state");
                m_FeatureDetails.Add(empty);
                return;
            }

            SerializedProperty feature = features.GetArrayElementAtIndex(
                m_SelectedFeatureIndex);
            var header = new VisualElement();
            header.AddToClassList("gas-card-header");

            var title = new Label(
                GetFeatureDisplayName(feature));
            title.AddToClassList("gas-card-title");
            header.Add(title);

            var actions = new VisualElement();
            actions.AddToClassList("gas-card-actions");
            var duplicate = new Button(DuplicateSelectedFeature)
            {
                text = "Duplicate",
            };
            duplicate.AddToClassList("gas-compact-button");
            actions.Add(duplicate);

            var remove = new Button(RemoveSelectedFeature)
            {
                text = "Delete",
            };
            remove.AddToClassList("gas-compact-button");
            actions.Add(remove);
            header.Add(actions);
            m_FeatureDetails.Add(header);

            m_FeatureDetails.Add(CreateFeatureBodyScroll(CreateDirectChildFields(feature)));

            m_FeatureDetails.Bind(m_SerializedObject);
        }

        private VisualElement CreateInlineEffectScroll(GameplayEffectConfig effect)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("gas-inline-effect-scroll");
            VisualElement content = CreateInlineEffectEditor(effect);
            scroll.Add(content);
            scroll.contentViewport.RegisterCallback<GeometryChangedEvent>(
                evt => content.style.minHeight = evt.newRect.height);
            return scroll;
        }

        private static VisualElement CreateFeatureBodyScroll(VisualElement body)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("gas-feature-body-scroll");
            scroll.Add(body);
            return scroll;
        }

        private VisualElement CreateInlineEffectEditor(
            GameplayEffectConfig effect)
        {
            bool isPrivate = GameplayEffectSubAssetUtility.IsEmbeddedIn(
                effect,
                m_Ability);
            var content = new VisualElement();
            content.AddToClassList("gas-inline-effect-details");

            var host = new VisualElement();
            host.AddToClassList("gas-inline-effect-editor-host");
            content.Add(host);

            host.schedule.Execute(() =>
            {
                if (host.childCount > 0 || effect == null)
                {
                    return;
                }

                if (!isPrivate)
                {
                    host.Add(new HelpBox(
                        "This is a shared Gameplay Effect. Changes here affect every reference.",
                        HelpBoxMessageType.Info));
                }

                var editor = new GameplayEffectConfigEditorView(
                    effect,
                    embedded: true);
                host.Add(editor);
            });
            return content;
        }

        private void AddEffectActions(
            VisualElement header,
            Func<SerializedProperty> resolveProperty,
            string privateName,
            Action rebuild)
        {
            SerializedProperty property = resolveProperty();
            GameplayEffectConfig effect =
                property?.objectReferenceValue as GameplayEffectConfig;
            var actions = new VisualElement();
            actions.AddToClassList("gas-card-actions");

            if (effect == null)
            {
                var createPrivate = new Button(() => CreatePrivateEffect(
                    resolveProperty,
                    privateName,
                    null,
                    rebuild))
                {
                    text = "Create Private",
                    tooltip = "Create a private Gameplay Effect inside this Ability asset.",
                };
                createPrivate.AddToClassList("gas-compact-button");
                actions.Add(createPrivate);

                var selectShared = new Button { text = "Select Shared" };
                selectShared.tooltip = "Reference an independent shared Gameplay Effect asset.";
                selectShared.clicked += () => SelectSharedEffect(
                    selectShared,
                    resolveProperty,
                    null,
                    rebuild);
                selectShared.AddToClassList("gas-compact-button");
                actions.Add(selectShared);
                header.Add(actions);
                return;
            }

            var open = new Button(() => OpenEffect(effect)) { text = "Open" };
            open.AddToClassList("gas-compact-button");
            actions.Add(open);

            bool isPrivate = GameplayEffectSubAssetUtility.IsEmbeddedIn(effect, m_Ability);
            if (isPrivate)
            {
                var extract = new Button(() => ExtractSharedEffect(
                    resolveProperty,
                    effect,
                    rebuild))
                {
                    text = "Extract",
                    tooltip = "Copy this private Gameplay Effect to a shared asset.",
                };
                extract.AddToClassList("gas-compact-button");
                actions.Add(extract);

                var delete = new Button(() => DeletePrivateEffect(
                    resolveProperty,
                    effect,
                    rebuild))
                {
                    text = "Delete",
                };
                delete.AddToClassList("gas-compact-button");
                actions.Add(delete);
            }
            else
            {
                var changeShared = new Button { text = "Change" };
                changeShared.tooltip = "Select a different shared Gameplay Effect asset.";
                changeShared.clicked += () => SelectSharedEffect(
                    changeShared,
                    resolveProperty,
                    effect,
                    rebuild);
                changeShared.AddToClassList("gas-compact-button");
                actions.Add(changeShared);

                var createPrivate = new Button(() => CreatePrivateEffect(
                    resolveProperty,
                    privateName,
                    effect,
                    rebuild))
                {
                    text = "Private Copy",
                    tooltip = "Copy this shared Gameplay Effect into the Ability asset.",
                };
                createPrivate.AddToClassList("gas-compact-button");
                actions.Add(createPrivate);

                var clear = new Button(() => SetEffectReference(
                    resolveProperty,
                    null,
                    "Clear Shared Gameplay Effect",
                    rebuild))
                {
                    text = "Clear",
                };
                clear.AddToClassList("gas-compact-button");
                actions.Add(clear);
            }

            header.Add(actions);
        }

        private void SelectSharedEffect(
            VisualElement anchor,
            Func<SerializedProperty> resolveProperty,
            GameplayEffectConfig current,
            Action rebuild)
        {
            SharedGameplayEffectPicker.Show(
                anchor,
                current,
                selected => SetEffectReference(
                    resolveProperty,
                    selected,
                    "Select Shared Gameplay Effect",
                    rebuild));
        }

        private void DeletePrivateEffect(
            Func<SerializedProperty> resolveProperty,
            GameplayEffectConfig effect,
            Action rebuild)
        {
            if (!EditorUtility.DisplayDialog(
                    "Delete Private Gameplay Effect",
                    $"Delete '{effect.name}' from this Ability?\n\n" +
                    "This removes the embedded Gameplay Effect when no other field references it.",
                    "Delete",
                    "Cancel"))
            {
                return;
            }

            SetEffectReference(
                resolveProperty,
                null,
                "Delete Private Gameplay Effect",
                rebuild);
        }

        private void CreatePrivateEffect(
            Func<SerializedProperty> resolveProperty,
            string privateName,
            GameplayEffectConfig source,
            Action rebuild)
        {
            GameplayEffectConfig effect =
                GameplayEffectSubAssetUtility.CreateEmbedded(
                    m_Ability,
                    privateName,
                    source);
            SetEffectReference(
                resolveProperty,
                effect,
                "Assign Private Gameplay Effect",
                rebuild);
        }

        private void ExtractSharedEffect(
            Func<SerializedProperty> resolveProperty,
            GameplayEffectConfig source,
            Action rebuild)
        {
            string abilityPath = AssetDatabase.GetAssetPath(m_Ability);
            string folder = Path.GetDirectoryName(abilityPath)?.Replace('\\', '/');
            string selectedPath = EditorUtility.SaveFilePanelInProject(
                "Create Shared Gameplay Effect",
                source.name,
                "asset",
                "Choose where to save the shared GameplayEffectConfig.",
                AssetDatabase.IsValidFolder(folder) ? folder : "Assets");
            if (string.IsNullOrEmpty(selectedPath))
            {
                return;
            }

            string assetPath = AssetDatabase.GenerateUniqueAssetPath(selectedPath);
            GameplayEffectConfig shared =
                GameplayEffectSubAssetUtility.CreateSharedCopy(source, assetPath);
            SetEffectReference(
                resolveProperty,
                shared,
                "Extract Shared Gameplay Effect",
                rebuild);
            OpenEffect(shared);
        }

        private void SetEffectReference(
            Func<SerializedProperty> resolveProperty,
            GameplayEffectConfig value,
            string undoName,
            Action rebuild)
        {
            m_SerializedObject.Update();
            SerializedProperty property = resolveProperty();
            if (property == null)
            {
                return;
            }

            var previous = property.objectReferenceValue as GameplayEffectConfig;
            if (previous == value)
            {
                return;
            }

            Undo.RecordObject(m_Ability, undoName);
            property.objectReferenceValue = value;
            m_SerializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(m_Ability);
            DeleteIfUnreferencedPrivateEffect(previous);
            rebuild?.Invoke();
            ScheduleSaveAssets();
        }

        private void DeleteIfUnreferencedPrivateEffect(
            GameplayEffectConfig effect)
        {
            if (GameplayEffectSubAssetUtility.IsEmbeddedIn(effect, m_Ability) &&
                !GameplayEffectSubAssetUtility.IsReferenced(
                    m_SerializedObject,
                    effect))
            {
                GameplayEffectSubAssetUtility.DestroyEmbedded(effect);
            }
        }

        private void OpenEffect(GameplayEffectConfig effect)
        {
            if (effect == null)
            {
                return;
            }

            if (m_OnOpenEffect != null)
            {
                m_OnOpenEffect(effect);
                return;
            }

            Selection.activeObject = effect;
            EditorGUIUtility.PingObject(effect);
        }

        private VisualElement CreateDirectChildFields(
            SerializedProperty parent)
        {
            var content = new VisualElement();
            content.AddToClassList("gas-property-group");

            SerializedProperty iterator = parent.Copy();
            SerializedProperty end = iterator.GetEndProperty();
            bool hasChild = iterator.NextVisible(true);
            while (hasChild &&
                   !SerializedProperty.EqualContents(iterator, end))
            {
                if (iterator.depth == parent.depth + 1)
                {
                    content.Add(new PropertyField(iterator.Copy()));
                }

                hasChild = iterator.NextVisible(false);
            }

            return content;
        }

        private void SetActivationTargetType(Type type)
        {
            m_SerializedObject.Update();
            object currentTargetConfig = m_SerializedObject
                .FindProperty(ActivationTargetPath)
                .managedReferenceValue;
            if (currentTargetConfig != null &&
                currentTargetConfig.GetType() == type)
            {
                return;
            }

            SetManagedReference(
                ActivationTargetPath,
                ManagedReferenceTypeMenu.Create(type),
                "Change Ability Activation Target");
            RebuildActivationTarget();
        }

        private void AddFeature(Type type)
        {
            Undo.RecordObject(m_Ability, "Add Ability Feature");
            m_SerializedObject.Update();
            SerializedProperty features =
                m_SerializedObject.FindProperty(FeaturesPath);
            int index = features.arraySize;
            features.InsertArrayElementAtIndex(index);
            SerializedProperty feature = features.GetArrayElementAtIndex(index);
            feature.managedReferenceValue = ManagedReferenceTypeMenu.Create(type);
            m_SerializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(m_Ability);
            RebuildFeatureItems(index);
            ScheduleSaveAssets();
        }

        private void RemoveSelectedFeature()
        {
            Undo.RecordObject(m_Ability, "Delete Ability Feature");
            m_SerializedObject.Update();
            SerializedProperty features =
                m_SerializedObject.FindProperty(FeaturesPath);
            int oldSize = features.arraySize;
            features.DeleteArrayElementAtIndex(m_SelectedFeatureIndex);
            if (features.arraySize == oldSize)
            {
                features.DeleteArrayElementAtIndex(m_SelectedFeatureIndex);
            }

            m_SerializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(m_Ability);
            RebuildFeatureItems(Mathf.Min(
                m_SelectedFeatureIndex,
                features.arraySize - 1));
            ScheduleSaveAssets();
        }

        private void DuplicateSelectedFeature()
        {
            m_SerializedObject.Update();
            SerializedProperty features =
                m_SerializedObject.FindProperty(FeaturesPath);
            SerializedProperty source = features.GetArrayElementAtIndex(
                m_SelectedFeatureIndex);
            object clone = ManagedReferenceTypeMenu.Clone(
                source.managedReferenceValue);

            Undo.RecordObject(m_Ability, "Duplicate Ability Feature");
            int newIndex = m_SelectedFeatureIndex + 1;
            features.InsertArrayElementAtIndex(newIndex);
            SerializedProperty duplicate =
                features.GetArrayElementAtIndex(newIndex);
            duplicate.managedReferenceValue = clone;
            m_SerializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(m_Ability);
            RebuildFeatureItems(newIndex);
            ScheduleSaveAssets();
        }

        private static void ScheduleSaveAssets()
        {
            if (s_SaveAssetsScheduled)
            {
                return;
            }

            s_SaveAssetsScheduled = true;
            EditorApplication.delayCall += SaveScheduledAssets;
        }

        private static void SaveScheduledAssets()
        {
            s_SaveAssetsScheduled = false;
            AssetDatabase.SaveAssets();
        }

        private void OnFeatureMoved(int previousIndex, int newIndex)
        {
            Undo.RecordObject(m_Ability, "Reorder Ability Features");
            m_SerializedObject.Update();
            SerializedProperty features =
                m_SerializedObject.FindProperty(FeaturesPath);
            features.MoveArrayElement(previousIndex, newIndex);
            m_SerializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(m_Ability);
            RebuildFeatureItems(newIndex);
        }

        private void SetManagedReference(
            string path,
            object value,
            string undoName)
        {
            Undo.RecordObject(m_Ability, undoName);
            m_SerializedObject.Update();
            m_SerializedObject.FindProperty(path).managedReferenceValue = value;
            m_SerializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(m_Ability);
        }

        private void OnUndoRedo()
        {
            m_SerializedObject.Update();
            RefreshIdValidation();
            RebuildActivationTarget();
            RebuildEffectCard(
                m_CostEffectCard,
                "Cost Effect",
                CostEffectPath);
            RebuildEffectCard(
                m_CooldownEffectCard,
                "Cooldown Effect",
                CooldownEffectPath);
            RebuildFeatureItems(m_SelectedFeatureIndex);
            m_OnDisplayNameChanged?.Invoke();
        }

        private void RefreshIdValidation()
        {
            if (m_Ability == null ||
                m_IdValidation == null ||
                m_IdField == null)
            {
                return;
            }

            m_SerializedObject.UpdateIfRequiredOrScript();
            long abilityId = m_SerializedObject.FindProperty(IdPath).longValue;
            var duplicates = new List<string>();
            string[] guids = AssetDatabase.FindAssets("t:AbilityConfig");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                AbilityConfig other =
                    AssetDatabase.LoadAssetAtPath<AbilityConfig>(path);
                if (other != null &&
                    other != m_Ability &&
                    other.Id == abilityId)
                {
                    duplicates.Add(other.name);
                }
            }

            bool isDuplicate = duplicates.Count > 0;
            m_IdField.EnableInClassList(
                "gas-field--error",
                isDuplicate);
            m_IdValidation.style.display = isDuplicate
                ? DisplayStyle.Flex
                : DisplayStyle.None;
            if (isDuplicate)
            {
                m_IdValidation.text =
                    $"Ability Id {abilityId} is already used by: " +
                    string.Join(", ", duplicates);
            }
        }

        private static string GetFeatureDisplayName(
            SerializedProperty feature)
        {
            const string featureSuffix = " Feature";
            string displayName =
                ManagedReferenceTypeMenu.GetDisplayName(feature);
            return displayName.EndsWith(
                featureSuffix,
                StringComparison.Ordinal)
                ? displayName.Substring(
                    0,
                    displayName.Length - featureSuffix.Length)
                : displayName;
        }

        private static VisualElement CreateSection(
            string title,
            string description)
        {
            var section = new VisualElement();
            section.AddToClassList("gas-ability-section");

            string headingText = string.IsNullOrWhiteSpace(description)
                ? title
                : $"{title} ({description})";
            var heading = new Label(headingText);
            heading.AddToClassList("gas-section-title");
            section.Add(heading);
            return section;
        }
    }
}
