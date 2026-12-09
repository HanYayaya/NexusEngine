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
    internal sealed class AttributeWorkspaceView : VisualElement
    {
        private sealed class TreeNode
        {
            internal string DisplayName;
            internal string FolderPath;
            internal AttributeConfig Asset;
            internal bool IsFolder => Asset == null;
        }

        private sealed class FolderBuilder
        {
            internal string DisplayName;
            internal string FolderPath;
            internal readonly SortedDictionary<string, FolderBuilder> Folders =
                new SortedDictionary<string, FolderBuilder>(StringComparer.OrdinalIgnoreCase);
            internal readonly List<AttributeConfig> Assets = new List<AttributeConfig>();
        }

        private const string DragDataKey = "GASLite.AttributeConfig.DragData";
        private const float DragStartDistance = 5f;

        private readonly Action m_OpenSettings;
        private readonly Action<AttributeConfig> m_FindReferences;
        private readonly List<AttributeConfig> m_AllAttributes = new List<AttributeConfig>();
        private readonly List<AttributeConfig> m_FilteredAttributes = new List<AttributeConfig>();
        private readonly Dictionary<string, int> m_TreeIds =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly TreeView m_Tree;
        private readonly ToolbarSearchField m_Search;
        private readonly Label m_EmptyState;
        private readonly VisualElement m_Inspector;
        private int m_NextTreeId = 1;
        private bool m_IsExpansionInitialized;
        private AttributeConfig m_SelectedAttribute;
        private AttributeConfig m_DragCandidate;
        private VisualElement m_DragSource;
        private Vector2 m_DragStartPosition;
        private int m_DragPointerId = -1;

        internal AttributeWorkspaceView(Action openSettings, Action<AttributeConfig> findReferences)
        {
            m_OpenSettings = openSettings;
            m_FindReferences = findReferences;
            AddToClassList("gas-attribute-workspace");

            var split = new TwoPaneSplitView(0, 250f, TwoPaneSplitViewOrientation.Horizontal);
            split.AddToClassList("gas-attribute-split");

            var browser = new VisualElement();
            browser.AddToClassList("gas-attribute-browser");
            var header = new VisualElement();
            header.AddToClassList("gas-attribute-browser-header");
            var title = new Label("Attributes");
            title.AddToClassList("gas-attribute-browser-title");
            header.Add(title);
            var deleteButton = new Button(DeleteSelected) { text = "−", tooltip = "Delete selected Attribute" };
            deleteButton.AddToClassList("gas-shelf-add");
            header.Add(deleteButton);
            var addButton = new Button(CreateAttribute) { text = "+", tooltip = "Create Attribute" };
            addButton.AddToClassList("gas-shelf-add");
            header.Add(addButton);
            browser.Add(header);

            m_Search = new ToolbarSearchField { tooltip = "Search attributes" };
            m_Search.AddToClassList("gas-attribute-search");
            m_Search.RegisterValueChangedCallback(_ => RefreshFiltered());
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
            m_Tree.AddToClassList("gas-attribute-tree");
            m_Tree.selectionChanged += OnSelectionChanged;
            m_Tree.itemsChosen += OnItemsChosen;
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

            m_EmptyState = new Label();
            m_EmptyState.AddToClassList("gas-empty-state");
            listHost.Add(m_EmptyState);
            browser.Add(listHost);
            split.Add(browser);

            m_Inspector = new VisualElement();
            m_Inspector.AddToClassList("gas-attribute-inspector");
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
            string selectedPath = m_SelectedAttribute == null
                ? null
                : AssetDatabase.GetAssetPath(m_SelectedAttribute);
            m_AllAttributes.Clear();
            string[] guids = AssetDatabase.FindAssets("t:AttributeConfig");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
                    !GASLiteEditorSettings.instance.ContainsAttributePath(path))
                {
                    continue;
                }

                AttributeConfig attribute = AssetDatabase.LoadAssetAtPath<AttributeConfig>(path);
                if (attribute != null && AssetDatabase.IsMainAsset(attribute))
                {
                    m_AllAttributes.Add(attribute);
                }
            }

            m_AllAttributes.Sort((left, right) => string.Compare(
                GetDisplayName(left), GetDisplayName(right), StringComparison.OrdinalIgnoreCase));
            m_SelectedAttribute = string.IsNullOrEmpty(selectedPath)
                ? null
                : AssetDatabase.LoadAssetAtPath<AttributeConfig>(selectedPath);
            RefreshFiltered();
            RenderInspector();
        }

        internal void SelectAttribute(AttributeConfig attribute)
        {
            m_Search.SetValueWithoutNotify(string.Empty);
            m_SelectedAttribute = attribute;
            RefreshFiltered();
            RenderInspector();
        }

        private VisualElement CreateTreeItem()
        {
            var row = new VisualElement();
            row.AddToClassList("gas-resource-item");
            row.AddToClassList("gas-attribute-tree-row");
            var icon = new Image
            {
                name = "icon",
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
                if (!(row.userData is TreeNode node))
                {
                    return;
                }

                if (node.Asset != null)
                {
                    evt.menu.AppendAction("Find References", _ => m_FindReferences?.Invoke(node.Asset));
                    evt.menu.AppendAction("Delete", _ => DeleteAttribute(node.Asset));
                }
                else if (AssetDatabase.IsValidFolder(node.FolderPath))
                {
                    evt.menu.AppendAction("Create Attribute Here", _ => CreateAttribute(node.FolderPath));
                }
            }));
            row.RegisterCallback<PointerDownEvent>(evt => OnDragPointerDown(row, evt));
            row.RegisterCallback<PointerMoveEvent>(evt => OnDragPointerMove(row, evt));
            row.RegisterCallback<PointerUpEvent>(evt => CancelPendingDrag());
            row.RegisterCallback<DragUpdatedEvent>(evt => OnDragUpdated(row, evt));
            row.RegisterCallback<DragPerformEvent>(evt => OnDragPerform(row, evt));
            row.RegisterCallback<DragLeaveEvent>(_ => SetDropTarget(row, false));
            row.RegisterCallback<DragExitedEvent>(_ => SetDropTarget(row, false));
            return row;
        }

        private void BindTreeItem(VisualElement element, int index)
        {
            TreeNode node = m_Tree.GetItemDataForIndex<TreeNode>(index);
            element.userData = node;
            element.Q<Label>("label").text = node.Asset == null
                ? node.DisplayName
                : GetDisplayName(node.Asset);
            string path = node.Asset == null ? node.FolderPath : AssetDatabase.GetAssetPath(node.Asset);
            element.tooltip = path;
            element.EnableInClassList("gas-resource-group", node.IsFolder);
            Texture icon = string.IsNullOrEmpty(path) ? null : AssetDatabase.GetCachedIcon(path);
            element.Q<Image>("icon").image = icon != null
                ? icon
                : EditorGUIUtility.IconContent(node.IsFolder ? "Folder Icon" : "ScriptableObject Icon").image;
        }

        private void OnSelectionChanged(IEnumerable selection)
        {
            foreach (object item in selection)
            {
                if (item is TreeNode node && node.Asset != null)
                {
                    m_SelectedAttribute = node.Asset;
                    RenderInspector();
                    return;
                }
            }
        }

        private static void OnItemsChosen(IEnumerable selection)
        {
            foreach (object item in selection)
            {
                if (item is TreeNode node && node.Asset != null)
                {
                    Selection.activeObject = node.Asset;
                    EditorGUIUtility.PingObject(node.Asset);
                    return;
                }
            }
        }

        private void RefreshFiltered()
        {
            string filter = m_Search?.value;
            m_FilteredAttributes.Clear();
            for (int i = 0; i < m_AllAttributes.Count; i++)
            {
                AttributeConfig attribute = m_AllAttributes[i];
                string path = AssetDatabase.GetAssetPath(attribute);
                if (string.IsNullOrWhiteSpace(filter) ||
                    GetDisplayName(attribute).IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    path.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    m_FilteredAttributes.Add(attribute);
                }
            }

            List<TreeViewItemData<TreeNode>> items = BuildTreeItems();
            m_Tree.SetRootItems(items);
            m_Tree.Rebuild();
            if (!m_IsExpansionInitialized && items.Count > 0 || !string.IsNullOrWhiteSpace(filter))
            {
                m_Tree.ExpandAll();
                m_IsExpansionInitialized = true;
            }

            if (m_SelectedAttribute != null && m_FilteredAttributes.Contains(m_SelectedAttribute))
            {
                string selectedPath = AssetDatabase.GetAssetPath(m_SelectedAttribute);
                m_Tree.SetSelectionById(GetTreeId(
                    "attribute:" + AssetDatabase.AssetPathToGUID(selectedPath)));
            }

            bool hasItems = m_FilteredAttributes.Count > 0;
            m_Tree.style.display = hasItems ? DisplayStyle.Flex : DisplayStyle.None;
            int rootCount = GetValidRoots().Count;
            m_EmptyState.text = rootCount == 0
                ? "No Attribute roots configured.\nOpen Settings to add one."
                : m_AllAttributes.Count == 0
                    ? "No AttributeConfig assets found.\nUse + to create one."
                    : "No AttributeConfig matches the current search.";
            m_EmptyState.style.display = hasItems ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private List<TreeViewItemData<TreeNode>> BuildTreeItems()
        {
            List<AssetRootSetting> roots = GetValidRoots();
            var builders = new List<FolderBuilder>(roots.Count);
            for (int i = 0; i < roots.Count; i++)
            {
                builders.Add(new FolderBuilder
                {
                    DisplayName = string.IsNullOrWhiteSpace(roots[i].DisplayName)
                        ? null
                        : roots[i].DisplayName.Trim(),
                    FolderPath = roots[i].FolderPath,
                });
            }

            for (int i = 0; i < m_FilteredAttributes.Count; i++)
            {
                AttributeConfig attribute = m_FilteredAttributes[i];
                string path = AssetDatabase.GetAssetPath(attribute);
                int rootIndex = FindOwningRoot(path, roots);
                if (rootIndex >= 0)
                {
                    AddToFolder(builders[rootIndex], roots[rootIndex].FolderPath, path, attribute);
                }
            }

            var items = new List<TreeViewItemData<TreeNode>>();
            for (int i = 0; i < builders.Count; i++)
            {
                FolderBuilder builder = builders[i];
                List<TreeViewItemData<TreeNode>> children = BuildFolderChildren(builder);
                if (children.Count == 0)
                {
                    continue;
                }

                if (string.IsNullOrEmpty(builder.DisplayName))
                {
                    items.AddRange(children);
                }
                else
                {
                    items.Add(new TreeViewItemData<TreeNode>(
                        GetTreeId("root:" + builder.FolderPath),
                        new TreeNode
                        {
                            DisplayName = builder.DisplayName,
                            FolderPath = builder.FolderPath,
                        },
                        children));
                }
            }

            return items;
        }

        private static void AddToFolder(
            FolderBuilder root,
            string rootPath,
            string assetPath,
            AttributeConfig attribute)
        {
            string relativePath = assetPath.Substring(rootPath.TrimEnd('/').Length).TrimStart('/');
            string directory = Path.GetDirectoryName(relativePath)?.Replace('\\', '/');
            FolderBuilder current = root;
            if (!string.IsNullOrEmpty(directory))
            {
                string[] parts = directory.Split('/');
                string currentPath = rootPath.TrimEnd('/');
                for (int i = 0; i < parts.Length; i++)
                {
                    currentPath += "/" + parts[i];
                    if (!current.Folders.TryGetValue(parts[i], out FolderBuilder child))
                    {
                        child = new FolderBuilder { DisplayName = parts[i], FolderPath = currentPath };
                        current.Folders.Add(parts[i], child);
                    }
                    current = child;
                }
            }
            current.Assets.Add(attribute);
        }

        private List<TreeViewItemData<TreeNode>> BuildFolderChildren(FolderBuilder folder)
        {
            var children = new List<TreeViewItemData<TreeNode>>();
            foreach (KeyValuePair<string, FolderBuilder> pair in folder.Folders)
            {
                FolderBuilder child = pair.Value;
                children.Add(new TreeViewItemData<TreeNode>(
                    GetTreeId("folder:" + child.FolderPath),
                    new TreeNode { DisplayName = child.DisplayName, FolderPath = child.FolderPath },
                    BuildFolderChildren(child)));
            }

            folder.Assets.Sort((left, right) => string.Compare(
                GetDisplayName(left), GetDisplayName(right), StringComparison.OrdinalIgnoreCase));
            for (int i = 0; i < folder.Assets.Count; i++)
            {
                AttributeConfig attribute = folder.Assets[i];
                string path = AssetDatabase.GetAssetPath(attribute);
                children.Add(new TreeViewItemData<TreeNode>(
                    GetTreeId("attribute:" + AssetDatabase.AssetPathToGUID(path)),
                    new TreeNode
                    {
                        DisplayName = GetDisplayName(attribute),
                        FolderPath = Path.GetDirectoryName(path)?.Replace('\\', '/'),
                        Asset = attribute,
                    }));
            }
            return children;
        }

        private void RenderInspector()
        {
            m_Inspector.Unbind();
            m_Inspector.Clear();
            if (m_SelectedAttribute == null)
            {
                var empty = new Label("Select an AttributeConfig to edit it here.");
                empty.AddToClassList("gas-inline-empty-state");
                m_Inspector.Add(empty);
                return;
            }

            var header = new VisualElement();
            header.AddToClassList("gas-attribute-inspector-header");
            var title = new Label(GetDisplayName(m_SelectedAttribute));
            title.AddToClassList("gas-attribute-inspector-title");
            header.Add(title);
            var ping = new Button(() =>
            {
                Selection.activeObject = m_SelectedAttribute;
                EditorGUIUtility.PingObject(m_SelectedAttribute);
            }) { text = "Ping" };
            ping.AddToClassList("gas-compact-button");
            header.Add(ping);
            m_Inspector.Add(header);

            var serializedObject = new SerializedObject(m_SelectedAttribute);
            var fields = new VisualElement();
            fields.AddToClassList("gas-attribute-fields");
            fields.Add(new PropertyField(serializedObject.FindProperty("m_AttributeName"), "Name"));
            fields.Add(new PropertyField(serializedObject.FindProperty("m_DefaultBaseValue"), "Default Base Value"));
            fields.Add(new PropertyField(serializedObject.FindProperty("m_MinValue"), "Min Value"));
            fields.Add(new PropertyField(serializedObject.FindProperty("m_MaxValue"), "Max Value"));
            m_Inspector.Add(fields);

            var validation = new HelpBox(string.Empty, HelpBoxMessageType.Error);
            validation.AddToClassList("gas-attribute-validation");
            m_Inspector.Add(validation);
            fields.RegisterCallback<SerializedPropertyChangeEvent>(_ =>
            {
                if (serializedObject.targetObject == null)
                {
                    return;
                }
                EditorUtility.SetDirty(serializedObject.targetObject);
                title.text = GetDisplayName(m_SelectedAttribute);
                m_Tree.Rebuild();
                RefreshValidation(validation, serializedObject);
            });
            fields.Bind(serializedObject);
            RefreshValidation(validation, serializedObject);
        }

        private void RefreshValidation(HelpBox validation, SerializedObject serializedObject)
        {
            serializedObject.UpdateIfRequiredOrScript();
            string attributeName = serializedObject.FindProperty("m_AttributeName").stringValue;
            float defaultValue = serializedObject.FindProperty("m_DefaultBaseValue").floatValue;
            float minValue = serializedObject.FindProperty("m_MinValue").floatValue;
            float maxValue = serializedObject.FindProperty("m_MaxValue").floatValue;
            var errors = new List<string>();
            if (string.IsNullOrWhiteSpace(attributeName))
            {
                errors.Add("Name cannot be empty.");
            }
            else
            {
                for (int i = 0; i < m_AllAttributes.Count; i++)
                {
                    AttributeConfig other = m_AllAttributes[i];
                    if (other != m_SelectedAttribute && string.Equals(other.Name, attributeName, StringComparison.Ordinal))
                    {
                        errors.Add($"Name '{attributeName}' is already used by {AssetDatabase.GetAssetPath(other)}.");
                        break;
                    }
                }
            }
            if (minValue > maxValue)
            {
                errors.Add("Min Value cannot be greater than Max Value.");
            }
            if (defaultValue < minValue || defaultValue > maxValue)
            {
                errors.Add("Default Base Value must be inside the configured range.");
            }
            validation.text = string.Join("\n", errors);
            validation.style.display = errors.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void CreateAttribute()
        {
            string folder = GetSelectedFolder();
            if (string.IsNullOrEmpty(folder) &&
                !GASLiteEditorSettings.instance.TryGetDefaultAttributeRoot(out folder))
            {
                m_OpenSettings?.Invoke();
                return;
            }
            CreateAttribute(folder);
        }

        private void CreateAttribute(string preferredFolder)
        {
            string selectedPath = EditorUtility.SaveFilePanelInProject(
                "Create Attribute Config", "AttributeConfig", "asset",
                "Choose where to save the new AttributeConfig.", preferredFolder);
            if (string.IsNullOrEmpty(selectedPath))
            {
                return;
            }
            if (!GASLiteEditorSettings.instance.ContainsAttributePath(selectedPath))
            {
                EditorUtility.DisplayDialog("Create Attribute Config",
                    "Choose a location inside one of the configured Attribute roots.", "OK");
                return;
            }

            string attributeName = Path.GetFileNameWithoutExtension(selectedPath);
            string path = AssetDatabase.GenerateUniqueAssetPath(selectedPath);
            var attribute = ScriptableObject.CreateInstance<AttributeConfig>();
            attribute.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(attribute, path);
            var serializedObject = new SerializedObject(attribute);
            serializedObject.FindProperty("m_AttributeName").stringValue = attributeName;
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            m_SelectedAttribute = attribute;
            Refresh();
            Selection.activeObject = attribute;
            EditorGUIUtility.PingObject(attribute);
        }

        private void DeleteSelected()
        {
            if (m_SelectedAttribute == null)
            {
                return;
            }
            DeleteAttribute(m_SelectedAttribute);
        }

        private void DeleteAttribute(AttributeConfig attribute)
        {
            string path = AssetDatabase.GetAssetPath(attribute);
            if (string.IsNullOrEmpty(path) || !EditorUtility.DisplayDialog(
                    "Delete AttributeConfig",
                    $"Delete '{GetDisplayName(attribute)}'?\n\n{path}\n\nThis action cannot be undone.",
                    "Delete", "Cancel"))
            {
                return;
            }
            m_SelectedAttribute = null;
            if (!AssetDatabase.DeleteAsset(path))
            {
                EditorUtility.DisplayDialog("Delete AttributeConfig", $"Failed to delete:\n{path}", "OK");
            }
            Refresh();
        }

        private string GetSelectedFolder()
        {
            if (m_Tree.selectedItem is TreeNode node)
            {
                if (node.IsFolder && AssetDatabase.IsValidFolder(node.FolderPath))
                {
                    return node.FolderPath;
                }
                if (node.Asset != null)
                {
                    string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(node.Asset))?.Replace('\\', '/');
                    return AssetDatabase.IsValidFolder(folder) ? folder : null;
                }
            }
            return null;
        }

        private void OnDragPointerDown(VisualElement row, PointerDownEvent evt)
        {
            if (evt.button != 0 || !(row.userData is TreeNode node) || node.Asset == null)
            {
                CancelPendingDrag();
                return;
            }
            m_DragCandidate = node.Asset;
            m_DragSource = row;
            m_DragStartPosition = evt.position;
            m_DragPointerId = evt.pointerId;
            row.CapturePointer(evt.pointerId);
        }

        private void OnDragPointerMove(VisualElement row, PointerMoveEvent evt)
        {
            if (m_DragCandidate == null || row != m_DragSource || evt.pointerId != m_DragPointerId ||
                Vector2.Distance(evt.position, m_DragStartPosition) < DragStartDistance)
            {
                return;
            }
            AttributeConfig dragged = m_DragCandidate;
            CancelPendingDrag();
            DragAndDrop.PrepareStartDrag();
            DragAndDrop.SetGenericData(DragDataKey, dragged);
            DragAndDrop.objectReferences = new UnityEngine.Object[] { dragged };
            DragAndDrop.StartDrag(GetDisplayName(dragged));
        }

        private void CancelPendingDrag()
        {
            if (m_DragSource != null && m_DragPointerId >= 0 && m_DragSource.HasPointerCapture(m_DragPointerId))
            {
                m_DragSource.ReleasePointer(m_DragPointerId);
            }
            m_DragCandidate = null;
            m_DragSource = null;
            m_DragPointerId = -1;
        }

        private void OnDragUpdated(VisualElement row, DragUpdatedEvent evt)
        {
            bool valid = TryGetMovePaths(row, out _, out _);
            DragAndDrop.visualMode = valid ? DragAndDropVisualMode.Move : DragAndDropVisualMode.Rejected;
            SetDropTarget(row, valid);
            evt.StopPropagation();
        }

        private void OnDragPerform(VisualElement row, DragPerformEvent evt)
        {
            SetDropTarget(row, false);
            if (!TryGetMovePaths(row, out string sourcePath, out string destinationPath))
            {
                return;
            }
            AttributeConfig attribute = DragAndDrop.GetGenericData(DragDataKey) as AttributeConfig;
            if (!EditorUtility.DisplayDialog("Move AttributeConfig",
                    $"Move '{GetDisplayName(attribute)}'?\n\nFrom:\n{sourcePath}\n\nTo:\n{destinationPath}",
                    "Move", "Cancel"))
            {
                return;
            }
            DragAndDrop.AcceptDrag();
            string error = AssetDatabase.MoveAsset(sourcePath, destinationPath);
            if (!string.IsNullOrEmpty(error))
            {
                EditorUtility.DisplayDialog("Move AttributeConfig", error, "OK");
            }
            else
            {
                AssetDatabase.SaveAssets();
                Refresh();
            }
            evt.StopPropagation();
        }

        private static bool TryGetMovePaths(VisualElement row, out string sourcePath, out string destinationPath)
        {
            sourcePath = null;
            destinationPath = null;
            AttributeConfig attribute = DragAndDrop.GetGenericData(DragDataKey) as AttributeConfig;
            if (attribute == null || !(row.userData is TreeNode node))
            {
                return false;
            }
            string folder = node.FolderPath;
            if (!AssetDatabase.IsValidFolder(folder) || !GASLiteEditorSettings.instance.ContainsAttributePath(folder))
            {
                return false;
            }
            sourcePath = AssetDatabase.GetAssetPath(attribute);
            string targetPath = folder.TrimEnd('/') + "/" + Path.GetFileName(sourcePath);
            if (string.Equals(sourcePath, targetPath, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            destinationPath = AssetDatabase.GenerateUniqueAssetPath(targetPath);
            return true;
        }

        private static void SetDropTarget(VisualElement row, bool active)
        {
            row.EnableInClassList("gas-resource-drop-target", active);
        }

        private void OnUndoRedo()
        {
            if (panel != null)
            {
                Refresh();
            }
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

        private static List<AssetRootSetting> GetValidRoots()
        {
            var roots = new List<AssetRootSetting>();
            IReadOnlyList<AssetRootSetting> configured = GASLiteEditorSettings.instance.AttributeRoots;
            for (int i = 0; i < configured.Count; i++)
            {
                if (AssetDatabase.IsValidFolder(configured[i].FolderPath))
                {
                    roots.Add(configured[i]);
                }
            }
            return roots;
        }

        private static int FindOwningRoot(string assetPath, IReadOnlyList<AssetRootSetting> roots)
        {
            int selected = -1;
            int length = -1;
            for (int i = 0; i < roots.Count; i++)
            {
                if (GASLiteEditorSettings.IsPathInsideRoot(assetPath, roots[i].FolderPath) &&
                    roots[i].FolderPath.Length > length)
                {
                    selected = i;
                    length = roots[i].FolderPath.Length;
                }
            }
            return selected;
        }

        private static string GetDisplayName(AttributeConfig attribute)
        {
            return attribute != null && !string.IsNullOrWhiteSpace(attribute.Name)
                ? attribute.Name
                : attribute != null ? attribute.name : "Missing Attribute";
        }
    }
}
