using System;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameLogic.Combat.GAS.Editor
{
    internal sealed class GameplayTagWorkspaceView : VisualElement
    {
        private const string DragDataKey = "GASLite.GameplayTag.DragData";
        private const float DragStartDistance = 5f;

        private sealed class TagTreeNode
        {
            internal long Id;
            internal long ParentId;
            internal string Name;
            internal string Path;
        }

        private readonly Dictionary<long, int> m_TreeIds = new Dictionary<long, int>();
        private readonly Action<long> m_FindReferences;
        private ObjectField m_ConfigField;
        private Label m_ConfigPath;
        private Button m_PingButton;
        private readonly Button m_AddRootButton;
        private readonly Button m_DeleteButton;
        private readonly ToolbarSearchField m_Search;
        private readonly TreeView m_Tree;
        private readonly Label m_EmptyState;
        private readonly VisualElement m_Inspector;

        private GameplayTagConfig m_Config;
        private long m_SelectedTagId;
        private long m_DragCandidateId;
        private int m_NextTreeId = 1;
        private int m_DragPointerId = -1;
        private VisualElement m_DragSource;
        private VisualElement m_DropTargetRow;
        private Vector2 m_DragStartPosition;
        private bool m_IsExpansionInitialized;

        internal GameplayTagWorkspaceView(Action<long> findReferences)
        {
            m_FindReferences = findReferences;
            AddToClassList("gas-tag-workspace");
            Add(CreateConfigBar());

            var split = new TwoPaneSplitView(0, 280f, TwoPaneSplitViewOrientation.Horizontal);
            split.AddToClassList("gas-tag-split");

            var browser = new VisualElement();
            browser.AddToClassList("gas-tag-browser");
            var header = new VisualElement();
            header.AddToClassList("gas-tag-browser-header");
            var title = new Label("Gameplay Tags");
            title.AddToClassList("gas-tag-browser-title");
            header.Add(title);

            m_DeleteButton = new Button(DeleteSelected) { text = "−", tooltip = "Delete selected Tag and its children" };
            m_DeleteButton.AddToClassList("gas-shelf-add");
            header.Add(m_DeleteButton);
            m_AddRootButton = new Button(AddTagFromSelection)
            {
                text = "+",
                tooltip = "Add a child to the selected Tag, or a root Tag when nothing is selected",
            };
            m_AddRootButton.AddToClassList("gas-shelf-add");
            header.Add(m_AddRootButton);
            browser.Add(header);

            m_Search = new ToolbarSearchField { tooltip = "Search Gameplay Tags" };
            m_Search.AddToClassList("gas-tag-search");
            m_Search.RegisterValueChangedCallback(_ => RebuildTree());
            browser.Add(m_Search);

            var listHost = new VisualElement();
            listHost.AddToClassList("gas-list-host");
            m_Tree = new TreeView
            {
                fixedItemHeight = 26f,
                selectionType = SelectionType.Single,
                showBorder = false,
                showAlternatingRowBackgrounds = AlternatingRowBackground.None,
                makeItem = CreateTreeItem,
                bindItem = BindTreeItem,
            };
            m_Tree.AddToClassList("gas-resource-list");
            m_Tree.AddToClassList("gas-tag-tree");
            m_Tree.selectionChanged += OnSelectionChanged;
            m_Tree.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Delete)
                {
                    return;
                }
                DeleteSelected();
                evt.StopPropagation();
            });
            listHost.Add(m_Tree);
            listHost.RegisterCallback<DragUpdatedEvent>(OnTreeDragUpdated, TrickleDown.TrickleDown);
            listHost.RegisterCallback<DragPerformEvent>(OnTreeDragPerform, TrickleDown.TrickleDown);
            listHost.RegisterCallback<DragLeaveEvent>(_ => ClearDropTargets());
            listHost.RegisterCallback<DragExitedEvent>(_ => ClearDropTargets());

            m_EmptyState = new Label();
            m_EmptyState.AddToClassList("gas-empty-state");
            listHost.Add(m_EmptyState);
            browser.Add(listHost);
            split.Add(browser);

            m_Inspector = new VisualElement();
            m_Inspector.AddToClassList("gas-tag-inspector");
            split.Add(m_Inspector);
            Add(split);

            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                Undo.undoRedoPerformed -= OnUndoRedo;
                Undo.undoRedoPerformed += OnUndoRedo;
            });
            RegisterCallback<DetachFromPanelEvent>(_ => Undo.undoRedoPerformed -= OnUndoRedo);
            Refresh();
        }

        internal void Refresh()
        {
            GameplayTagConfig configured = GASLiteEditorSettings.instance.GameplayTagConfig;
            if (m_Config != configured)
            {
                m_Config = configured;
                m_SelectedTagId = 0;
                m_IsExpansionInitialized = false;
            }

            m_ConfigField.SetValueWithoutNotify(m_Config);
            string path = m_Config == null ? null : AssetDatabase.GetAssetPath(m_Config);
            m_ConfigPath.text = string.IsNullOrEmpty(path) ? "No GameplayTagConfig selected" : path;
            m_ConfigPath.tooltip = path;
            m_PingButton.SetEnabled(m_Config != null);
            m_AddRootButton.SetEnabled(m_Config != null);
            RebuildTree();
            RenderInspector();
        }

        internal void SelectTag(long tagId)
        {
            m_Search.SetValueWithoutNotify(string.Empty);
            m_SelectedTagId = tagId;
            RebuildTree();
            RenderInspector();
        }

        private VisualElement CreateConfigBar()
        {
            var bar = new VisualElement();
            bar.AddToClassList("gas-tag-config-bar");

            m_ConfigField = new ObjectField("Config")
            {
                objectType = typeof(GameplayTagConfig),
                allowSceneObjects = false,
            };
            m_ConfigField.AddToClassList("gas-tag-config-field");
            m_ConfigField.RegisterValueChangedCallback(evt =>
            {
                GameplayTagConfig config = evt.newValue as GameplayTagConfig;
                if (config != null && !AssetDatabase.IsMainAsset(config))
                {
                    m_ConfigField.SetValueWithoutNotify(m_Config);
                    EditorUtility.DisplayDialog(
                        "Gameplay Tag Config",
                        "Choose a standalone GameplayTagConfig asset.",
                        "OK");
                    return;
                }
                GASLiteEditorSettings.instance.SetGameplayTagConfig(config);
                Refresh();
            });
            bar.Add(m_ConfigField);

            m_ConfigPath = new Label();
            m_ConfigPath.AddToClassList("gas-tag-config-path");
            bar.Add(m_ConfigPath);

            var createButton = new Button(CreateConfig) { text = "Create" };
            createButton.AddToClassList("gas-compact-button");
            bar.Add(createButton);
            m_PingButton = new Button(PingConfig) { text = "Ping" };
            m_PingButton.AddToClassList("gas-compact-button");
            bar.Add(m_PingButton);
            return bar;
        }

        private VisualElement CreateTreeItem()
        {
            var row = new VisualElement();
            row.AddToClassList("gas-resource-item");
            row.AddToClassList("gas-tag-tree-row");
            var icon = new Image
            {
                name = "icon",
                image = EditorGUIUtility.IconContent("FilterByLabel").image,
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore,
            };
            icon.AddToClassList("gas-ability-tree-icon");
            row.Add(icon);
            var label = new Label { name = "label", pickingMode = PickingMode.Ignore };
            label.AddToClassList("gas-ability-tree-label");
            row.Add(label);
            row.AddManipulator(new ContextualMenuManipulator(evt =>
            {
                if (!(row.userData is TagTreeNode node))
                {
                    return;
                }
                evt.menu.AppendAction("Add Child", _ => AddTag(node.Id));
                evt.menu.AppendAction("Find References", _ => m_FindReferences?.Invoke(node.Id));
                evt.menu.AppendAction("Delete", _ => DeleteTag(node.Id));
            }));
            row.RegisterCallback<PointerDownEvent>(evt => OnDragPointerDown(row, evt));
            row.RegisterCallback<PointerMoveEvent>(evt => OnDragPointerMove(row, evt));
            row.RegisterCallback<PointerUpEvent>(evt => OnDragPointerUp(row, evt));
            return row;
        }

        private void BindTreeItem(VisualElement element, int index)
        {
            TagTreeNode node = m_Tree.GetItemDataForIndex<TagTreeNode>(index);
            element.userData = node;
            element.Q<Label>("label").text = node.Name;
            element.tooltip = node.Path;
        }

        private void OnSelectionChanged(IEnumerable selection)
        {
            foreach (object item in selection)
            {
                if (item is TagTreeNode node)
                {
                    m_SelectedTagId = node.Id;
                    RenderInspector();
                    return;
                }
            }
        }

        private void RebuildTree()
        {
            List<TagTreeNode> nodes = ReadNodes();
            Dictionary<long, TagTreeNode> byId = CreateNodeMap(nodes);

            var children = new Dictionary<long, List<TagTreeNode>>();
            var roots = new List<TagTreeNode>();
            for (int i = 0; i < nodes.Count; i++)
            {
                TagTreeNode node = nodes[i];
                if (node.ParentId != 0 && byId.ContainsKey(node.ParentId) && !HasCycle(node, byId))
                {
                    if (!children.TryGetValue(node.ParentId, out List<TagTreeNode> siblings))
                    {
                        siblings = new List<TagTreeNode>();
                        children.Add(node.ParentId, siblings);
                    }
                    siblings.Add(node);
                }
                else
                {
                    roots.Add(node);
                }
            }

            SortNodes(roots);
            foreach (List<TagTreeNode> siblings in children.Values)
            {
                SortNodes(siblings);
            }

            HashSet<long> included = BuildFilteredSet(nodes, byId, m_Search?.value);
            var items = new List<TreeViewItemData<TagTreeNode>>();
            for (int i = 0; i < roots.Count; i++)
            {
                if (included.Contains(roots[i].Id))
                {
                    items.Add(BuildTreeItem(roots[i], children, included));
                }
            }

            m_Tree.SetRootItems(items);
            m_Tree.Rebuild();
            if ((!m_IsExpansionInitialized && items.Count > 0) || !string.IsNullOrWhiteSpace(m_Search?.value))
            {
                m_Tree.ExpandAll();
                m_IsExpansionInitialized = true;
            }
            if (m_SelectedTagId != 0 && included.Contains(m_SelectedTagId))
            {
                m_Tree.SetSelectionById(GetTreeId(m_SelectedTagId));
            }

            bool hasItems = items.Count > 0;
            m_Tree.style.display = hasItems ? DisplayStyle.Flex : DisplayStyle.None;
            m_EmptyState.text = m_Config == null
                ? "Choose or create a GameplayTagConfig above."
                : nodes.Count == 0
                    ? "No Gameplay Tags.\nUse + to create a root Tag."
                    : "No Gameplay Tags match the current search.";
            m_EmptyState.style.display = hasItems ? DisplayStyle.None : DisplayStyle.Flex;
            bool hasSelection = FindNode(nodes, m_SelectedTagId) != null;
            m_DeleteButton.SetEnabled(m_Config != null && hasSelection);
        }

        private TreeViewItemData<TagTreeNode> BuildTreeItem(
            TagTreeNode node,
            Dictionary<long, List<TagTreeNode>> children,
            HashSet<long> included)
        {
            var childItems = new List<TreeViewItemData<TagTreeNode>>();
            if (children.TryGetValue(node.Id, out List<TagTreeNode> childNodes))
            {
                for (int i = 0; i < childNodes.Count; i++)
                {
                    if (included.Contains(childNodes[i].Id))
                    {
                        childItems.Add(BuildTreeItem(childNodes[i], children, included));
                    }
                }
            }
            return new TreeViewItemData<TagTreeNode>(GetTreeId(node.Id), node, childItems);
        }

        private void RenderInspector()
        {
            m_Inspector.Clear();
            List<TagTreeNode> nodes = ReadNodes();
            TagTreeNode selected = FindNode(nodes, m_SelectedTagId);
            if (m_Config == null)
            {
                AddInspectorMessage("Choose or create a GameplayTagConfig to edit the Tag tree.");
                return;
            }
            if (selected == null)
            {
                AddInspectorMessage("Select a Gameplay Tag to edit it here.");
                return;
            }

            var header = new VisualElement();
            header.AddToClassList("gas-tag-inspector-header");
            var title = new Label(selected.Path);
            title.AddToClassList("gas-tag-inspector-title");
            header.Add(title);
            m_Inspector.Add(header);

            var fields = new VisualElement();
            fields.AddToClassList("gas-tag-fields");
            var nameField = new TextField("Name") { value = selected.Name, isDelayed = true };
            nameField.RegisterValueChangedCallback(evt => SetName(selected.Id, evt.newValue));
            fields.Add(nameField);

            var pathRow = new VisualElement();
            pathRow.AddToClassList("gas-tag-path-row");
            var pathLabel = new Label("Path");
            pathLabel.AddToClassList("gas-tag-path-label");
            pathRow.Add(pathLabel);
            var pathValue = new Label(selected.Path);
            pathValue.AddToClassList("gas-tag-path-value");
            pathValue.tooltip = selected.Path;
            pathRow.Add(pathValue);
            fields.Add(pathRow);
            m_Inspector.Add(fields);

            Dictionary<long, TagTreeNode> byId = CreateNodeMap(nodes);
            var validation = new HelpBox(string.Empty, HelpBoxMessageType.Error);
            validation.AddToClassList("gas-tag-validation");
            m_Inspector.Add(validation);
            RefreshValidation(validation, selected, nodes, byId);
        }

        private void AddInspectorMessage(string message)
        {
            var empty = new Label(message);
            empty.AddToClassList("gas-inline-empty-state");
            m_Inspector.Add(empty);
        }

        private void CreateConfig()
        {
            string selectedPath = EditorUtility.SaveFilePanelInProject(
                "Create Gameplay Tag Config",
                "GameplayTagConfig",
                "asset",
                "Choose where to save the project GameplayTagConfig.",
                "Assets");
            if (string.IsNullOrEmpty(selectedPath))
            {
                return;
            }

            string path = AssetDatabase.GenerateUniqueAssetPath(selectedPath);
            var config = ScriptableObject.CreateInstance<GameplayTagConfig>();
            config.name = System.IO.Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(config, path);
            AssetDatabase.SaveAssets();
            GASLiteEditorSettings.instance.SetGameplayTagConfig(config);
            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);
            Refresh();
        }

        private void PingConfig()
        {
            if (m_Config == null)
            {
                return;
            }
            Selection.activeObject = m_Config;
            EditorGUIUtility.PingObject(m_Config);
        }

        private void AddTagFromSelection()
        {
            List<TagTreeNode> nodes = ReadNodes();
            long parentId = FindNode(nodes, m_SelectedTagId) == null ? 0 : m_SelectedTagId;
            AddTag(parentId);
        }

        private void AddTag(long parentId)
        {
            if (m_Config == null)
            {
                return;
            }

            List<TagTreeNode> nodes = ReadNodes();
            var usedIds = new HashSet<long>();
            for (int i = 0; i < nodes.Count; i++)
            {
                usedIds.Add(nodes[i].Id);
            }

            var serializedObject = new SerializedObject(m_Config);
            serializedObject.Update();
            SerializedProperty nextIdProperty = serializedObject.FindProperty("m_NextId");
            long id = Math.Max(1, nextIdProperty.longValue);
            while (usedIds.Contains(id) && id < long.MaxValue)
            {
                id++;
            }
            if (id == long.MaxValue)
            {
                EditorUtility.DisplayDialog("Add Gameplay Tag", "No Gameplay Tag IDs remain.", "OK");
                return;
            }

            Undo.RecordObject(m_Config, "Add Gameplay Tag");
            SerializedProperty tags = serializedObject.FindProperty("m_Tags");
            int index = tags.arraySize;
            tags.InsertArrayElementAtIndex(index);
            SerializedProperty node = tags.GetArrayElementAtIndex(index);
            GetTagId(node).longValue = id;
            node.FindPropertyRelative("m_Name").stringValue = GetUniqueName(nodes, parentId);
            GetParentId(node).longValue = parentId;
            nextIdProperty.longValue = id + 1;
            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(m_Config);
            AssetDatabase.SaveAssets();
            m_SelectedTagId = id;
            RebuildTree();
            RenderInspector();
        }

        private void SetName(long tagId, string value)
        {
            ModifyNode(tagId, "Rename Gameplay Tag", node =>
                node.FindPropertyRelative("m_Name").stringValue = value);
        }

        private void ModifyNode(long tagId, string undoName, Action<SerializedProperty> modify)
        {
            if (m_Config == null)
            {
                return;
            }
            var serializedObject = new SerializedObject(m_Config);
            serializedObject.Update();
            SerializedProperty tags = serializedObject.FindProperty("m_Tags");
            int index = FindNodeIndex(tags, tagId);
            if (index < 0)
            {
                return;
            }

            Undo.RecordObject(m_Config, undoName);
            modify(tags.GetArrayElementAtIndex(index));
            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(m_Config);
            RebuildTree();
            RenderInspector();
        }

        private void OnDragPointerDown(VisualElement row, PointerDownEvent evt)
        {
            if (evt.button != 0 || !(row.userData is TagTreeNode node))
            {
                CancelPendingDrag();
                return;
            }
            CancelPendingDrag();
            m_DragCandidateId = node.Id;
            m_DragSource = row;
            m_DragStartPosition = evt.position;
            m_DragPointerId = evt.pointerId;
            row.CapturePointer(evt.pointerId);
        }

        private void OnDragPointerMove(VisualElement row, PointerMoveEvent evt)
        {
            if (m_DragCandidateId == 0 || m_DragSource != row || m_DragPointerId != evt.pointerId ||
                Vector2.Distance(evt.position, m_DragStartPosition) < DragStartDistance)
            {
                return;
            }

            long draggedId = m_DragCandidateId;
            TagTreeNode dragged = FindNode(ReadNodes(), draggedId);
            CancelPendingDrag();
            if (dragged == null)
            {
                return;
            }

            DragAndDrop.PrepareStartDrag();
            DragAndDrop.SetGenericData(DragDataKey, draggedId);
            DragAndDrop.objectReferences = m_Config == null
                ? Array.Empty<UnityEngine.Object>()
                : new UnityEngine.Object[] { m_Config };
            DragAndDrop.StartDrag($"Move {dragged.Path}");
            evt.StopPropagation();
        }

        private void OnDragPointerUp(VisualElement row, PointerUpEvent evt)
        {
            if (m_DragSource == row && m_DragPointerId == evt.pointerId)
            {
                CancelPendingDrag();
            }
        }

        private void CancelPendingDrag()
        {
            if (m_DragSource != null && m_DragPointerId >= 0 && m_DragSource.HasPointerCapture(m_DragPointerId))
            {
                m_DragSource.ReleasePointer(m_DragPointerId);
            }
            m_DragCandidateId = 0;
            m_DragSource = null;
            m_DragPointerId = -1;
        }

        private void OnTreeDragUpdated(DragUpdatedEvent evt)
        {
            VisualElement targetRow = FindDropTargetRow(evt.target as VisualElement);
            long parentId = targetRow?.userData is TagTreeNode target ? target.Id : 0;
            bool canMove = CanSetParent(GetDraggedTagId(), parentId);
            ShowDropTarget(targetRow, canMove);
            DragAndDrop.visualMode = canMove ? DragAndDropVisualMode.Move : DragAndDropVisualMode.Rejected;
            evt.StopPropagation();
        }

        private void OnTreeDragPerform(DragPerformEvent evt)
        {
            VisualElement targetRow = FindDropTargetRow(evt.target as VisualElement);
            long parentId = targetRow?.userData is TagTreeNode target ? target.Id : 0;
            long sourceId = GetDraggedTagId();
            ClearDropTargets();
            if (!CanSetParent(sourceId, parentId))
            {
                return;
            }
            DragAndDrop.AcceptDrag();
            DragAndDrop.SetGenericData(DragDataKey, null);
            evt.StopPropagation();
            SetParentFromTree(sourceId, parentId);
        }

        private VisualElement FindDropTargetRow(VisualElement target)
        {
            for (VisualElement current = target; current != null && current != m_Tree; current = current.parent)
            {
                if (current.ClassListContains("gas-tag-tree-row"))
                {
                    return current;
                }
                if (current.ClassListContains("unity-tree-view__item") ||
                    current.ClassListContains("unity-collection-view__item"))
                {
                    return current.Q<VisualElement>(className: "gas-tag-tree-row");
                }
            }
            return null;
        }

        private static long GetDraggedTagId()
        {
            return DragAndDrop.GetGenericData(DragDataKey) is long id ? id : 0;
        }

        private bool CanSetParent(long sourceId, long parentId)
        {
            if (sourceId == 0 || sourceId == parentId)
            {
                return false;
            }

            List<TagTreeNode> nodes = ReadNodes();
            Dictionary<long, TagTreeNode> byId = CreateNodeMap(nodes);
            if (!byId.TryGetValue(sourceId, out TagTreeNode source) ||
                (parentId != 0 && !byId.ContainsKey(parentId)) || source.ParentId == parentId ||
                HasSiblingName(nodes, parentId, source.Name, sourceId))
            {
                return false;
            }

            var visited = new HashSet<long>();
            long currentId = parentId;
            while (currentId != 0 && visited.Add(currentId) && byId.TryGetValue(currentId, out TagTreeNode current))
            {
                if (current.Id == sourceId)
                {
                    return false;
                }
                currentId = current.ParentId;
            }
            return true;
        }

        private void SetParentFromTree(long sourceId, long parentId)
        {
            ModifyNode(sourceId, "Move Gameplay Tag", node => GetParentId(node).longValue = parentId);
        }

        private void ShowDropTarget(VisualElement row, bool active)
        {
            if (m_DropTargetRow != null && m_DropTargetRow != row)
            {
                m_DropTargetRow.RemoveFromClassList("gas-tag-tree-drop-target");
            }
            m_DropTargetRow = active ? row : null;
            row?.EnableInClassList("gas-tag-tree-drop-target", active);
            m_Tree.EnableInClassList("gas-tag-root-drop-target", active && row == null);
        }

        private void ClearDropTargets()
        {
            m_DropTargetRow?.RemoveFromClassList("gas-tag-tree-drop-target");
            m_DropTargetRow = null;
            m_Tree.RemoveFromClassList("gas-tag-root-drop-target");
        }

        private void DeleteSelected()
        {
            if (m_SelectedTagId != 0)
            {
                DeleteTag(m_SelectedTagId);
            }
        }

        private void DeleteTag(long tagId)
        {
            if (m_Config == null)
            {
                return;
            }

            List<TagTreeNode> nodes = ReadNodes();
            TagTreeNode selected = FindNode(nodes, tagId);
            if (selected == null)
            {
                return;
            }

            HashSet<long> removedIds = CollectDescendants(nodes, tagId);
            List<string> references = FindGameplayEffectReferences(removedIds);
            if (references.Count > 0)
            {
                EditorUtility.DisplayDialog(
                    "Delete Gameplay Tag",
                    "The selected Tag tree is still referenced by:\n\n" + string.Join("\n", references),
                    "OK");
                return;
            }

            string suffix = removedIds.Count == 1
                ? string.Empty
                : $" and {removedIds.Count - 1} descendant Tag(s)";
            if (!EditorUtility.DisplayDialog(
                    "Delete Gameplay Tag",
                    $"Delete '{selected.Path}'{suffix}?\n\nThis action cannot be undone.",
                    "Delete",
                    "Cancel"))
            {
                return;
            }

            var serializedObject = new SerializedObject(m_Config);
            serializedObject.Update();
            SerializedProperty tags = serializedObject.FindProperty("m_Tags");
            var indices = new List<int>();
            for (int i = 0; i < tags.arraySize; i++)
            {
                if (removedIds.Contains(GetTagId(tags.GetArrayElementAtIndex(i)).longValue))
                {
                    indices.Add(i);
                }
            }
            indices.Sort((left, right) => right.CompareTo(left));
            Undo.RecordObject(m_Config, "Delete Gameplay Tag");
            for (int i = 0; i < indices.Count; i++)
            {
                tags.DeleteArrayElementAtIndex(indices[i]);
            }
            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(m_Config);
            AssetDatabase.SaveAssets();
            m_SelectedTagId = 0;
            RebuildTree();
            RenderInspector();
        }

        private List<TagTreeNode> ReadNodes()
        {
            var nodes = new List<TagTreeNode>();
            if (m_Config == null)
            {
                return nodes;
            }
            IReadOnlyList<GameplayTagNode> configured = m_Config.Tags;
            for (int i = 0; i < configured.Count; i++)
            {
                GameplayTagNode node = configured[i];
                if (node == null)
                {
                    continue;
                }
                nodes.Add(new TagTreeNode
                {
                    Id = node.Tag.Id,
                    ParentId = node.Parent.Id,
                    Name = node.Name,
                });
            }
            Dictionary<long, TagTreeNode> byId = CreateNodeMap(nodes);
            for (int i = 0; i < nodes.Count; i++)
            {
                nodes[i].Path = BuildPath(nodes[i], byId);
            }
            return nodes;
        }

        private static Dictionary<long, TagTreeNode> CreateNodeMap(List<TagTreeNode> nodes)
        {
            var result = new Dictionary<long, TagTreeNode>();
            for (int i = 0; i < nodes.Count; i++)
            {
                if (!result.ContainsKey(nodes[i].Id))
                {
                    result.Add(nodes[i].Id, nodes[i]);
                }
            }
            return result;
        }

        private static string BuildPath(TagTreeNode node, Dictionary<long, TagTreeNode> byId)
        {
            var segments = new List<string> { node.Name };
            var visited = new HashSet<long> { node.Id };
            long parentId = node.ParentId;
            while (parentId != 0 && byId.TryGetValue(parentId, out TagTreeNode parent))
            {
                if (!visited.Add(parentId))
                {
                    break;
                }
                segments.Add(parent.Name);
                parentId = parent.ParentId;
            }
            segments.Reverse();
            return string.Join(".", segments);
        }

        private static bool HasCycle(TagTreeNode node, Dictionary<long, TagTreeNode> byId)
        {
            var visited = new HashSet<long> { node.Id };
            long parentId = node.ParentId;
            while (parentId != 0 && byId.TryGetValue(parentId, out TagTreeNode parent))
            {
                if (!visited.Add(parentId))
                {
                    return true;
                }
                parentId = parent.ParentId;
            }
            return false;
        }

        private static HashSet<long> BuildFilteredSet(
            List<TagTreeNode> nodes,
            Dictionary<long, TagTreeNode> byId,
            string filter)
        {
            var included = new HashSet<long>();
            if (string.IsNullOrWhiteSpace(filter))
            {
                for (int i = 0; i < nodes.Count; i++)
                {
                    included.Add(nodes[i].Id);
                }
                return included;
            }

            for (int i = 0; i < nodes.Count; i++)
            {
                TagTreeNode node = nodes[i];
                if ((node.Name?.IndexOf(filter, StringComparison.OrdinalIgnoreCase) ?? -1) < 0 &&
                    (node.Path?.IndexOf(filter, StringComparison.OrdinalIgnoreCase) ?? -1) < 0)
                {
                    continue;
                }

                var visited = new HashSet<long>();
                TagTreeNode current = node;
                while (current != null && visited.Add(current.Id))
                {
                    included.Add(current.Id);
                    current = byId.TryGetValue(current.ParentId, out TagTreeNode parent) ? parent : null;
                }
            }
            return included;
        }

        private static void SortNodes(List<TagTreeNode> nodes)
        {
            nodes.Sort((left, right) => string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase));
        }

        private static TagTreeNode FindNode(List<TagTreeNode> nodes, long id)
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].Id == id)
                {
                    return nodes[i];
                }
            }
            return null;
        }

        private static int FindNodeIndex(SerializedProperty tags, long id)
        {
            for (int i = 0; i < tags.arraySize; i++)
            {
                if (GetTagId(tags.GetArrayElementAtIndex(i)).longValue == id)
                {
                    return i;
                }
            }
            return -1;
        }

        private static SerializedProperty GetTagId(SerializedProperty node)
        {
            return node.FindPropertyRelative("m_Tag").FindPropertyRelative("m_Id");
        }

        private static SerializedProperty GetParentId(SerializedProperty node)
        {
            return node.FindPropertyRelative("m_Parent").FindPropertyRelative("m_Id");
        }

        private static string GetUniqueName(List<TagTreeNode> nodes, long parentId)
        {
            const string baseName = "NewTag";
            string name = baseName;
            int suffix = 2;
            while (HasSiblingName(nodes, parentId, name, 0))
            {
                name = baseName + suffix++;
            }
            return name;
        }

        private static bool HasSiblingName(
            List<TagTreeNode> nodes,
            long parentId,
            string name,
            long excludedId)
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].Id != excludedId &&
                    nodes[i].ParentId == parentId &&
                    string.Equals(nodes[i].Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static HashSet<long> CollectDescendants(List<TagTreeNode> nodes, long rootId)
        {
            var result = new HashSet<long> { rootId };
            bool changed;
            do
            {
                changed = false;
                for (int i = 0; i < nodes.Count; i++)
                {
                    if (result.Contains(nodes[i].ParentId) && result.Add(nodes[i].Id))
                    {
                        changed = true;
                    }
                }
            } while (changed);
            return result;
        }

        private static void RefreshValidation(
            HelpBox validation,
            TagTreeNode selected,
            List<TagTreeNode> nodes,
            Dictionary<long, TagTreeNode> byId)
        {
            var errors = new List<string>();
            if (selected.Id == 0)
            {
                errors.Add("Tag ID cannot be zero.");
            }
            int idCount = 0;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i].Id == selected.Id)
                {
                    idCount++;
                }
            }
            if (idCount > 1)
            {
                errors.Add("Tag ID is duplicated.");
            }
            if (string.IsNullOrWhiteSpace(selected.Name))
            {
                errors.Add("Name cannot be empty.");
            }
            else
            {
                if (selected.Name.Contains("."))
                {
                    errors.Add("Name cannot contain '.'.");
                }
                if (HasSiblingName(nodes, selected.ParentId, selected.Name, selected.Id))
                {
                    errors.Add("A sibling Tag already uses this name.");
                }
            }
            if (selected.ParentId == selected.Id)
            {
                errors.Add("A Tag cannot be its own parent.");
            }
            else if (selected.ParentId != 0 && !byId.ContainsKey(selected.ParentId))
            {
                errors.Add("Parent Tag does not exist.");
            }
            if (HasCycle(selected, byId))
            {
                errors.Add("Tag hierarchy contains a cycle.");
            }

            validation.text = string.Join("\n", errors);
            validation.style.display = errors.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private static List<string> FindGameplayEffectReferences(HashSet<long> tagIds)
        {
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CollectAssetPaths("t:GameplayEffectConfig", paths);
            CollectAssetPaths("t:AbilityConfig", paths);
            var references = new List<string>();
            var visited = new HashSet<int>();
            foreach (string path in paths)
            {
                UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
                for (int i = 0; i < assets.Length; i++)
                {
                    if (!(assets[i] is GameplayEffectConfig effect) || !visited.Add(effect.GetInstanceID()))
                    {
                        continue;
                    }
                    var serializedObject = new SerializedObject(effect);
                    if (ContainsAnyTag(serializedObject.FindProperty("m_GrantedTags"), tagIds) ||
                        ContainsAnyTag(serializedObject.FindProperty("m_SourceRequirements").FindPropertyRelative("m_RequiredTags"), tagIds) ||
                        ContainsAnyTag(serializedObject.FindProperty("m_SourceRequirements").FindPropertyRelative("m_BlockedTags"), tagIds) ||
                        ContainsAnyTag(serializedObject.FindProperty("m_TargetRequirements").FindPropertyRelative("m_RequiredTags"), tagIds) ||
                        ContainsAnyTag(serializedObject.FindProperty("m_TargetRequirements").FindPropertyRelative("m_BlockedTags"), tagIds))
                    {
                        references.Add($"{effect.name}  ({path})");
                    }
                }
            }
            return references;
        }

        private static bool ContainsAnyTag(SerializedProperty tags, HashSet<long> tagIds)
        {
            for (int i = 0; i < tags.arraySize; i++)
            {
                if (tagIds.Contains(tags.GetArrayElementAtIndex(i).FindPropertyRelative("m_Id").longValue))
                {
                    return true;
                }
            }
            return false;
        }

        private static void CollectAssetPaths(string filter, HashSet<string> paths)
        {
            string[] guids = AssetDatabase.FindAssets(filter);
            for (int i = 0; i < guids.Length; i++)
            {
                paths.Add(AssetDatabase.GUIDToAssetPath(guids[i]));
            }
        }

        private int GetTreeId(long tagId)
        {
            if (!m_TreeIds.TryGetValue(tagId, out int id))
            {
                id = m_NextTreeId++;
                m_TreeIds.Add(tagId, id);
            }
            return id;
        }

        private void OnUndoRedo()
        {
            if (panel != null)
            {
                Refresh();
            }
        }
    }
}
