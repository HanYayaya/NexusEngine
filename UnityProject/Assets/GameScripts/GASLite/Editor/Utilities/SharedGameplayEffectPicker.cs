using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameLogic.Combat.GAS.Editor
{
    internal sealed class SharedGameplayEffectPicker : EditorWindow
    {
        private sealed class Option
        {
            internal GameplayEffectConfig Effect;
            internal string DisplayName;
            internal string AssetPath;
            internal string Folder;
        }

        private const string StyleSheetPath =
            "Assets/GameScripts/GASLite/Editor/Window/GASLiteEditorWindow.uss";

        private readonly List<Option> m_AllOptions = new List<Option>();
        private readonly List<Option> m_FilteredOptions = new List<Option>();

        private Action<GameplayEffectConfig> m_OnSelected;
        private GameplayEffectConfig m_Current;
        private ListView m_List;
        private Label m_EmptyState;
        private Button m_SelectButton;

        internal static void Show(
            VisualElement anchor,
            GameplayEffectConfig current,
            Action<GameplayEffectConfig> onSelected)
        {
            if (anchor == null)
            {
                throw new ArgumentNullException(nameof(anchor));
            }

            var picker = CreateInstance<SharedGameplayEffectPicker>();
            picker.titleContent = new GUIContent("Select Shared Gameplay Effect");
            picker.Initialize(current, onSelected);
            Vector2 screenPosition = GUIUtility.GUIToScreenPoint(
                anchor.worldBound.position);
            var anchorRect = new Rect(screenPosition, anchor.worldBound.size);
            picker.ShowAsDropDown(anchorRect, new Vector2(430f, 440f));
        }

        public void CreateGUI()
        {
            rootVisualElement.AddToClassList("gas-type-picker");
            StyleSheet styleSheet =
                AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleSheetPath);
            if (styleSheet != null)
            {
                rootVisualElement.styleSheets.Add(styleSheet);
            }

            var title = new Label("Select Shared Gameplay Effect");
            title.AddToClassList("gas-type-picker-title");
            rootVisualElement.Add(title);

            var search = new ToolbarSearchField
            {
                tooltip = "Search by name or asset path",
            };
            search.AddToClassList("gas-type-picker-search");
            search.RegisterValueChangedCallback(evt => RefreshFilter(evt.newValue));
            rootVisualElement.Add(search);

            var listHost = new VisualElement();
            listHost.AddToClassList("gas-type-picker-list-host");
            m_List = new ListView
            {
                itemsSource = m_FilteredOptions,
                fixedItemHeight = 50f,
                selectionType = SelectionType.Single,
                showBorder = false,
                showAlternatingRowBackgrounds = AlternatingRowBackground.None,
                makeItem = CreateOptionItem,
                bindItem = BindOptionItem,
            };
            m_List.AddToClassList("gas-type-picker-list");
            m_List.selectionChanged += OnSelectionChanged;
            m_List.itemsChosen += OnItemsChosen;
            listHost.Add(m_List);

            m_EmptyState = new Label("No shared GameplayEffectConfig assets found.");
            m_EmptyState.AddToClassList("gas-type-picker-empty-state");
            listHost.Add(m_EmptyState);
            rootVisualElement.Add(listHost);

            var footer = new VisualElement();
            footer.AddToClassList("gas-type-picker-footer");
            var cancel = new Button(Close) { text = "Cancel" };
            cancel.AddToClassList("gas-type-picker-action");
            footer.Add(cancel);
            m_SelectButton = new Button(SelectCurrent) { text = "Select" };
            m_SelectButton.AddToClassList("gas-type-picker-action");
            m_SelectButton.SetEnabled(false);
            footer.Add(m_SelectButton);
            rootVisualElement.Add(footer);

            RefreshFilter(string.Empty);
            rootVisualElement.schedule.Execute(() => search.Focus());
        }

        private void Initialize(
            GameplayEffectConfig current,
            Action<GameplayEffectConfig> onSelected)
        {
            m_Current = current;
            m_OnSelected = onSelected;
            string[] guids = AssetDatabase.FindAssets("t:GameplayEffectConfig");
            var loaded = new HashSet<int>();
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                GameplayEffectConfig effect =
                    AssetDatabase.LoadAssetAtPath<GameplayEffectConfig>(path);
                if (effect == null ||
                    !AssetDatabase.IsMainAsset(effect) ||
                    !loaded.Add(effect.GetInstanceID()))
                {
                    continue;
                }

                m_AllOptions.Add(new Option
                {
                    Effect = effect,
                    DisplayName = string.IsNullOrWhiteSpace(effect.DebugName)
                        ? effect.name
                        : effect.DebugName,
                    AssetPath = path,
                    Folder = Path.GetDirectoryName(path)?.Replace('\\', '/'),
                });
            }

            m_AllOptions.Sort((left, right) => string.Compare(
                left.DisplayName,
                right.DisplayName,
                StringComparison.OrdinalIgnoreCase));
        }

        private static VisualElement CreateOptionItem()
        {
            var option = new VisualElement();
            option.AddToClassList("gas-type-picker-option");

            var folder = new Label { name = "folder" };
            folder.AddToClassList("gas-type-picker-option-category");
            option.Add(folder);

            var nameRow = new VisualElement();
            nameRow.AddToClassList("gas-type-picker-option-name-row");
            var name = new Label { name = "name" };
            name.AddToClassList("gas-type-picker-option-name");
            nameRow.Add(name);
            var current = new Label("Current") { name = "current" };
            current.AddToClassList("gas-type-picker-current-badge");
            nameRow.Add(current);
            option.Add(nameRow);
            return option;
        }

        private void BindOptionItem(VisualElement element, int index)
        {
            Option option = m_FilteredOptions[index];
            element.Q<Label>("folder").text = option.Folder;
            element.Q<Label>("name").text = option.DisplayName;
            element.Q<Label>("current").style.display =
                option.Effect == m_Current
                    ? DisplayStyle.Flex
                    : DisplayStyle.None;
            element.tooltip = option.AssetPath;
        }

        private void RefreshFilter(string filter)
        {
            m_FilteredOptions.Clear();
            for (int i = 0; i < m_AllOptions.Count; i++)
            {
                Option option = m_AllOptions[i];
                if (string.IsNullOrWhiteSpace(filter) ||
                    option.DisplayName.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    option.AssetPath.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    m_FilteredOptions.Add(option);
                }
            }

            if (m_List == null)
            {
                return;
            }

            m_List.Rebuild();
            m_List.ClearSelection();
            m_EmptyState.style.display = m_FilteredOptions.Count == 0
                ? DisplayStyle.Flex
                : DisplayStyle.None;
            m_SelectButton.SetEnabled(false);
        }

        private void OnSelectionChanged(IEnumerable selection)
        {
            foreach (object item in selection)
            {
                m_SelectButton.SetEnabled(item is Option);
                return;
            }

            m_SelectButton.SetEnabled(false);
        }

        private void OnItemsChosen(IEnumerable selection)
        {
            foreach (object item in selection)
            {
                if (item is Option option)
                {
                    Select(option);
                    return;
                }
            }
        }

        private void SelectCurrent()
        {
            if (m_List?.selectedItem is Option option)
            {
                Select(option);
            }
        }

        private void Select(Option option)
        {
            Close();
            m_OnSelected?.Invoke(option.Effect);
        }
    }
}
