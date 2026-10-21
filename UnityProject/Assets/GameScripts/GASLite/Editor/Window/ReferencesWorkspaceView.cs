using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GameLogic.Combat.GAS.Editor
{
    internal sealed class ReferencesWorkspaceView : VisualElement
    {
        private enum ResourceKind
        {
            All,
            AbilitySystem,
            Ability,
            GameplayEffect,
            Attribute,
            Tag,
        }

        private sealed class ReferenceTarget
        {
            internal string Key;
            internal string Name;
            internal string Detail;
            internal string Path;
            internal ResourceKind Kind;
            internal Object Value;
            internal Object OpenObject;
            internal long TagId;
            internal long ParentTagId;
            internal bool IsPrivateEffect;
        }

        private sealed class ReferenceEdge
        {
            internal ReferenceTarget Source;
            internal ReferenceTarget Target;
            internal string Usage;
        }

        private sealed class BrowserNode
        {
            internal string Key;
            internal string Name;
            internal string Detail;
            internal ReferenceTarget Target;
            internal readonly List<BrowserNode> Children = new List<BrowserNode>();

            internal bool IsGroup => Target == null;
        }

        private readonly Action<Object> m_OpenDocument;
        private readonly Action<long> m_OpenTag;
        private readonly List<ReferenceTarget> m_Targets = new List<ReferenceTarget>();
        private readonly List<ReferenceEdge> m_Edges = new List<ReferenceEdge>();
        private readonly Dictionary<string, ReferenceTarget> m_TargetsByKey =
            new Dictionary<string, ReferenceTarget>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> m_TreeIds =
            new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<ResourceKind, Button> m_FilterButtons =
            new Dictionary<ResourceKind, Button>();

        private readonly ToolbarSearchField m_Search;
        private readonly TreeView m_Tree;
        private readonly Label m_EmptyState;
        private readonly Label m_SelectedName;
        private readonly Label m_SelectedType;
        private readonly Label m_SelectedPath;
        private readonly Button m_OpenButton;
        private readonly Button m_PingButton;
        private readonly Button m_UsedByButton;
        private readonly Button m_UsesButton;
        private readonly Label m_ResultSummary;
        private readonly ScrollView m_Results;

        private ResourceKind m_Filter = ResourceKind.All;
        private ReferenceTarget m_Selected;
        private bool m_ShowUsedBy = true;
        private int m_NextTreeId = 1;

        internal ReferencesWorkspaceView(Action<Object> openDocument, Action<long> openTag)
        {
            m_OpenDocument = openDocument;
            m_OpenTag = openTag;
            AddToClassList("gas-reference-workspace");

            var split = new TwoPaneSplitView(0, 300f, TwoPaneSplitViewOrientation.Horizontal);
            split.AddToClassList("gas-reference-split");

            var browser = new VisualElement();
            browser.AddToClassList("gas-reference-browser");
            browser.Add(CreateFilterBar());

            m_Search = new ToolbarSearchField { tooltip = "Search GAS resources and Tags" };
            m_Search.AddToClassList("gas-reference-search");
            m_Search.RegisterValueChangedCallback(_ => RebuildTree());
            browser.Add(m_Search);

            var listHost = new VisualElement();
            listHost.AddToClassList("gas-list-host");
            m_Tree = new TreeView
            {
                fixedItemHeight = 36f,
                selectionType = SelectionType.Single,
                showBorder = false,
                showAlternatingRowBackgrounds = AlternatingRowBackground.None,
                makeItem = CreateTreeItem,
                bindItem = BindTreeItem,
            };
            m_Tree.AddToClassList("gas-resource-list");
            m_Tree.AddToClassList("gas-reference-tree");
            m_Tree.selectionChanged += OnSelectionChanged;
            m_Tree.itemsChosen += OnItemsChosen;
            listHost.Add(m_Tree);

            m_EmptyState = new Label("No matching GAS resources.");
            m_EmptyState.AddToClassList("gas-empty-state");
            listHost.Add(m_EmptyState);
            browser.Add(listHost);
            split.Add(browser);

            var details = new VisualElement();
            details.AddToClassList("gas-reference-details");
            var header = new VisualElement();
            header.AddToClassList("gas-reference-header");
            var headerText = new VisualElement();
            headerText.AddToClassList("gas-reference-header-text");
            m_SelectedName = new Label("Select a resource");
            m_SelectedName.AddToClassList("gas-reference-title");
            headerText.Add(m_SelectedName);
            m_SelectedType = new Label();
            m_SelectedType.AddToClassList("gas-reference-type");
            headerText.Add(m_SelectedType);
            m_SelectedPath = new Label();
            m_SelectedPath.AddToClassList("gas-reference-path");
            headerText.Add(m_SelectedPath);
            header.Add(headerText);

            var headerActions = new VisualElement();
            headerActions.AddToClassList("gas-reference-header-actions");
            m_OpenButton = new Button(OpenSelected) { text = "Open" };
            m_OpenButton.AddToClassList("gas-compact-button");
            headerActions.Add(m_OpenButton);
            m_PingButton = new Button(PingSelected) { text = "Ping" };
            m_PingButton.AddToClassList("gas-compact-button");
            headerActions.Add(m_PingButton);
            var refreshButton = new Button(Refresh) { text = "Refresh" };
            refreshButton.AddToClassList("gas-compact-button");
            headerActions.Add(refreshButton);
            header.Add(headerActions);
            details.Add(header);

            var resultTabs = new VisualElement();
            resultTabs.AddToClassList("gas-reference-result-tabs");
            m_UsedByButton = new Button(() => SelectDirection(true)) { text = "Used By" };
            m_UsedByButton.AddToClassList("gas-reference-result-tab");
            resultTabs.Add(m_UsedByButton);
            m_UsesButton = new Button(() => SelectDirection(false)) { text = "Uses" };
            m_UsesButton.AddToClassList("gas-reference-result-tab");
            resultTabs.Add(m_UsesButton);
            m_ResultSummary = new Label();
            m_ResultSummary.AddToClassList("gas-reference-result-summary");
            resultTabs.Add(m_ResultSummary);
            details.Add(resultTabs);

            m_Results = new ScrollView(ScrollViewMode.Vertical);
            m_Results.AddToClassList("gas-reference-results");
            details.Add(m_Results);
            split.Add(details);
            Add(split);

            Refresh();
        }

        internal void Refresh()
        {
            string selectedKey = m_Selected?.Key;
            BuildIndex();
            m_Selected = selectedKey != null && m_TargetsByKey.TryGetValue(selectedKey, out ReferenceTarget selected)
                ? selected
                : null;
            UpdateFilterButtons();
            RebuildTree();
            RenderDetails();
        }

        internal void SelectObject(Object value)
        {
            Refresh();
            SelectTarget(value == null ? null : GetObjectTarget(value));
        }

        internal void SelectTag(long tagId)
        {
            Refresh();
            SelectTarget(GetTagTarget(tagId));
        }

        private void SelectTarget(ReferenceTarget target)
        {
            if (target == null)
            {
                return;
            }
            m_Selected = target;
            m_Filter = target.Kind;
            m_Search.SetValueWithoutNotify(string.Empty);
            UpdateFilterButtons();
            RebuildTree();
            RenderDetails();
        }

        private VisualElement CreateFilterBar()
        {
            var bar = new VisualElement();
            bar.AddToClassList("gas-reference-filters");
            AddFilterButton(bar, ResourceKind.All, "All");
            AddFilterButton(bar, ResourceKind.AbilitySystem, "ASC");
            AddFilterButton(bar, ResourceKind.Ability, "Abilities");
            AddFilterButton(bar, ResourceKind.GameplayEffect, "Effects");
            AddFilterButton(bar, ResourceKind.Attribute, "Attributes");
            AddFilterButton(bar, ResourceKind.Tag, "Tags");
            return bar;
        }

        private void AddFilterButton(VisualElement bar, ResourceKind kind, string text)
        {
            var button = new Button(() => SelectFilter(kind)) { text = text };
            button.AddToClassList("gas-reference-filter");
            m_FilterButtons.Add(kind, button);
            bar.Add(button);
        }

        private void SelectFilter(ResourceKind kind)
        {
            if (m_Filter == kind)
            {
                return;
            }
            m_Filter = kind;
            UpdateFilterButtons();
            RebuildTree();
        }

        private void UpdateFilterButtons()
        {
            foreach (KeyValuePair<ResourceKind, Button> pair in m_FilterButtons)
            {
                pair.Value.EnableInClassList("gas-reference-filter--active", pair.Key == m_Filter);
            }
        }

        private VisualElement CreateTreeItem()
        {
            var row = new VisualElement();
            row.AddToClassList("gas-reference-tree-row");
            var icon = new Image
            {
                name = "icon",
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore,
            };
            icon.AddToClassList("gas-ability-tree-icon");
            row.Add(icon);
            var labels = new VisualElement { name = "labels", pickingMode = PickingMode.Ignore };
            labels.AddToClassList("gas-reference-tree-labels");
            var name = new Label { name = "name", pickingMode = PickingMode.Ignore };
            name.AddToClassList("gas-reference-tree-name");
            labels.Add(name);
            var detail = new Label { name = "detail", pickingMode = PickingMode.Ignore };
            detail.AddToClassList("gas-reference-tree-detail");
            labels.Add(detail);
            row.Add(labels);
            return row;
        }

        private void BindTreeItem(VisualElement element, int index)
        {
            BrowserNode node = m_Tree.GetItemDataForIndex<BrowserNode>(index);
            element.userData = node;
            element.EnableInClassList("gas-reference-tree-group", node.IsGroup);
            element.Q<Label>("name").text = node.Name;
            Label detail = element.Q<Label>("detail");
            detail.text = node.Detail;
            detail.style.display = string.IsNullOrEmpty(node.Detail) ? DisplayStyle.None : DisplayStyle.Flex;
            Image icon = element.Q<Image>("icon");
            icon.image = GetIcon(node);
            element.tooltip = node.Target?.Path ?? node.Name;
        }

        private static Texture GetIcon(BrowserNode node)
        {
            if (node.IsGroup)
            {
                return EditorGUIUtility.IconContent("Folder Icon").image;
            }
            if (node.Target.Value != null)
            {
                string path = AssetDatabase.GetAssetPath(node.Target.Value);
                Texture icon = AssetDatabase.GetCachedIcon(path);
                if (icon != null)
                {
                    return icon;
                }
            }
            return node.Target.Kind == ResourceKind.Tag
                ? EditorGUIUtility.IconContent("FilterByLabel").image
                : EditorGUIUtility.IconContent("ScriptableObject Icon").image;
        }

        private void OnSelectionChanged(IEnumerable selection)
        {
            foreach (object item in selection)
            {
                if (item is BrowserNode node && node.Target != null)
                {
                    m_Selected = node.Target;
                    RenderDetails();
                    return;
                }
            }
        }

        private void OnItemsChosen(IEnumerable selection)
        {
            foreach (object item in selection)
            {
                if (item is BrowserNode node && node.Target != null)
                {
                    NavigateTo(node.Target);
                    return;
                }
            }
        }

        private void RebuildTree()
        {
            List<BrowserNode> roots = BuildBrowserNodes();
            string filter = m_Search?.value;
            if (!string.IsNullOrWhiteSpace(filter))
            {
                roots = FilterNodes(roots, filter);
            }

            var items = new List<TreeViewItemData<BrowserNode>>();
            for (int i = 0; i < roots.Count; i++)
            {
                items.Add(ToTreeItem(roots[i]));
            }
            m_Tree.SetRootItems(items);
            m_Tree.Rebuild();
            if (items.Count > 0)
            {
                m_Tree.ExpandAll();
            }
            if (m_Selected != null && MatchesFilter(m_Selected))
            {
                m_Tree.SetSelectionById(GetTreeId("target:" + m_Selected.Key));
            }
            m_Tree.style.display = items.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            m_EmptyState.style.display = items.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private List<BrowserNode> BuildBrowserNodes()
        {
            var result = new List<BrowserNode>();
            AddCategory(result, ResourceKind.AbilitySystem, "Ability Systems");
            AddCategory(result, ResourceKind.Ability, "Abilities");
            AddCategory(result, ResourceKind.GameplayEffect, "Gameplay Effects");
            AddCategory(result, ResourceKind.Attribute, "Attributes");
            AddCategory(result, ResourceKind.Tag, "Gameplay Tags");
            return result;
        }

        private void AddCategory(List<BrowserNode> result, ResourceKind kind, string name)
        {
            if (m_Filter != ResourceKind.All && m_Filter != kind)
            {
                return;
            }
            var category = new BrowserNode { Key = "category:" + kind, Name = name };
            if (kind == ResourceKind.Tag)
            {
                BuildTagNodes(category);
            }
            else
            {
                BuildAssetNodes(category, kind);
            }
            if (m_Filter == ResourceKind.All)
            {
                result.Add(category);
            }
            else
            {
                result.AddRange(category.Children);
            }
        }

        private void BuildAssetNodes(BrowserNode category, ResourceKind kind)
        {
            IReadOnlyList<AssetRootSetting> roots = GetRoots(kind);
            var rootNodes = new Dictionary<int, BrowserNode>();
            BrowserNode unassigned = null;
            BrowserNode privateEffects = null;
            var privateOwners = new Dictionary<Object, BrowserNode>();

            for (int i = 0; i < m_Targets.Count; i++)
            {
                ReferenceTarget target = m_Targets[i];
                if (target.Kind != kind)
                {
                    continue;
                }
                if (target.IsPrivateEffect)
                {
                    if (privateEffects == null)
                    {
                        privateEffects = GetOrAddGroup(category, "private-effects", "Private Effects");
                    }
                    Object owner = target.OpenObject;
                    if (!privateOwners.TryGetValue(owner, out BrowserNode ownerNode))
                    {
                        string ownerName = owner is AbilityConfig ability ? GetAbilityName(ability) : owner?.name ?? "Unknown Owner";
                        ownerNode = GetOrAddGroup(privateEffects, "private-owner:" + owner?.GetInstanceID(), ownerName);
                        privateOwners.Add(owner, ownerNode);
                    }
                    ownerNode.Children.Add(CreateTargetNode(target));
                    continue;
                }

                int rootIndex = FindOwningRoot(target.Path, roots);
                BrowserNode parent;
                string rootPath;
                if (rootIndex >= 0)
                {
                    if (!rootNodes.TryGetValue(rootIndex, out parent))
                    {
                        AssetRootSetting root = roots[rootIndex];
                        string rootName = string.IsNullOrWhiteSpace(root.DisplayName)
                            ? Path.GetFileName(root.FolderPath.TrimEnd('/'))
                            : root.DisplayName;
                        parent = GetOrAddGroup(category, "root:" + kind + ":" + root.FolderGuid, rootName);
                        rootNodes.Add(rootIndex, parent);
                    }
                    rootPath = roots[rootIndex].FolderPath;
                }
                else
                {
                    unassigned = unassigned ?? GetOrAddGroup(category, "unassigned:" + kind, "Unassigned");
                    parent = unassigned;
                    rootPath = "Assets";
                }

                string folder = Path.GetDirectoryName(target.Path)?.Replace('\\', '/');
                string relative = string.IsNullOrEmpty(folder) || !folder.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase)
                    ? string.Empty
                    : folder.Substring(rootPath.Length).Trim('/');
                if (!string.IsNullOrEmpty(relative))
                {
                    string[] parts = relative.Split('/');
                    string accumulated = rootPath;
                    for (int partIndex = 0; partIndex < parts.Length; partIndex++)
                    {
                        accumulated += "/" + parts[partIndex];
                        parent = GetOrAddGroup(parent, "folder:" + kind + ":" + accumulated, parts[partIndex]);
                    }
                }
                parent.Children.Add(CreateTargetNode(target));
            }
            SortNodes(category.Children);
        }

        private void BuildTagNodes(BrowserNode category)
        {
            var tags = new Dictionary<long, BrowserNode>();
            for (int i = 0; i < m_Targets.Count; i++)
            {
                ReferenceTarget target = m_Targets[i];
                if (target.Kind == ResourceKind.Tag)
                {
                    tags[target.TagId] = CreateTargetNode(target);
                }
            }
            foreach (KeyValuePair<long, BrowserNode> pair in tags)
            {
                ReferenceTarget target = pair.Value.Target;
                if (target.ParentTagId != 0 && tags.TryGetValue(target.ParentTagId, out BrowserNode parent) &&
                    !WouldCreateTreeCycle(target.TagId, parent.Target, tags))
                {
                    parent.Children.Add(pair.Value);
                }
                else
                {
                    category.Children.Add(pair.Value);
                }
            }
            SortNodes(category.Children);
        }

        private static bool WouldCreateTreeCycle(long tagId, ReferenceTarget parent, Dictionary<long, BrowserNode> tags)
        {
            var visited = new HashSet<long> { tagId };
            ReferenceTarget current = parent;
            while (current != null && current.ParentTagId != 0)
            {
                if (!visited.Add(current.TagId))
                {
                    return true;
                }
                current = tags.TryGetValue(current.ParentTagId, out BrowserNode node) ? node.Target : null;
            }
            return current != null && !visited.Add(current.TagId);
        }

        private static BrowserNode CreateTargetNode(ReferenceTarget target)
        {
            return new BrowserNode
            {
                Key = "target:" + target.Key,
                Name = target.Name,
                Detail = target.Detail,
                Target = target,
            };
        }

        private static BrowserNode GetOrAddGroup(BrowserNode parent, string key, string name)
        {
            for (int i = 0; i < parent.Children.Count; i++)
            {
                if (parent.Children[i].Key == key)
                {
                    return parent.Children[i];
                }
            }
            var group = new BrowserNode { Key = key, Name = name };
            parent.Children.Add(group);
            return group;
        }

        private static void SortNodes(List<BrowserNode> nodes)
        {
            nodes.Sort((left, right) =>
            {
                if (left.IsGroup != right.IsGroup)
                {
                    return left.IsGroup ? -1 : 1;
                }
                return string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
            });
            for (int i = 0; i < nodes.Count; i++)
            {
                SortNodes(nodes[i].Children);
            }
        }

        private static List<BrowserNode> FilterNodes(List<BrowserNode> nodes, string filter)
        {
            var result = new List<BrowserNode>();
            for (int i = 0; i < nodes.Count; i++)
            {
                BrowserNode filtered = FilterNode(nodes[i], filter);
                if (filtered != null)
                {
                    result.Add(filtered);
                }
            }
            return result;
        }

        private static BrowserNode FilterNode(BrowserNode node, string filter)
        {
            List<BrowserNode> children = FilterNodes(node.Children, filter);
            bool matches = Contains(node.Name, filter) || Contains(node.Detail, filter) ||
                           Contains(node.Target?.Path, filter);
            if (!matches && children.Count == 0)
            {
                return null;
            }
            var result = new BrowserNode
            {
                Key = node.Key,
                Name = node.Name,
                Detail = node.Detail,
                Target = node.Target,
            };
            result.Children.AddRange(children);
            return result;
        }

        private TreeViewItemData<BrowserNode> ToTreeItem(BrowserNode node)
        {
            var children = new List<TreeViewItemData<BrowserNode>>();
            for (int i = 0; i < node.Children.Count; i++)
            {
                children.Add(ToTreeItem(node.Children[i]));
            }
            return new TreeViewItemData<BrowserNode>(GetTreeId(node.Key), node, children);
        }

        private int GetTreeId(string key)
        {
            if (!m_TreeIds.TryGetValue(key, out int id))
            {
                id = m_NextTreeId++;
                m_TreeIds.Add(key, id);
            }
            return id;
        }

        private bool MatchesFilter(ReferenceTarget target)
        {
            return (m_Filter == ResourceKind.All || m_Filter == target.Kind) &&
                   (string.IsNullOrWhiteSpace(m_Search?.value) || Contains(target.Name, m_Search.value) ||
                    Contains(target.Detail, m_Search.value) || Contains(target.Path, m_Search.value));
        }

        private void SelectDirection(bool usedBy)
        {
            if (m_ShowUsedBy == usedBy)
            {
                return;
            }
            m_ShowUsedBy = usedBy;
            RenderResults();
        }

        private void RenderDetails()
        {
            bool hasSelection = m_Selected != null;
            m_SelectedName.text = hasSelection ? m_Selected.Name : "Select a resource";
            m_SelectedType.text = hasSelection ? GetKindName(m_Selected.Kind) : string.Empty;
            m_SelectedPath.text = hasSelection ? m_Selected.Path : string.Empty;
            m_SelectedPath.tooltip = m_SelectedPath.text;
            m_OpenButton.SetEnabled(hasSelection && CanNavigate(m_Selected));
            m_PingButton.SetEnabled(hasSelection && m_Selected.Value != null);
            RenderResults();
        }

        private void RenderResults()
        {
            m_UsedByButton.EnableInClassList("gas-reference-result-tab--active", m_ShowUsedBy);
            m_UsesButton.EnableInClassList("gas-reference-result-tab--active", !m_ShowUsedBy);
            m_Results.Clear();
            if (m_Selected == null)
            {
                m_ResultSummary.text = string.Empty;
                AddResultMessage("Select a resource from the left to inspect its references.");
                return;
            }

            var grouped = new Dictionary<string, List<ReferenceEdge>>(StringComparer.Ordinal);
            var counterparts = new Dictionary<string, ReferenceTarget>(StringComparer.Ordinal);
            for (int i = 0; i < m_Edges.Count; i++)
            {
                ReferenceEdge edge = m_Edges[i];
                bool matches = m_ShowUsedBy ? edge.Target == m_Selected : edge.Source == m_Selected;
                if (!matches)
                {
                    continue;
                }
                ReferenceTarget counterpart = m_ShowUsedBy ? edge.Source : edge.Target;
                if (!grouped.TryGetValue(counterpart.Key, out List<ReferenceEdge> edges))
                {
                    edges = new List<ReferenceEdge>();
                    grouped.Add(counterpart.Key, edges);
                    counterparts.Add(counterpart.Key, counterpart);
                }
                edges.Add(edge);
            }

            m_ResultSummary.text = grouped.Count == 1 ? "1 resource" : $"{grouped.Count} resources";
            if (grouped.Count == 0)
            {
                AddResultMessage(m_ShowUsedBy
                    ? "This resource is not referenced by another GAS resource."
                    : "This resource does not reference another GAS resource.");
                return;
            }

            var keys = new List<string>(grouped.Keys);
            keys.Sort((left, right) => string.Compare(
                counterparts[left].Name, counterparts[right].Name, StringComparison.OrdinalIgnoreCase));
            for (int i = 0; i < keys.Count; i++)
            {
                ReferenceTarget counterpart = counterparts[keys[i]];
                List<ReferenceEdge> edges = grouped[keys[i]];
                edges.Sort((left, right) => string.Compare(left.Usage, right.Usage, StringComparison.OrdinalIgnoreCase));
                m_Results.Add(CreateResultCard(counterpart, edges));
            }
        }

        private VisualElement CreateResultCard(ReferenceTarget counterpart, List<ReferenceEdge> edges)
        {
            var card = new VisualElement();
            card.AddToClassList("gas-reference-card");
            var header = new VisualElement();
            header.AddToClassList("gas-reference-card-header");
            var labels = new VisualElement();
            labels.AddToClassList("gas-reference-card-labels");
            var name = new Label(counterpart.Name);
            name.AddToClassList("gas-reference-card-title");
            labels.Add(name);
            string typeText = GetKindName(counterpart.Kind);
            if (!string.IsNullOrWhiteSpace(counterpart.Detail))
            {
                typeText += " · " + counterpart.Detail;
            }
            var type = new Label(typeText);
            type.AddToClassList("gas-reference-card-type");
            labels.Add(type);
            header.Add(labels);
            var open = new Button(() => NavigateTo(counterpart)) { text = "Open" };
            open.AddToClassList("gas-compact-button");
            open.SetEnabled(CanNavigate(counterpart));
            header.Add(open);
            var ping = new Button(() => Ping(counterpart)) { text = "Ping" };
            ping.AddToClassList("gas-compact-button");
            ping.SetEnabled(counterpart.Value != null);
            header.Add(ping);
            card.Add(header);
            for (int i = 0; i < edges.Count; i++)
            {
                var usage = new Label(edges[i].Usage);
                usage.AddToClassList("gas-reference-usage");
                card.Add(usage);
            }
            return card;
        }

        private void AddResultMessage(string text)
        {
            var message = new Label(text);
            message.AddToClassList("gas-inline-empty-state");
            m_Results.Add(message);
        }

        private void OpenSelected()
        {
            NavigateTo(m_Selected);
        }

        private void PingSelected()
        {
            Ping(m_Selected);
        }

        private void NavigateTo(ReferenceTarget target)
        {
            if (target == null)
            {
                return;
            }
            if (target.Kind == ResourceKind.Tag)
            {
                m_OpenTag?.Invoke(target.TagId);
            }
            else if (target.OpenObject != null)
            {
                m_OpenDocument?.Invoke(target.OpenObject);
            }
        }

        private static bool CanNavigate(ReferenceTarget target)
        {
            return target != null && (target.Kind == ResourceKind.Tag || target.OpenObject != null);
        }

        private static void Ping(ReferenceTarget target)
        {
            if (target?.Value == null)
            {
                return;
            }
            Selection.activeObject = target.Value;
            EditorGUIUtility.PingObject(target.Value);
        }

        private void BuildIndex()
        {
            m_Targets.Clear();
            m_Edges.Clear();
            m_TargetsByKey.Clear();

            var abilities = new List<AbilityConfig>();
            var abilitySystems = new List<AbilitySystemConfig>();
            var effects = new List<GameplayEffectConfig>();
            var attributes = new List<AttributeConfig>();
            LoadMainAssets("t:AbilitySystemConfig", abilitySystems);
            LoadMainAssets("t:AbilityConfig", abilities);
            LoadMainAssets("t:AttributeConfig", attributes);
            LoadGameplayEffects(effects, abilities);
            AddTags();

            for (int i = 0; i < abilitySystems.Count; i++)
            {
                AddObjectTarget(
                    abilitySystems[i],
                    ResourceKind.AbilitySystem,
                    GetAbilitySystemName(abilitySystems[i]),
                    null,
                    abilitySystems[i]);
            }
            for (int i = 0; i < abilities.Count; i++)
            {
                AddObjectTarget(abilities[i], ResourceKind.Ability, GetAbilityName(abilities[i]), null, abilities[i]);
            }
            for (int i = 0; i < attributes.Count; i++)
            {
                AddObjectTarget(attributes[i], ResourceKind.Attribute, GetAttributeName(attributes[i]), null, attributes[i]);
            }
            for (int i = 0; i < effects.Count; i++)
            {
                GameplayEffectConfig effect = effects[i];
                Object main = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GetAssetPath(effect));
                bool isPrivate = AssetDatabase.IsSubAsset(effect);
                Object owner = isPrivate && main is AbilityConfig ? main : effect;
                string detail = isPrivate && main is AbilityConfig ability
                    ? "Private · " + GetAbilityName(ability)
                    : null;
                AddObjectTarget(effect, ResourceKind.GameplayEffect, GetEffectName(effect), detail, owner, isPrivate);
            }

            for (int i = 0; i < abilitySystems.Count; i++)
            {
                AddAbilitySystemEdges(abilitySystems[i]);
            }
            for (int i = 0; i < abilities.Count; i++)
            {
                AddAbilityEdges(abilities[i]);
            }
            for (int i = 0; i < effects.Count; i++)
            {
                AddGameplayEffectEdges(effects[i]);
            }
            m_Targets.Sort((left, right) => string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase));
        }

        private static void LoadMainAssets<T>(string filter, List<T> result) where T : Object
        {
            string[] guids = AssetDatabase.FindAssets(filter);
            var loaded = new HashSet<int>();
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                T asset = AssetDatabase.LoadAssetAtPath<T>(path);
                if (asset != null && AssetDatabase.IsMainAsset(asset) && loaded.Add(asset.GetInstanceID()))
                {
                    result.Add(asset);
                }
            }
        }

        private static void LoadGameplayEffects(List<GameplayEffectConfig> result, List<AbilityConfig> abilities)
        {
            var loaded = new HashSet<int>();
            string[] effectGuids = AssetDatabase.FindAssets("t:GameplayEffectConfig");
            for (int i = 0; i < effectGuids.Length; i++)
            {
                AddEffectsAtPath(AssetDatabase.GUIDToAssetPath(effectGuids[i]), result, loaded);
            }
            for (int i = 0; i < abilities.Count; i++)
            {
                AddEffectsAtPath(AssetDatabase.GetAssetPath(abilities[i]), result, loaded);
            }
        }

        private static void AddEffectsAtPath(string path, List<GameplayEffectConfig> result, HashSet<int> loaded)
        {
            if (string.IsNullOrEmpty(path))
            {
                return;
            }
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is GameplayEffectConfig effect && loaded.Add(effect.GetInstanceID()))
                {
                    result.Add(effect);
                }
            }
        }

        private void AddTags()
        {
            GameplayTagConfig config = GASLiteEditorSettings.instance.GameplayTagConfig;
            if (config == null)
            {
                return;
            }
            IReadOnlyList<GameplayTagNode> nodes = config.Tags;
            var names = new Dictionary<long, GameplayTagNode>();
            for (int i = 0; i < nodes.Count; i++)
            {
                GameplayTagNode node = nodes[i];
                if (node != null && !names.ContainsKey(node.Tag.Id))
                {
                    names.Add(node.Tag.Id, node);
                }
            }
            for (int i = 0; i < nodes.Count; i++)
            {
                GameplayTagNode node = nodes[i];
                if (node == null)
                {
                    continue;
                }
                string path = BuildTagPath(node, names);
                AddTagTarget(node.Tag.Id, node.Parent.Id, node.Name, path, config);
            }
        }

        private static string BuildTagPath(GameplayTagNode node, Dictionary<long, GameplayTagNode> nodes)
        {
            var parts = new List<string> { node.Name };
            var visited = new HashSet<long> { node.Tag.Id };
            long parentId = node.Parent.Id;
            while (parentId != 0 && visited.Add(parentId) && nodes.TryGetValue(parentId, out GameplayTagNode parent))
            {
                parts.Add(parent.Name);
                parentId = parent.Parent.Id;
            }
            parts.Reverse();
            return string.Join(".", parts);
        }

        private void AddAbilityEdges(AbilityConfig ability)
        {
            ReferenceTarget source = GetObjectTarget(ability);
            AddObjectEdge(source, ability.CostEffect, "Cost");
            AddObjectEdge(source, ability.CooldownEffect, "Cooldown");
        }

        private void AddAbilitySystemEdges(AbilitySystemConfig config)
        {
            ReferenceTarget source = GetObjectTarget(config);
            for (int i = 0; i < config.Attributes.Count; i++)
            {
                AddObjectEdge(source, config.Attributes[i], $"Attributes[{i}]");
            }
            AddTagEdges(source, config.InitialTags, "Initial Tags");
        }

        private void AddGameplayEffectEdges(GameplayEffectConfig effect)
        {
            ReferenceTarget source = GetObjectTarget(effect);
            IReadOnlyList<AttributeModifierConfig> modifiers = effect.Modifiers;
            for (int i = 0; i < modifiers.Count; i++)
            {
                AddObjectEdge(source, modifiers[i]?.Attribute, $"Modifier[{i}] / Attribute");
            }
            AddTagEdges(source, effect.GrantedTags, "Granted Tags");
            AddTagEdges(source, effect.SourceRequirements.RequiredTags, "Source Requirements / Required");
            AddTagEdges(source, effect.SourceRequirements.BlockedTags, "Source Requirements / Blocked");
            AddTagEdges(source, effect.TargetRequirements.RequiredTags, "Target Requirements / Required");
            AddTagEdges(source, effect.TargetRequirements.BlockedTags, "Target Requirements / Blocked");
        }

        private void AddObjectEdge(ReferenceTarget source, Object value, string usage)
        {
            if (source == null || value == null)
            {
                return;
            }
            ReferenceTarget target = GetObjectTarget(value);
            if (target != null)
            {
                m_Edges.Add(new ReferenceEdge { Source = source, Target = target, Usage = usage });
            }
        }

        private void AddTagEdges(ReferenceTarget source, IReadOnlyList<GameplayTag> tags, string usage)
        {
            if (source == null || tags == null)
            {
                return;
            }
            for (int i = 0; i < tags.Count; i++)
            {
                long id = tags[i].Id;
                if (id == 0)
                {
                    continue;
                }
                ReferenceTarget target = GetTagTarget(id) ?? AddTagTarget(
                    id, 0, "Tag #" + id, "Missing Tag #" + id, GASLiteEditorSettings.instance.GameplayTagConfig);
                m_Edges.Add(new ReferenceEdge { Source = source, Target = target, Usage = usage });
            }
        }

        private ReferenceTarget AddObjectTarget(
            Object value,
            ResourceKind kind,
            string name,
            string detail,
            Object openObject,
            bool isPrivateEffect = false)
        {
            string key = GetObjectKey(value);
            if (m_TargetsByKey.TryGetValue(key, out ReferenceTarget existing))
            {
                return existing;
            }
            var target = new ReferenceTarget
            {
                Key = key,
                Name = name,
                Detail = detail,
                Path = AssetDatabase.GetAssetPath(value),
                Kind = kind,
                Value = value,
                OpenObject = openObject,
                IsPrivateEffect = isPrivateEffect,
            };
            m_Targets.Add(target);
            m_TargetsByKey.Add(key, target);
            return target;
        }

        private ReferenceTarget AddTagTarget(long id, long parentId, string name, string path, GameplayTagConfig config)
        {
            string key = GetTagKey(id);
            if (m_TargetsByKey.TryGetValue(key, out ReferenceTarget existing))
            {
                return existing;
            }
            var target = new ReferenceTarget
            {
                Key = key,
                Name = name,
                Detail = path,
                Path = path,
                Kind = ResourceKind.Tag,
                Value = config,
                OpenObject = config,
                TagId = id,
                ParentTagId = parentId,
            };
            m_Targets.Add(target);
            m_TargetsByKey.Add(key, target);
            return target;
        }

        private ReferenceTarget GetObjectTarget(Object value)
        {
            return value != null && m_TargetsByKey.TryGetValue(GetObjectKey(value), out ReferenceTarget target)
                ? target
                : null;
        }

        private ReferenceTarget GetTagTarget(long id)
        {
            return m_TargetsByKey.TryGetValue(GetTagKey(id), out ReferenceTarget target) ? target : null;
        }

        private static string GetObjectKey(Object value)
        {
            return "object:" + GlobalObjectId.GetGlobalObjectIdSlow(value);
        }

        private static string GetTagKey(long id)
        {
            return "tag:" + id;
        }

        private static IReadOnlyList<AssetRootSetting> GetRoots(ResourceKind kind)
        {
            switch (kind)
            {
                case ResourceKind.AbilitySystem:
                    return GASLiteEditorSettings.instance.AbilitySystemRoots;
                case ResourceKind.Ability:
                    return GASLiteEditorSettings.instance.AbilityRoots;
                case ResourceKind.GameplayEffect:
                    return GASLiteEditorSettings.instance.GameplayEffectRoots;
                case ResourceKind.Attribute:
                    return GASLiteEditorSettings.instance.AttributeRoots;
                default:
                    return Array.Empty<AssetRootSetting>();
            }
        }

        private static int FindOwningRoot(string assetPath, IReadOnlyList<AssetRootSetting> roots)
        {
            int selected = -1;
            int length = -1;
            for (int i = 0; i < roots.Count; i++)
            {
                string rootPath = roots[i].FolderPath;
                if (AssetDatabase.IsValidFolder(rootPath) &&
                    GASLiteEditorSettings.IsPathInsideRoot(assetPath, rootPath) && rootPath.Length > length)
                {
                    selected = i;
                    length = rootPath.Length;
                }
            }
            return selected;
        }

        private static string GetAbilityName(AbilityConfig ability)
        {
            return ability != null && !string.IsNullOrWhiteSpace(ability.DebugName) ? ability.DebugName : ability?.name ?? "Missing Ability";
        }

        private static string GetAbilitySystemName(AbilitySystemConfig config)
        {
            return config != null && !string.IsNullOrWhiteSpace(config.DebugName)
                ? config.DebugName
                : config?.name ?? "Missing Ability System";
        }

        private static string GetEffectName(GameplayEffectConfig effect)
        {
            return effect != null && !string.IsNullOrWhiteSpace(effect.DebugName) ? effect.DebugName : effect?.name ?? "Missing Gameplay Effect";
        }

        private static string GetAttributeName(AttributeConfig attribute)
        {
            return attribute != null && !string.IsNullOrWhiteSpace(attribute.Name) ? attribute.Name : attribute?.name ?? "Missing Attribute";
        }

        private static string GetKindName(ResourceKind kind)
        {
            switch (kind)
            {
                case ResourceKind.AbilitySystem:
                    return "Ability System";
                case ResourceKind.Ability:
                    return "Ability";
                case ResourceKind.GameplayEffect:
                    return "Gameplay Effect";
                case ResourceKind.Attribute:
                    return "Attribute";
                case ResourceKind.Tag:
                    return "Gameplay Tag";
                default:
                    return string.Empty;
            }
        }

        private static bool Contains(string value, string filter)
        {
            return !string.IsNullOrEmpty(value) && value.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
