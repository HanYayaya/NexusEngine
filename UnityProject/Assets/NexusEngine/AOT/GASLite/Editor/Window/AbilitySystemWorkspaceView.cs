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
    internal sealed class AbilitySystemWorkspaceView : VisualElement
    {
        private sealed class TreeNode
        {
            internal string DisplayName;
            internal string FolderPath;
            internal AbilitySystemConfig Asset;
            internal bool IsFolder => Asset == null;
        }

        private sealed class FolderBuilder
        {
            internal string DisplayName;
            internal string FolderPath;
            internal readonly SortedDictionary<string, FolderBuilder> Folders =
                new SortedDictionary<string, FolderBuilder>(StringComparer.OrdinalIgnoreCase);
            internal readonly List<AbilitySystemConfig> Assets = new List<AbilitySystemConfig>();
        }

        private const string DragDataKey = "GASLite.AbilitySystemConfig.DragData";
        private const float DragStartDistance = 5f;

        private readonly Action m_OpenSettings;
        private readonly Action<AbilitySystemConfig> m_FindReferences;
        private readonly List<AbilitySystemConfig> m_AllConfigs = new List<AbilitySystemConfig>();
        private readonly List<AbilitySystemConfig> m_FilteredConfigs = new List<AbilitySystemConfig>();
        private readonly Dictionary<string, int> m_TreeIds =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly TreeView m_Tree;
        private readonly ToolbarSearchField m_Search;
        private readonly Label m_EmptyState;
        private readonly VisualElement m_Inspector;
        private int m_NextTreeId = 1;
        private bool m_IsExpansionInitialized;
        private AbilitySystemConfig m_SelectedConfig;
        private AbilitySystemConfig m_DragCandidate;
        private VisualElement m_DragSource;
        private Vector2 m_DragStartPosition;
        private int m_DragPointerId = -1;

        internal AbilitySystemWorkspaceView(
            Action openSettings,
            Action<AbilitySystemConfig> findReferences)
        {
            m_OpenSettings = openSettings;
            m_FindReferences = findReferences;
            AddToClassList("gas-ability-system-workspace");

            var split = new TwoPaneSplitView(0, 250f, TwoPaneSplitViewOrientation.Horizontal);
            split.AddToClassList("gas-attribute-split");

            var browser = new VisualElement();
            browser.AddToClassList("gas-attribute-browser");
            var header = new VisualElement();
            header.AddToClassList("gas-attribute-browser-header");
            var title = new Label("Ability Systems");
            title.AddToClassList("gas-attribute-browser-title");
            header.Add(title);

            var deleteButton = new Button(DeleteSelected)
            {
                text = "−",
                tooltip = "Delete selected Ability System template",
            };
            deleteButton.AddToClassList("gas-shelf-add");
            header.Add(deleteButton);

            var addButton = new Button(CreateConfig)
            {
                text = "+",
                tooltip = "Create Ability System template",
            };
            addButton.AddToClassList("gas-shelf-add");
            header.Add(addButton);
            browser.Add(header);

            m_Search = new ToolbarSearchField { tooltip = "Search Ability System templates" };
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
            string selectedPath = m_SelectedConfig == null
                ? null
                : AssetDatabase.GetAssetPath(m_SelectedConfig);
            m_AllConfigs.Clear();
            string[] guids = AssetDatabase.FindAssets("t:AbilitySystemConfig");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
                    !GASLiteEditorSettings.instance.ContainsAbilitySystemPath(path))
                {
                    continue;
                }

                AbilitySystemConfig config = AssetDatabase.LoadAssetAtPath<AbilitySystemConfig>(path);
                if (config != null && AssetDatabase.IsMainAsset(config))
                {
                    m_AllConfigs.Add(config);
                }
            }

            m_AllConfigs.Sort((left, right) => string.Compare(
                GetDisplayName(left), GetDisplayName(right), StringComparison.OrdinalIgnoreCase));
            m_SelectedConfig = string.IsNullOrEmpty(selectedPath)
                ? null
                : AssetDatabase.LoadAssetAtPath<AbilitySystemConfig>(selectedPath);
            RefreshFiltered();
            RenderInspector();
        }

        internal void SelectConfig(AbilitySystemConfig config)
        {
            m_Search.SetValueWithoutNotify(string.Empty);
            m_SelectedConfig = config;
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
                    evt.menu.AppendAction("Delete", _ => DeleteConfig(node.Asset));
                }
                else if (AssetDatabase.IsValidFolder(node.FolderPath))
                {
                    evt.menu.AppendAction("Create Ability System Here", _ => CreateConfig(node.FolderPath));
                }
            }));
            row.RegisterCallback<PointerDownEvent>(evt => OnDragPointerDown(row, evt));
            row.RegisterCallback<PointerMoveEvent>(evt => OnDragPointerMove(row, evt));
            row.RegisterCallback<PointerUpEvent>(_ => CancelPendingDrag());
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
                    m_SelectedConfig = node.Asset;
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
            m_FilteredConfigs.Clear();
            for (int i = 0; i < m_AllConfigs.Count; i++)
            {
                AbilitySystemConfig config = m_AllConfigs[i];
                string path = AssetDatabase.GetAssetPath(config);
                if (string.IsNullOrWhiteSpace(filter) ||
                    GetDisplayName(config).IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    path.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    m_FilteredConfigs.Add(config);
                }
            }

            List<TreeViewItemData<TreeNode>> items = BuildTreeItems();
            m_Tree.SetRootItems(items);
            m_Tree.Rebuild();
            if ((!m_IsExpansionInitialized && items.Count > 0) || !string.IsNullOrWhiteSpace(filter))
            {
                m_Tree.ExpandAll();
                m_IsExpansionInitialized = true;
            }

            if (m_SelectedConfig != null && m_FilteredConfigs.Contains(m_SelectedConfig))
            {
                string selectedPath = AssetDatabase.GetAssetPath(m_SelectedConfig);
                m_Tree.SetSelectionById(GetTreeId(
                    "ability-system:" + AssetDatabase.AssetPathToGUID(selectedPath)));
            }

            bool hasItems = m_FilteredConfigs.Count > 0;
            m_Tree.style.display = hasItems ? DisplayStyle.Flex : DisplayStyle.None;
            int rootCount = GetValidRoots().Count;
            m_EmptyState.text = rootCount == 0
                ? "No Ability System roots configured.\nOpen Settings to add one."
                : m_AllConfigs.Count == 0
                    ? "No AbilitySystemConfig assets found.\nUse + to create one."
                    : "No AbilitySystemConfig matches the current search.";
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

            for (int i = 0; i < m_FilteredConfigs.Count; i++)
            {
                AbilitySystemConfig config = m_FilteredConfigs[i];
                string path = AssetDatabase.GetAssetPath(config);
                int rootIndex = FindOwningRoot(path, roots);
                if (rootIndex >= 0)
                {
                    AddToFolder(builders[rootIndex], roots[rootIndex].FolderPath, path, config);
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
                        new TreeNode { DisplayName = builder.DisplayName, FolderPath = builder.FolderPath },
                        children));
                }
            }
            return items;
        }

        private static void AddToFolder(
            FolderBuilder root,
            string rootPath,
            string assetPath,
            AbilitySystemConfig config)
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
            current.Assets.Add(config);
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
                AbilitySystemConfig config = folder.Assets[i];
                string path = AssetDatabase.GetAssetPath(config);
                children.Add(new TreeViewItemData<TreeNode>(
                    GetTreeId("ability-system:" + AssetDatabase.AssetPathToGUID(path)),
                    new TreeNode
                    {
                        DisplayName = GetDisplayName(config),
                        FolderPath = Path.GetDirectoryName(path)?.Replace('\\', '/'),
                        Asset = config,
                    }));
            }
            return children;
        }

        private void RenderInspector()
        {
            m_Inspector.Unbind();
            m_Inspector.Clear();
            if (m_SelectedConfig == null)
            {
                var empty = new Label("Select an AbilitySystemConfig to edit it here.");
                empty.AddToClassList("gas-inline-empty-state");
                m_Inspector.Add(empty);
                return;
            }

            var header = new VisualElement();
            header.AddToClassList("gas-attribute-inspector-header");
            var title = new Label(GetDisplayName(m_SelectedConfig));
            title.AddToClassList("gas-attribute-inspector-title");
            header.Add(title);
            var ping = new Button(() =>
            {
                Selection.activeObject = m_SelectedConfig;
                EditorGUIUtility.PingObject(m_SelectedConfig);
            }) { text = "Ping" };
            ping.AddToClassList("gas-compact-button");
            header.Add(ping);
            m_Inspector.Add(header);

            var serializedObject = new SerializedObject(m_SelectedConfig);
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("gas-ability-system-inspector-scroll");
            scroll.Add(new PropertyField(serializedObject.FindProperty("m_DebugName"), "Name"));
            scroll.Add(new PropertyField(serializedObject.FindProperty("m_Attributes"), "Attributes"));
            scroll.Add(new PropertyField(serializedObject.FindProperty("m_InitialTags"), "Initial Tags"));
            var validation = new HelpBox(string.Empty, HelpBoxMessageType.Error);
            validation.AddToClassList("gas-attribute-validation");
            scroll.Add(validation);
            scroll.RegisterCallback<SerializedPropertyChangeEvent>(_ =>
            {
                if (serializedObject.targetObject == null)
                {
                    return;
                }

                EditorUtility.SetDirty(serializedObject.targetObject);
                title.text = GetDisplayName(m_SelectedConfig);
                m_Tree.Rebuild();
                RefreshValidation(validation, serializedObject);
            });
            scroll.Bind(serializedObject);
            RefreshValidation(validation, serializedObject);
            m_Inspector.Add(scroll);
        }

        private static void RefreshValidation(
            HelpBox validation,
            SerializedObject serializedObject)
        {
            serializedObject.UpdateIfRequiredOrScript();
            var errors = new List<string>();
            if (string.IsNullOrWhiteSpace(
                    serializedObject.FindProperty("m_DebugName").stringValue))
            {
                errors.Add("Name cannot be empty.");
            }

            SerializedProperty attributes = serializedObject.FindProperty("m_Attributes");
            var attributeIds = new HashSet<int>();
            for (int i = 0; i < attributes.arraySize; i++)
            {
                UnityEngine.Object attribute = attributes.GetArrayElementAtIndex(i).objectReferenceValue;
                if (attribute == null)
                {
                    errors.Add($"Attributes[{i}] is not assigned.");
                }
                else if (!attributeIds.Add(attribute.GetInstanceID()))
                {
                    errors.Add($"Attributes[{i}] is duplicated.");
                }
            }

            GameplayTagConfig tagConfig = GASLiteEditorSettings.instance.GameplayTagConfig;
            var registeredTags = new HashSet<long>();
            if (tagConfig != null)
            {
                for (int i = 0; i < tagConfig.Tags.Count; i++)
                {
                    registeredTags.Add(tagConfig.Tags[i].Tag.Id);
                }
            }

            SerializedProperty tags = serializedObject.FindProperty("m_InitialTags");
            var tagIds = new HashSet<long>();
            for (int i = 0; i < tags.arraySize; i++)
            {
                long id = tags.GetArrayElementAtIndex(i)
                    .FindPropertyRelative("m_Id").longValue;
                if (id == 0)
                {
                    errors.Add($"Initial Tags[{i}] is not assigned.");
                }
                else if (!tagIds.Add(id))
                {
                    errors.Add($"Initial Tags[{i}] is duplicated.");
                }
                else if (!registeredTags.Contains(id))
                {
                    errors.Add($"Initial Tags[{i}] is not registered in the project Tag Config.");
                }
            }

            validation.text = string.Join("\n", errors);
            validation.style.display = errors.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void CreateConfig()
        {
            string folder = GetSelectedFolder();
            if (string.IsNullOrEmpty(folder) &&
                !GASLiteEditorSettings.instance.TryGetDefaultAbilitySystemRoot(out folder))
            {
                m_OpenSettings?.Invoke();
                return;
            }
            CreateConfig(folder);
        }

        private void CreateConfig(string preferredFolder)
        {
            string selectedPath = EditorUtility.SaveFilePanelInProject(
                "Create Ability System Config",
                "AbilitySystemConfig",
                "asset",
                "Choose where to save the new AbilitySystemConfig.",
                preferredFolder);
            if (string.IsNullOrEmpty(selectedPath))
            {
                return;
            }
            if (!GASLiteEditorSettings.instance.ContainsAbilitySystemPath(selectedPath))
            {
                EditorUtility.DisplayDialog(
                    "Create Ability System Config",
                    "Choose a location inside one of the configured Ability System roots.",
                    "OK");
                return;
            }

            string path = AssetDatabase.GenerateUniqueAssetPath(selectedPath);
            var config = ScriptableObject.CreateInstance<AbilitySystemConfig>();
            config.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(config, path);
            var serializedObject = new SerializedObject(config);
            serializedObject.FindProperty("m_DebugName").stringValue = config.name;
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            m_SelectedConfig = config;
            Refresh();
            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);
        }

        private void DeleteSelected()
        {
            if (m_SelectedConfig != null)
            {
                DeleteConfig(m_SelectedConfig);
            }
        }

        private void DeleteConfig(AbilitySystemConfig config)
        {
            string path = AssetDatabase.GetAssetPath(config);
            if (string.IsNullOrEmpty(path) || !EditorUtility.DisplayDialog(
                    "Delete AbilitySystemConfig",
                    $"Delete '{GetDisplayName(config)}'?\n\n{path}\n\nThis action cannot be undone.",
                    "Delete",
                    "Cancel"))
            {
                return;
            }

            m_SelectedConfig = null;
            if (!AssetDatabase.DeleteAsset(path))
            {
                EditorUtility.DisplayDialog(
                    "Delete AbilitySystemConfig",
                    $"Failed to delete:\n{path}",
                    "OK");
            }
            Refresh();
        }

        private string GetSelectedFolder()
        {
            if (!(m_Tree.selectedItem is TreeNode node))
            {
                return null;
            }
            if (node.IsFolder && AssetDatabase.IsValidFolder(node.FolderPath))
            {
                return node.FolderPath;
            }
            if (node.Asset == null)
            {
                return null;
            }

            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(node.Asset))?.Replace('\\', '/');
            return AssetDatabase.IsValidFolder(folder) ? folder : null;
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

            AbilitySystemConfig dragged = m_DragCandidate;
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

            AbilitySystemConfig config = DragAndDrop.GetGenericData(DragDataKey) as AbilitySystemConfig;
            if (!EditorUtility.DisplayDialog(
                    "Move AbilitySystemConfig",
                    $"Move '{GetDisplayName(config)}'?\n\nFrom:\n{sourcePath}\n\nTo:\n{destinationPath}",
                    "Move",
                    "Cancel"))
            {
                return;
            }

            DragAndDrop.AcceptDrag();
            string error = AssetDatabase.MoveAsset(sourcePath, destinationPath);
            if (!string.IsNullOrEmpty(error))
            {
                EditorUtility.DisplayDialog("Move AbilitySystemConfig", error, "OK");
            }
            else
            {
                AssetDatabase.SaveAssets();
                Refresh();
            }
            evt.StopPropagation();
        }

        private static bool TryGetMovePaths(
            VisualElement row,
            out string sourcePath,
            out string destinationPath)
        {
            sourcePath = null;
            destinationPath = null;
            AbilitySystemConfig config = DragAndDrop.GetGenericData(DragDataKey) as AbilitySystemConfig;
            if (config == null || !(row.userData is TreeNode node))
            {
                return false;
            }

            string folder = node.FolderPath;
            if (!AssetDatabase.IsValidFolder(folder) ||
                !GASLiteEditorSettings.instance.ContainsAbilitySystemPath(folder))
            {
                return false;
            }

            sourcePath = AssetDatabase.GetAssetPath(config);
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
            IReadOnlyList<AssetRootSetting> configured = GASLiteEditorSettings.instance.AbilitySystemRoots;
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

        private void OnUndoRedo()
        {
            if (panel != null)
            {
                Refresh();
            }
        }

        private static string GetDisplayName(AbilitySystemConfig config)
        {
            return config != null && !string.IsNullOrWhiteSpace(config.DebugName)
                ? config.DebugName
                : config != null ? config.name : "Missing Ability System";
        }
    }
}
