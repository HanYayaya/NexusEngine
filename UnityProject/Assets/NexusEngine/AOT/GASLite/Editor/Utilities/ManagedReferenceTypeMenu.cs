using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameLogic.Combat.GAS.Editor
{
    internal static class ManagedReferenceTypeMenu
    {
        private sealed class TypeOption
        {
            internal Type Type;
            internal string Category;
            internal string Name;
            internal string Description;
            internal string SearchText;
        }

        private sealed class TypePickerWindow : EditorWindow
        {
            private List<TypeOption> m_AllOptions;
            private readonly List<TypeOption> m_FilteredOptions =
                new List<TypeOption>();
            private Action<Type> m_OnSelected;
            private Type m_BaseType;
            private Type m_CurrentType;
            private string m_ActionLabel;

            private ToolbarSearchField m_Search;
            private ListView m_List;
            private Label m_EmptyState;
            private Button m_ActionButton;

            internal void Initialize(
                Type baseType,
                List<TypeOption> options,
                Action<Type> onSelected,
                Type currentType,
                string actionLabel)
            {
                m_BaseType = baseType;
                m_AllOptions = options;
                m_OnSelected = onSelected;
                m_CurrentType = currentType;
                m_ActionLabel = string.IsNullOrWhiteSpace(actionLabel)
                    ? "Select"
                    : actionLabel;
            }

            private void CreateGUI()
            {
                if (m_AllOptions == null || m_BaseType == null)
                {
                    return;
                }

                VisualElement root = rootVisualElement;
                root.Clear();
                root.focusable = true;
                root.AddToClassList("gas-type-picker");
                StyleSheet styleSheet = AssetDatabase.LoadAssetAtPath<
                    StyleSheet>(StyleSheetPath);
                if (styleSheet != null)
                {
                    root.styleSheets.Add(styleSheet);
                }

                var title = new Label(
                    $"Select {GetPickerItemName(m_BaseType)}");
                title.AddToClassList("gas-type-picker-title");
                root.Add(title);

                m_Search = new ToolbarSearchField
                {
                    tooltip = "Search by name, category, type, or description",
                };
                m_Search.AddToClassList("gas-type-picker-search");
                m_Search.RegisterValueChangedCallback(evt =>
                    ApplyFilter(evt.newValue));
                root.Add(m_Search);

                var listHost = new VisualElement();
                listHost.AddToClassList("gas-type-picker-list-host");

                m_List = new ListView
                {
                    itemsSource = m_FilteredOptions,
                    fixedItemHeight = 62f,
                    selectionType = SelectionType.Single,
                    showBorder = false,
                    showAlternatingRowBackgrounds =
                        AlternatingRowBackground.None,
                    makeItem = CreateOptionRow,
                    bindItem = BindOptionRow,
                };
                m_List.AddToClassList("gas-type-picker-list");
                m_List.selectionChanged += OnSelectionChanged;
                m_List.itemsChosen += OnItemsChosen;
                listHost.Add(m_List);

                m_EmptyState = new Label("No matching types");
                m_EmptyState.AddToClassList(
                    "gas-type-picker-empty-state");
                listHost.Add(m_EmptyState);
                root.Add(listHost);

                var footer = new VisualElement();
                footer.AddToClassList("gas-type-picker-footer");

                m_ActionButton = new Button(ChooseSelected)
                {
                    text = m_ActionLabel,
                };
                m_ActionButton.AddToClassList(
                    "gas-type-picker-action");
                footer.Add(m_ActionButton);
                root.Add(footer);

                root.RegisterCallback<KeyDownEvent>(
                    OnKeyDown,
                    TrickleDown.TrickleDown);
                ApplyFilter(string.Empty);
                m_Search.schedule.Execute(() => m_Search.Focus());
            }

            private static VisualElement CreateOptionRow()
            {
                var row = new VisualElement();
                row.AddToClassList("gas-type-picker-option");

                var category = new Label
                {
                    name = "category",
                    pickingMode = PickingMode.Ignore,
                };
                category.AddToClassList(
                    "gas-type-picker-option-category");
                row.Add(category);

                var nameRow = new VisualElement();
                nameRow.AddToClassList(
                    "gas-type-picker-option-name-row");

                var name = new Label
                {
                    name = "name",
                    pickingMode = PickingMode.Ignore,
                };
                name.AddToClassList("gas-type-picker-option-name");
                nameRow.Add(name);

                var current = new Label("Current")
                {
                    name = "current",
                    pickingMode = PickingMode.Ignore,
                };
                current.AddToClassList(
                    "gas-type-picker-current-badge");
                nameRow.Add(current);
                row.Add(nameRow);

                var description = new Label
                {
                    name = "description",
                    pickingMode = PickingMode.Ignore,
                };
                description.AddToClassList(
                    "gas-type-picker-option-description");
                row.Add(description);
                return row;
            }

            private void BindOptionRow(VisualElement element, int index)
            {
                TypeOption option = m_FilteredOptions[index];
                element.userData = option;
                element.Q<Label>("category").text = option.Category;
                element.Q<Label>("name").text = option.Name;
                element.Q<Label>("description").text = option.Description;
                element.Q<Label>("current").style.display =
                    option.Type == m_CurrentType
                        ? DisplayStyle.Flex
                        : DisplayStyle.None;

                bool startsCategory = index == 0 ||
                    !string.Equals(
                        m_FilteredOptions[index - 1].Category,
                        option.Category,
                        StringComparison.Ordinal);
                element.EnableInClassList(
                    "gas-type-picker-option--category-start",
                    startsCategory);
                element.tooltip = option.Type.FullName;
            }

            private void ApplyFilter(string filter)
            {
                m_FilteredOptions.Clear();
                string[] tokens = string.IsNullOrWhiteSpace(filter)
                    ? Array.Empty<string>()
                    : filter.Split(
                        new[] { ' ' },
                        StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < m_AllOptions.Count; i++)
                {
                    TypeOption option = m_AllOptions[i];
                    bool matches = true;
                    for (int tokenIndex = 0;
                         tokenIndex < tokens.Length;
                         tokenIndex++)
                    {
                        if (option.SearchText.IndexOf(
                                tokens[tokenIndex],
                                StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            matches = false;
                            break;
                        }
                    }

                    if (matches)
                    {
                        m_FilteredOptions.Add(option);
                    }
                }

                m_List?.Rebuild();
                bool hasOptions = m_FilteredOptions.Count > 0;
                if (m_List != null)
                {
                    m_List.style.display = hasOptions
                        ? DisplayStyle.Flex
                        : DisplayStyle.None;
                }

                if (m_EmptyState != null)
                {
                    m_EmptyState.style.display = hasOptions
                        ? DisplayStyle.None
                        : DisplayStyle.Flex;
                }

                if (!hasOptions)
                {
                    UpdateSelection(null);
                    return;
                }

                int selectedIndex = m_FilteredOptions.FindIndex(
                    option => option.Type == m_CurrentType);
                m_List.SetSelection(selectedIndex >= 0
                    ? selectedIndex
                    : 0);
            }

            private void OnSelectionChanged(
                System.Collections.IEnumerable selection)
            {
                foreach (object item in selection)
                {
                    UpdateSelection(item as TypeOption);
                    return;
                }

                UpdateSelection(null);
            }

            private void OnItemsChosen(
                System.Collections.IEnumerable selection)
            {
                foreach (object item in selection)
                {
                    Choose(item as TypeOption);
                    return;
                }
            }

            private void UpdateSelection(TypeOption option)
            {
                if (m_ActionButton == null)
                {
                    return;
                }

                bool isCurrent = option != null &&
                                 option.Type == m_CurrentType;
                m_ActionButton.text = isCurrent
                    ? "Current"
                    : m_ActionLabel;
                m_ActionButton.SetEnabled(option != null && !isCurrent);
            }

            private void OnKeyDown(KeyDownEvent evt)
            {
                switch (evt.keyCode)
                {
                    case KeyCode.DownArrow:
                        MoveSelection(1);
                        evt.StopPropagation();
                        break;
                    case KeyCode.UpArrow:
                        MoveSelection(-1);
                        evt.StopPropagation();
                        break;
                    case KeyCode.Return:
                    case KeyCode.KeypadEnter:
                        ChooseSelected();
                        evt.StopPropagation();
                        break;
                    case KeyCode.Escape:
                        Close();
                        evt.StopPropagation();
                        break;
                }
            }

            private void MoveSelection(int delta)
            {
                if (m_FilteredOptions.Count == 0)
                {
                    return;
                }

                int currentIndex = m_List.selectedIndex;
                int nextIndex = Mathf.Clamp(
                    currentIndex < 0 ? 0 : currentIndex + delta,
                    0,
                    m_FilteredOptions.Count - 1);
                m_List.SetSelection(nextIndex);
                m_List.ScrollToItem(nextIndex);
            }

            private void ChooseSelected()
            {
                int index = m_List.selectedIndex;
                if (index < 0 || index >= m_FilteredOptions.Count)
                {
                    return;
                }

                Choose(m_FilteredOptions[index]);
            }

            private void Choose(TypeOption option)
            {
                if (option == null || option.Type == m_CurrentType)
                {
                    return;
                }

                Close();
                m_OnSelected?.Invoke(option.Type);
            }
        }

        private const string StyleSheetPath =
            "Assets/GameScripts/GASLite/Editor/Window/GASLiteEditorWindow.uss";

        private static readonly Dictionary<Type, List<TypeOption>>
            TypeOptionsByBaseType =
                new Dictionary<Type, List<TypeOption>>();

        internal static object Create(Type type)
        {
            return Activator.CreateInstance(type, true);
        }

        private static string GetPickerItemName(Type baseType)
        {
            if (baseType == typeof(AbilityFeatureConfig))
            {
                return "Feature";
            }

            if (baseType == typeof(AbilityActivationTargetConfig))
            {
                return "Activation Target";
            }

            return ObjectNames.NicifyVariableName(baseType.Name);
        }

        internal static object Clone(object source)
        {
            if (source == null)
            {
                return null;
            }

            object clone = Create(source.GetType());
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(source), clone);
            return clone;
        }

        internal static string GetDisplayName(Type type)
        {
            const string configSuffix = "Config";
            string name = type.Name;
            if (name.EndsWith(configSuffix, StringComparison.Ordinal))
            {
                name = name.Substring(0, name.Length - configSuffix.Length);
            }

            return ObjectNames.NicifyVariableName(name);
        }

        internal static string GetDisplayName(SerializedProperty property)
        {
            object value = property.managedReferenceValue;
            return value == null
                ? "None"
                : GetDisplayName(value.GetType());
        }

        internal static List<Type> GetSelectableTypes<T>()
        {
            List<TypeOption> options = GetOptions(typeof(T));
            var types = new List<Type>(options.Count);
            foreach (TypeOption option in options)
            {
                types.Add(option.Type);
            }

            return types;
        }

        internal static string GetMenuDisplayName(Type type)
        {
            return type == null ? "None" : CreateOption(type).Name;
        }

        internal static void Show<T>(
            VisualElement anchor,
            Action<Type> onSelected,
            Type currentType = null,
            string actionLabel = "Select")
        {
            if (anchor == null)
            {
                throw new ArgumentNullException(nameof(anchor));
            }

            var picker = ScriptableObject.CreateInstance<TypePickerWindow>();
            picker.titleContent = new GUIContent("Select Type");
            picker.Initialize(
                typeof(T),
                GetOptions(typeof(T)),
                onSelected,
                currentType,
                actionLabel);
            Vector2 screenPosition = GUIUtility.GUIToScreenPoint(
                anchor.worldBound.position);
            var anchorRect = new Rect(
                screenPosition,
                anchor.worldBound.size);
            picker.ShowAsDropDown(anchorRect, new Vector2(430f, 440f));
        }

        private static List<TypeOption> GetOptions(Type baseType)
        {
            if (TypeOptionsByBaseType.TryGetValue(
                    baseType,
                    out List<TypeOption> cached))
            {
                return cached;
            }

            var options = new List<TypeOption>();
            foreach (Type type in TypeCache.GetTypesDerivedFrom(baseType))
            {
                if (type.IsAbstract ||
                    type.IsGenericType ||
                    !type.IsDefined(typeof(SerializableAttribute), false))
                {
                    continue;
                }

                options.Add(CreateOption(type));
            }

            options.Sort((left, right) =>
            {
                int categoryComparison = string.Compare(
                    left.Category,
                    right.Category,
                    StringComparison.OrdinalIgnoreCase);
                return categoryComparison != 0
                    ? categoryComparison
                    : string.Compare(
                        left.Name,
                        right.Name,
                        StringComparison.OrdinalIgnoreCase);
            });
            TypeOptionsByBaseType.Add(baseType, options);
            return options;
        }

        private static TypeOption CreateOption(Type type)
        {
            AbilityConfigMenuAttribute menu =
                type.GetCustomAttribute<AbilityConfigMenuAttribute>();
            string menuPath = menu?.Path?.Replace('\\', '/').Trim('/');
            string name = GetDisplayName(type);
            string category = "Other";
            if (!string.IsNullOrWhiteSpace(menuPath))
            {
                int separatorIndex = menuPath.LastIndexOf('/');
                if (separatorIndex >= 0)
                {
                    category = menuPath
                        .Substring(0, separatorIndex)
                        .Replace("/", " / ");
                    name = menuPath.Substring(separatorIndex + 1);
                }
                else
                {
                    name = menuPath;
                }
            }

            string description = string.IsNullOrWhiteSpace(
                menu?.Description)
                ? type.FullName
                : menu.Description;
            return new TypeOption
            {
                Type = type,
                Category = category,
                Name = name,
                Description = description,
                SearchText = string.Join(
                    " ",
                    category,
                    name,
                    description,
                    type.FullName),
            };
        }
    }
}
