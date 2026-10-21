using System;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameLogic.Combat.GAS.Editor
{
    internal sealed class GameplayTagField : VisualElement
    {
        private readonly Button m_Button;
        private long m_Value;

        internal event Action<long> ValueChanged;

        internal GameplayTagField()
        {
            AddToClassList("gas-tag-picker-field");
            m_Button = new Button(OpenPicker);
            m_Button.AddToClassList("gas-tag-picker-button");
            Add(m_Button);
            var arrow = new Label("▾") { pickingMode = PickingMode.Ignore };
            arrow.AddToClassList("gas-tag-picker-arrow");
            Add(arrow);
            RefreshDisplay();
        }

        internal void SetValueWithoutNotify(long value)
        {
            m_Value = value;
            RefreshDisplay();
        }

        private void OpenPicker()
        {
            GameplayTagPicker.Show(m_Button, m_Value, value =>
            {
                if (m_Value == value)
                {
                    return;
                }

                m_Value = value;
                RefreshDisplay();
                ValueChanged?.Invoke(value);
            });
        }

        private void RefreshDisplay()
        {
            string path = GameplayTagPicker.GetDisplayPath(m_Value);
            m_Button.text = path;
            m_Button.tooltip = path;
        }
    }

    internal sealed class GameplayTagPicker : EditorWindow
    {
        private sealed class TagOption
        {
            internal int TreeId;
            internal long Id;
            internal long ParentId;
            internal string Name;
            internal string Path;
        }

        private const string StyleSheetPath =
            "Assets/GameScripts/GASLite/Editor/Window/GASLiteEditorWindow.uss";

        private readonly List<TagOption> m_Options = new List<TagOption>();
        private readonly Dictionary<long, TagOption> m_OptionsById = new Dictionary<long, TagOption>();
        private readonly Dictionary<long, List<TagOption>> m_Children = new Dictionary<long, List<TagOption>>();

        private Action<long> m_OnSelected;
        private long m_CurrentId;
        private TagOption m_Selected;
        private ToolbarSearchField m_Search;
        private TreeView m_Tree;
        private Label m_EmptyState;
        private Button m_SelectButton;

        internal static void Show(VisualElement anchor, long currentId, Action<long> onSelected)
        {
            if (anchor == null)
            {
                throw new ArgumentNullException(nameof(anchor));
            }

            var picker = CreateInstance<GameplayTagPicker>();
            picker.titleContent = new GUIContent("Select Gameplay Tag");
            picker.Initialize(currentId, onSelected);
            Vector2 screenPosition = GUIUtility.GUIToScreenPoint(anchor.worldBound.position);
            picker.ShowAsDropDown(new Rect(screenPosition, anchor.worldBound.size), new Vector2(430f, 440f));
        }

        internal static string GetDisplayPath(long id)
        {
            if (id == 0)
            {
                return "Select Tag";
            }

            GameplayTagConfig config = GASLiteEditorSettings.instance.GameplayTagConfig;
            if (config == null)
            {
                return $"Missing Tag #{id}";
            }

            IReadOnlyList<GameplayTagNode> nodes = config.Tags;
            var byId = new Dictionary<long, GameplayTagNode>();
            GameplayTagNode selected = null;
            for (int i = 0; i < nodes.Count; i++)
            {
                GameplayTagNode node = nodes[i];
                if (node == null || byId.ContainsKey(node.Tag.Id))
                {
                    continue;
                }

                byId.Add(node.Tag.Id, node);
                if (node.Tag.Id == id)
                {
                    selected = node;
                }
            }

            return selected == null ? $"Missing Tag #{id}" : BuildPath(selected, byId);
        }

        public void CreateGUI()
        {
            VisualElement root = rootVisualElement;
            root.AddToClassList("gas-type-picker");
            root.AddToClassList("gas-gameplay-tag-picker");
            StyleSheet styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleSheetPath);
            if (styleSheet != null)
            {
                root.styleSheets.Add(styleSheet);
            }

            var title = new Label("Select Gameplay Tag");
            title.AddToClassList("gas-type-picker-title");
            root.Add(title);

            m_Search = new ToolbarSearchField { tooltip = "Search by Tag name or path" };
            m_Search.AddToClassList("gas-type-picker-search");
            m_Search.RegisterValueChangedCallback(evt => RebuildTree(evt.newValue));
            root.Add(m_Search);

            var listHost = new VisualElement();
            listHost.AddToClassList("gas-type-picker-list-host");
            m_Tree = new TreeView
            {
                fixedItemHeight = 28f,
                selectionType = SelectionType.Single,
                showBorder = false,
                showAlternatingRowBackgrounds = AlternatingRowBackground.None,
                makeItem = CreateTreeItem,
                bindItem = BindTreeItem,
            };
            m_Tree.AddToClassList("gas-type-picker-list");
            m_Tree.AddToClassList("gas-gameplay-tag-picker-tree");
            m_Tree.selectionChanged += OnSelectionChanged;
            m_Tree.itemsChosen += OnItemsChosen;
            listHost.Add(m_Tree);

            m_EmptyState = new Label();
            m_EmptyState.AddToClassList("gas-type-picker-empty-state");
            listHost.Add(m_EmptyState);
            root.Add(listHost);

            var footer = new VisualElement();
            footer.AddToClassList("gas-type-picker-footer");
            var clear = new Button(() => Select(0)) { text = "Clear" };
            clear.AddToClassList("gas-type-picker-action");
            clear.SetEnabled(m_CurrentId != 0);
            footer.Add(clear);
            var cancel = new Button(Close) { text = "Cancel" };
            cancel.AddToClassList("gas-type-picker-action");
            footer.Add(cancel);
            m_SelectButton = new Button(SelectCurrent) { text = "Select" };
            m_SelectButton.AddToClassList("gas-type-picker-action");
            footer.Add(m_SelectButton);
            root.Add(footer);

            root.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            RebuildTree(string.Empty);
            m_Search.schedule.Execute(() => m_Search.Focus());
        }

        private void Initialize(long currentId, Action<long> onSelected)
        {
            m_CurrentId = currentId;
            m_OnSelected = onSelected;
            GameplayTagConfig config = GASLiteEditorSettings.instance.GameplayTagConfig;
            if (config == null)
            {
                return;
            }

            IReadOnlyList<GameplayTagNode> configured = config.Tags;
            var nodesById = new Dictionary<long, GameplayTagNode>();
            for (int i = 0; i < configured.Count; i++)
            {
                GameplayTagNode node = configured[i];
                if (node != null && !nodesById.ContainsKey(node.Tag.Id))
                {
                    nodesById.Add(node.Tag.Id, node);
                }
            }

            int treeId = 1;
            foreach (KeyValuePair<long, GameplayTagNode> pair in nodesById)
            {
                GameplayTagNode node = pair.Value;
                var option = new TagOption
                {
                    TreeId = treeId++,
                    Id = node.Tag.Id,
                    ParentId = node.Parent.Id,
                    Name = node.Name,
                    Path = BuildPath(node, nodesById),
                };
                m_Options.Add(option);
                m_OptionsById.Add(option.Id, option);
            }

            for (int i = 0; i < m_Options.Count; i++)
            {
                TagOption option = m_Options[i];
                if (option.ParentId == 0 || !m_OptionsById.ContainsKey(option.ParentId) || HasCycle(option))
                {
                    continue;
                }

                if (!m_Children.TryGetValue(option.ParentId, out List<TagOption> children))
                {
                    children = new List<TagOption>();
                    m_Children.Add(option.ParentId, children);
                }
                children.Add(option);
            }

            m_Options.Sort(CompareOptions);
            foreach (List<TagOption> children in m_Children.Values)
            {
                children.Sort(CompareOptions);
            }
            m_OptionsById.TryGetValue(currentId, out m_Selected);
        }

        private void RebuildTree(string filter)
        {
            if (m_Tree == null)
            {
                return;
            }

            HashSet<long> included = BuildFilteredSet(filter);
            var items = new List<TreeViewItemData<TagOption>>();
            for (int i = 0; i < m_Options.Count; i++)
            {
                TagOption option = m_Options[i];
                bool isRoot = option.ParentId == 0 || !m_OptionsById.ContainsKey(option.ParentId) || HasCycle(option);
                if (isRoot && included.Contains(option.Id))
                {
                    items.Add(BuildTreeItem(option, included));
                }
            }

            m_Tree.SetRootItems(items);
            m_Tree.Rebuild();
            if (!string.IsNullOrWhiteSpace(filter))
            {
                m_Tree.ExpandAll();
            }
            if (m_Selected != null && included.Contains(m_Selected.Id))
            {
                ExpandAncestors(m_Selected);
                m_Tree.SetSelectionById(m_Selected.TreeId);
            }

            bool hasItems = items.Count > 0;
            m_Tree.style.display = hasItems ? DisplayStyle.Flex : DisplayStyle.None;
            GameplayTagConfig config = GASLiteEditorSettings.instance.GameplayTagConfig;
            m_EmptyState.text = config == null
                ? "No GameplayTagConfig is selected in GASLite Settings."
                : m_Options.Count == 0
                    ? "No Gameplay Tags have been created."
                    : "No Gameplay Tags match the current search.";
            m_EmptyState.style.display = hasItems ? DisplayStyle.None : DisplayStyle.Flex;
            UpdateSelectButton();
        }

        private void ExpandAncestors(TagOption option)
        {
            var ancestors = new List<TagOption>();
            var visited = new HashSet<long> { option.Id };
            long parentId = option.ParentId;
            while (parentId != 0 && m_OptionsById.TryGetValue(parentId, out TagOption parent) && visited.Add(parentId))
            {
                ancestors.Add(parent);
                parentId = parent.ParentId;
            }

            for (int i = ancestors.Count - 1; i >= 0; i--)
            {
                m_Tree.ExpandItem(ancestors[i].TreeId);
            }
        }

        private TreeViewItemData<TagOption> BuildTreeItem(TagOption option, HashSet<long> included)
        {
            var children = new List<TreeViewItemData<TagOption>>();
            if (m_Children.TryGetValue(option.Id, out List<TagOption> childOptions))
            {
                for (int i = 0; i < childOptions.Count; i++)
                {
                    if (included.Contains(childOptions[i].Id))
                    {
                        children.Add(BuildTreeItem(childOptions[i], included));
                    }
                }
            }
            return new TreeViewItemData<TagOption>(option.TreeId, option, children);
        }

        private static VisualElement CreateTreeItem()
        {
            var row = new VisualElement();
            row.AddToClassList("gas-gameplay-tag-picker-row");
            var label = new Label { name = "label", pickingMode = PickingMode.Ignore };
            label.AddToClassList("gas-gameplay-tag-picker-label");
            row.Add(label);
            var current = new Label("Current") { name = "current", pickingMode = PickingMode.Ignore };
            current.AddToClassList("gas-type-picker-current-badge");
            row.Add(current);
            return row;
        }

        private void BindTreeItem(VisualElement element, int index)
        {
            TagOption option = m_Tree.GetItemDataForIndex<TagOption>(index);
            element.Q<Label>("label").text = option.Name;
            element.Q<Label>("current").style.display = option.Id == m_CurrentId
                ? DisplayStyle.Flex
                : DisplayStyle.None;
            element.tooltip = option.Path;
        }

        private void OnSelectionChanged(IEnumerable selection)
        {
            foreach (object item in selection)
            {
                m_Selected = item as TagOption;
                UpdateSelectButton();
                return;
            }

            m_Selected = null;
            UpdateSelectButton();
        }

        private void OnItemsChosen(IEnumerable selection)
        {
            foreach (object item in selection)
            {
                if (item is TagOption option)
                {
                    Select(option.Id);
                    return;
                }
            }
        }

        private void SelectCurrent()
        {
            if (m_Selected != null)
            {
                Select(m_Selected.Id);
            }
        }

        private void Select(long id)
        {
            Close();
            if (id != m_CurrentId)
            {
                m_OnSelected?.Invoke(id);
            }
        }

        private void UpdateSelectButton()
        {
            if (m_SelectButton != null)
            {
                m_SelectButton.SetEnabled(m_Selected != null);
            }
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
            {
                SelectCurrent();
                evt.StopPropagation();
            }
            else if (evt.keyCode == KeyCode.Escape)
            {
                Close();
                evt.StopPropagation();
            }
        }

        private HashSet<long> BuildFilteredSet(string filter)
        {
            var included = new HashSet<long>();
            if (string.IsNullOrWhiteSpace(filter))
            {
                for (int i = 0; i < m_Options.Count; i++)
                {
                    included.Add(m_Options[i].Id);
                }
                return included;
            }

            for (int i = 0; i < m_Options.Count; i++)
            {
                TagOption option = m_Options[i];
                if ((option.Name?.IndexOf(filter, StringComparison.OrdinalIgnoreCase) ?? -1) < 0 &&
                    option.Path.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                var visited = new HashSet<long>();
                TagOption current = option;
                while (current != null && visited.Add(current.Id))
                {
                    included.Add(current.Id);
                    current = m_OptionsById.TryGetValue(current.ParentId, out TagOption parent) ? parent : null;
                }
            }
            return included;
        }

        private bool HasCycle(TagOption option)
        {
            var visited = new HashSet<long> { option.Id };
            long parentId = option.ParentId;
            while (parentId != 0 && m_OptionsById.TryGetValue(parentId, out TagOption parent))
            {
                if (!visited.Add(parentId))
                {
                    return true;
                }
                parentId = parent.ParentId;
            }
            return false;
        }

        private static string BuildPath(GameplayTagNode node, Dictionary<long, GameplayTagNode> byId)
        {
            var segments = new List<string> { node.Name };
            var visited = new HashSet<long> { node.Tag.Id };
            long parentId = node.Parent.Id;
            while (parentId != 0 && byId.TryGetValue(parentId, out GameplayTagNode parent) && visited.Add(parentId))
            {
                segments.Add(parent.Name);
                parentId = parent.Parent.Id;
            }
            segments.Reverse();
            return string.Join(".", segments);
        }

        private static int CompareOptions(TagOption left, TagOption right)
        {
            return string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
        }
    }
}
