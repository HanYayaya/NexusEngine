using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GameLogic.Combat.GAS.Editor
{
    internal sealed class GASLiteEditorWindow : EditorWindow
    {
        private sealed class AssetTreeNode<TAsset>
            where TAsset : Object
        {
            internal string DisplayName;
            internal string FolderPath;
            internal TAsset Asset;
            internal bool IsVirtualGroup;

            internal bool IsFolder => Asset == null;
        }

        private sealed class AssetFolderBuilder<TAsset>
            where TAsset : Object
        {
            internal string DisplayName;
            internal string FolderPath;
            internal readonly SortedDictionary<string, AssetFolderBuilder<TAsset>>
                Folders = new SortedDictionary<string, AssetFolderBuilder<TAsset>>(
                    StringComparer.OrdinalIgnoreCase);
            internal readonly List<TAsset> Assets = new List<TAsset>();
        }

        private const string StyleSheetPath =
            "Assets/GameScripts/GASLite/Editor/Window/GASLiteEditorWindow.uss";

        private const string AbilityDragDataKey =
            "GASLite.AbilityConfig.DragData";

        private const string GameplayEffectDragDataKey =
            "GASLite.GameplayEffectConfig.DragData";

        private const float AbilityDragStartDistance = 5f;

        private readonly List<AbilityConfig> m_AllAbilities =
            new List<AbilityConfig>();
        private readonly List<AbilityConfig> m_FilteredAbilities =
            new List<AbilityConfig>();
        private readonly List<GameplayEffectConfig> m_AllGameplayEffects =
            new List<GameplayEffectConfig>();
        private readonly List<GameplayEffectConfig> m_FilteredGameplayEffects =
            new List<GameplayEffectConfig>();
        private readonly List<Object> m_OpenDocuments =
            new List<Object>();
        private readonly Dictionary<string, int> m_AbilityTreeIds =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> m_GameplayEffectTreeIds =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        private TreeView m_AbilityTree;
        private Label m_AbilityEmptyState;
        private ToolbarSearchField m_AbilitySearch;
        private TreeView m_GameplayEffectTree;
        private Label m_GameplayEffectEmptyState;
        private ToolbarSearchField m_GameplayEffectSearch;
        private ToolbarSearchField m_GlobalSearch;
        private VisualElement m_DocumentTabs;
        private Label m_Breadcrumb;
        private VisualElement m_DocumentContent;
        private AbilitySystemWorkspaceView m_AbilitySystemWorkspace;
        private AttributeWorkspaceView m_AttributeWorkspace;
        private GameplayTagWorkspaceView m_GameplayTagWorkspace;
        private ReferencesWorkspaceView m_ReferencesWorkspace;
        private Object m_ActiveDocument;
        private bool m_IsAbilitySystemWorkspaceOpen;
        private bool m_IsAbilitySystemWorkspaceActive;
        private bool m_IsAttributeWorkspaceOpen;
        private bool m_IsAttributeWorkspaceActive;
        private bool m_IsGameplayTagWorkspaceOpen;
        private bool m_IsGameplayTagWorkspaceActive;
        private bool m_IsReferencesWorkspaceOpen;
        private bool m_IsReferencesWorkspaceActive;
        private bool m_IsAssetMutationInProgress;
        private bool m_IsAbilityTreeExpansionInitialized;
        private bool m_IsGameplayEffectTreeExpansionInitialized;
        private int m_NextAbilityTreeId = 1;
        private int m_NextGameplayEffectTreeId = 1;
        private int m_UnassignedTreeId = -1;
        private int m_UnassignedGameplayEffectTreeId = -1;
        private AbilityConfig m_AbilityDragCandidate;
        private VisualElement m_AbilityDragSource;
        private Vector2 m_AbilityDragStartPosition;
        private int m_AbilityDragPointerId = -1;
        private GameplayEffectConfig m_GameplayEffectDragCandidate;
        private VisualElement m_GameplayEffectDragSource;
        private Vector2 m_GameplayEffectDragStartPosition;
        private int m_GameplayEffectDragPointerId = -1;

        [MenuItem("Window/GASLite/GASLite Editor")]
        private static void OpenWindow()
        {
            GASLiteEditorWindow window = GetWindow<GASLiteEditorWindow>();
            window.titleContent = new GUIContent("GASLite");
            window.minSize = new Vector2(900f, 560f);
            window.Show();
        }

        private void OnEnable()
        {
            EditorApplication.projectChanged -= OnProjectChanged;
            EditorApplication.projectChanged += OnProjectChanged;
            GASLiteEditorSettings.Changed -= OnSettingsChanged;
            GASLiteEditorSettings.Changed += OnSettingsChanged;
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= OnProjectChanged;
            GASLiteEditorSettings.Changed -= OnSettingsChanged;
        }

        public void CreateGUI()
        {
            m_IsAbilityTreeExpansionInitialized = false;
            m_IsGameplayEffectTreeExpansionInitialized = false;
            rootVisualElement.Clear();
            rootVisualElement.AddToClassList("gas-root");

            StyleSheet styleSheet =
                AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleSheetPath);
            if (styleSheet != null)
            {
                rootVisualElement.styleSheets.Add(styleSheet);
            }

            rootVisualElement.Add(CreateTopToolbar());
            rootVisualElement.Add(CreateWorkspace());

            RefreshAssets();
            ActivateDocument(null);
        }

        private VisualElement CreateTopToolbar()
        {
            var toolbar = new Toolbar();
            toolbar.AddToClassList("gas-top-toolbar");

            var title = new Label("GASLite");
            title.AddToClassList("gas-title");
            toolbar.Add(title);

            toolbar.Add(CreateTopModuleButton(
                "ASC",
                "Open the Ability System template editor",
                ActivateAbilitySystemWorkspace));

            toolbar.Add(CreateTopModuleButton(
                "Attributes",
                "Open the Attribute editor",
                ActivateAttributeWorkspace));

            toolbar.Add(CreateTopModuleButton(
                "Tags",
                "Open the Gameplay Tag editor",
                ActivateGameplayTagWorkspace));

            toolbar.Add(CreateTopModuleButton(
                "References",
                "Open the GAS reference browser",
                ActivateReferencesWorkspace));

            toolbar.Add(CreateTopModuleButton(
                "Settings",
                "Open GASLite settings",
                OpenSettingsDocument));

            var spacer = new VisualElement();
            spacer.AddToClassList("gas-toolbar-spacer");
            toolbar.Add(spacer);

            m_GlobalSearch = new ToolbarSearchField
            {
                tooltip = "Search all GAS resources",
            };
            m_GlobalSearch.AddToClassList("gas-global-search");
            m_GlobalSearch.RegisterValueChangedCallback(_ =>
                RefreshFilteredResources());
            toolbar.Add(m_GlobalSearch);

            return toolbar;
        }

        private VisualElement CreateWorkspace()
        {
            var mainSplit = new TwoPaneSplitView(
                0,
                230f,
                TwoPaneSplitViewOrientation.Horizontal);
            mainSplit.AddToClassList("gas-workspace");
            mainSplit.Add(CreateAbilityShelf());

            var centerAndRight = new TwoPaneSplitView(
                1,
                260f,
                TwoPaneSplitViewOrientation.Horizontal);
            centerAndRight.Add(CreateDocumentWorkspace());
            centerAndRight.Add(CreateGameplayEffectShelf());
            mainSplit.Add(centerAndRight);
            return mainSplit;
        }

        private VisualElement CreateAbilityShelf()
        {
            var shelf = CreateShelf(
                "Abilities",
                CreateAbilityAsset,
                DeleteSelectedAbility);

            m_AbilitySearch = new ToolbarSearchField
            {
                tooltip = "Search abilities",
            };
            m_AbilitySearch.AddToClassList("gas-shelf-search");
            m_AbilitySearch.RegisterValueChangedCallback(_ =>
                RefreshFilteredAbilities());
            shelf.Add(m_AbilitySearch);

            var listHost = new VisualElement();
            listHost.AddToClassList("gas-list-host");

            m_AbilityTree = new TreeView
            {
                fixedItemHeight = 26f,
                selectionType = SelectionType.Single,
                showBorder = false,
                showAlternatingRowBackgrounds =
                    AlternatingRowBackground.None,
                makeItem = CreateAbilityItem,
                bindItem = BindAbilityItem,
            };
            m_AbilityTree.AddToClassList("gas-resource-list");
            m_AbilityTree.AddToClassList("gas-ability-tree");
            m_AbilityTree.selectionChanged += OnAbilitySelectionChanged;
            m_AbilityTree.itemsChosen += OnAbilityItemsChosen;
            m_AbilityTree.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Delete)
                {
                    return;
                }

                DeleteSelectedAbility();
                evt.StopPropagation();
            });
            listHost.Add(m_AbilityTree);

            m_AbilityEmptyState = CreateEmptyState(
                "No AbilityConfig assets found.\nUse + to create one.");
            listHost.Add(m_AbilityEmptyState);
            shelf.Add(listHost);
            return shelf;
        }

        private VisualElement CreateGameplayEffectShelf()
        {
            var shelf = CreateShelf(
                "Gameplay Effects",
                CreateGameplayEffectAsset,
                DeleteSelectedGameplayEffect);

            m_GameplayEffectSearch = new ToolbarSearchField
            {
                tooltip = "Search gameplay effects",
            };
            m_GameplayEffectSearch.AddToClassList("gas-shelf-search");
            m_GameplayEffectSearch.RegisterValueChangedCallback(_ =>
                RefreshFilteredGameplayEffects());
            shelf.Add(m_GameplayEffectSearch);

            var listHost = new VisualElement();
            listHost.AddToClassList("gas-list-host");

            m_GameplayEffectTree = new TreeView
            {
                fixedItemHeight = 26f,
                selectionType = SelectionType.Single,
                showBorder = false,
                showAlternatingRowBackgrounds = AlternatingRowBackground.None,
                makeItem = CreateGameplayEffectItem,
                bindItem = BindGameplayEffectItem,
            };
            m_GameplayEffectTree.AddToClassList("gas-resource-list");
            m_GameplayEffectTree.AddToClassList("gas-ability-tree");
            m_GameplayEffectTree.AddToClassList("gas-gameplay-effect-tree");
            m_GameplayEffectTree.selectionChanged +=
                OnGameplayEffectSelectionChanged;
            m_GameplayEffectTree.itemsChosen += OnGameplayEffectItemsChosen;
            m_GameplayEffectTree.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Delete)
                {
                    return;
                }

                DeleteSelectedGameplayEffect();
                evt.StopPropagation();
            });
            listHost.Add(m_GameplayEffectTree);

            m_GameplayEffectEmptyState = CreateEmptyState(
                "No GameplayEffectConfig assets found.\nUse + to create one.");
            listHost.Add(m_GameplayEffectEmptyState);
            shelf.Add(listHost);
            return shelf;
        }

        private VisualElement CreateDocumentWorkspace()
        {
            var workspace = new VisualElement();
            workspace.AddToClassList("gas-document-workspace");

            m_DocumentTabs = new VisualElement();
            m_DocumentTabs.AddToClassList("gas-document-tabs");
            workspace.Add(m_DocumentTabs);

            m_Breadcrumb = new Label("Home");
            m_Breadcrumb.AddToClassList("gas-breadcrumb");
            workspace.Add(m_Breadcrumb);

            m_DocumentContent = new VisualElement();
            m_DocumentContent.AddToClassList("gas-document-content");
            workspace.Add(m_DocumentContent);
            return workspace;
        }

        private static VisualElement CreateShelf(
            string title,
            Action onCreate,
            Action onDelete = null)
        {
            var shelf = new VisualElement();
            shelf.AddToClassList("gas-shelf");

            var header = new VisualElement();
            header.AddToClassList("gas-shelf-header");

            var label = new Label(title);
            label.AddToClassList("gas-shelf-title");
            header.Add(label);

            if (onDelete != null)
            {
                var deleteButton = new Button(onDelete)
                {
                    text = "−",
                    tooltip = $"Delete selected {title}",
                };
                deleteButton.AddToClassList("gas-shelf-add");
                header.Add(deleteButton);
            }

            if (onCreate != null)
            {
                var addButton = new Button(onCreate)
                {
                    text = "+",
                    tooltip = $"Create {title}",
                };
                addButton.AddToClassList("gas-shelf-add");
                header.Add(addButton);
            }

            shelf.Add(header);
            return shelf;
        }

        private VisualElement CreateAbilityItem()
        {
            var row = new VisualElement();
            row.AddToClassList("gas-resource-item");
            row.AddToClassList("gas-ability-tree-row");

            var icon = new Image
            {
                name = "ability-tree-icon",
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore,
            };
            icon.AddToClassList("gas-ability-tree-icon");
            row.Add(icon);

            var label = new Label
            {
                name = "ability-tree-label",
                pickingMode = PickingMode.Ignore,
            };
            label.AddToClassList("gas-ability-tree-label");
            row.Add(label);

            row.AddManipulator(new ContextualMenuManipulator(evt =>
            {
                if (!(row.userData is AssetTreeNode<AbilityConfig> node))
                {
                    return;
                }

                if (node.Asset != null)
                {
                    evt.menu.AppendAction(
                        "Find References",
                        _ => OpenReferencesObject(node.Asset));
                    evt.menu.AppendAction(
                        "Delete",
                        _ => DeleteAbilityAsset(node.Asset));
                }
                else if (AssetDatabase.IsValidFolder(node.FolderPath))
                {
                    evt.menu.AppendAction(
                        "Create Ability Here",
                        _ => CreateAbilityAsset(node.FolderPath));
                }
            }));
            row.RegisterCallback<PointerDownEvent>(evt =>
                OnAbilityDragPointerDown(row, evt));
            row.RegisterCallback<PointerMoveEvent>(evt =>
                OnAbilityDragPointerMove(row, evt));
            row.RegisterCallback<PointerUpEvent>(evt =>
                OnAbilityDragPointerUp(row, evt));
            row.RegisterCallback<DragUpdatedEvent>(evt =>
                OnAbilityDragUpdated(row, evt));
            row.RegisterCallback<DragPerformEvent>(evt =>
                OnAbilityDragPerform(row, evt));
            row.RegisterCallback<DragLeaveEvent>(_ =>
                SetAbilityDropTarget(row, false));
            row.RegisterCallback<DragExitedEvent>(_ =>
                SetAbilityDropTarget(row, false));
            return row;
        }

        private VisualElement CreateGameplayEffectItem()
        {
            var row = new VisualElement();
            row.AddToClassList("gas-resource-item");
            row.AddToClassList("gas-gameplay-effect-row");

            var icon = new Image
            {
                name = "icon",
                image = EditorGUIUtility.IconContent("ScriptableObject Icon").image,
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore,
            };
            icon.AddToClassList("gas-ability-tree-icon");
            row.Add(icon);

            var label = new Label
            {
                name = "label",
                pickingMode = PickingMode.Ignore,
            };
            label.AddToClassList("gas-ability-tree-label");
            row.Add(label);

            row.AddManipulator(new ContextualMenuManipulator(evt =>
            {
                if (!(row.userData is
                      AssetTreeNode<GameplayEffectConfig> node))
                {
                    return;
                }

                if (node.Asset != null)
                {
                    evt.menu.AppendAction(
                        "Find References",
                        _ => OpenReferencesObject(node.Asset));
                    evt.menu.AppendAction(
                        "Delete",
                        _ => DeleteGameplayEffectAsset(node.Asset));
                }
                else if (AssetDatabase.IsValidFolder(node.FolderPath))
                {
                    evt.menu.AppendAction(
                        "Create Gameplay Effect Here",
                        _ => CreateGameplayEffectAsset(node.FolderPath));
                }
            }));
            row.RegisterCallback<PointerDownEvent>(evt =>
                OnGameplayEffectDragPointerDown(row, evt));
            row.RegisterCallback<PointerMoveEvent>(evt =>
                OnGameplayEffectDragPointerMove(row, evt));
            row.RegisterCallback<PointerUpEvent>(evt =>
                OnGameplayEffectDragPointerUp(row, evt));
            row.RegisterCallback<DragUpdatedEvent>(evt =>
                OnGameplayEffectDragUpdated(row, evt));
            row.RegisterCallback<DragPerformEvent>(evt =>
                OnGameplayEffectDragPerform(row, evt));
            row.RegisterCallback<DragLeaveEvent>(_ =>
                SetGameplayEffectDropTarget(row, false));
            row.RegisterCallback<DragExitedEvent>(_ =>
                SetGameplayEffectDropTarget(row, false));
            return row;
        }

        private void BindGameplayEffectItem(VisualElement element, int index)
        {
            AssetTreeNode<GameplayEffectConfig> node =
                m_GameplayEffectTree.GetItemDataForIndex<
                    AssetTreeNode<GameplayEffectConfig>>(index);
            element.userData = node;
            element.Q<Label>("label").text = node.DisplayName;
            element.tooltip = node.IsVirtualGroup
                ? "GameplayEffectConfig assets outside configured roots"
                : node.Asset != null
                    ? AssetDatabase.GetAssetPath(node.Asset)
                    : node.FolderPath;
            element.EnableInClassList("gas-resource-group", node.IsFolder);
            element.EnableInClassList(
                "gas-resource-unassigned",
                node.IsVirtualGroup);

            string path = node.Asset != null
                ? AssetDatabase.GetAssetPath(node.Asset)
                : node.FolderPath;
            Texture icon = string.IsNullOrEmpty(path)
                ? null
                : AssetDatabase.GetCachedIcon(path);
            element.Q<Image>("icon").image = icon != null
                ? icon
                : EditorGUIUtility.IconContent(
                    node.IsFolder
                        ? "Folder Icon"
                        : "ScriptableObject Icon").image;
        }

        private void OnGameplayEffectSelectionChanged(IEnumerable selection)
        {
            foreach (object item in selection)
            {
                if (item is AssetTreeNode<GameplayEffectConfig> node &&
                    node.Asset != null)
                {
                    OpenDocument(node.Asset);
                    return;
                }
            }
        }

        private void OnGameplayEffectItemsChosen(IEnumerable selection)
        {
            foreach (object item in selection)
            {
                if (item is AssetTreeNode<GameplayEffectConfig> node &&
                    node.Asset != null)
                {
                    OpenDocument(node.Asset);
                    EditorGUIUtility.PingObject(node.Asset);
                    return;
                }
            }
        }

        private void OnAbilityDragPointerDown(
            VisualElement row,
            PointerDownEvent evt)
        {
            if (evt.button != 0 ||
                !(row.userData is AssetTreeNode<AbilityConfig> node) ||
                node.Asset == null)
            {
                return;
            }

            CancelPendingAbilityDrag();
            m_AbilityDragCandidate = node.Asset;
            m_AbilityDragSource = row;
            m_AbilityDragStartPosition = evt.position;
            m_AbilityDragPointerId = evt.pointerId;
            row.CapturePointer(evt.pointerId);
        }

        private void OnAbilityDragPointerMove(
            VisualElement row,
            PointerMoveEvent evt)
        {
            if (m_AbilityDragCandidate == null ||
                m_AbilityDragSource != row ||
                m_AbilityDragPointerId != evt.pointerId)
            {
                return;
            }

            var currentPosition = new Vector2(
                evt.position.x,
                evt.position.y);
            Vector2 delta = currentPosition - m_AbilityDragStartPosition;
            if (delta.sqrMagnitude <
                AbilityDragStartDistance * AbilityDragStartDistance)
            {
                return;
            }

            AbilityConfig ability = m_AbilityDragCandidate;
            CancelPendingAbilityDrag();

            DragAndDrop.PrepareStartDrag();
            DragAndDrop.objectReferences = new Object[] { ability };
            DragAndDrop.SetGenericData(AbilityDragDataKey, ability);
            DragAndDrop.StartDrag($"Move {GetAbilityDisplayName(ability)}");
            evt.StopPropagation();
        }

        private void OnAbilityDragPointerUp(
            VisualElement row,
            PointerUpEvent evt)
        {
            if (m_AbilityDragSource == row &&
                m_AbilityDragPointerId == evt.pointerId)
            {
                CancelPendingAbilityDrag();
            }
        }

        private void CancelPendingAbilityDrag()
        {
            if (m_AbilityDragSource != null &&
                m_AbilityDragPointerId >= 0 &&
                m_AbilityDragSource.HasPointerCapture(
                    m_AbilityDragPointerId))
            {
                m_AbilityDragSource.ReleasePointer(
                    m_AbilityDragPointerId);
            }

            m_AbilityDragCandidate = null;
            m_AbilityDragSource = null;
            m_AbilityDragPointerId = -1;
        }

        private void OnAbilityDragUpdated(
            VisualElement row,
            DragUpdatedEvent evt)
        {
            AbilityConfig ability = GetDraggedAbility();
            AssetTreeNode<AbilityConfig> target =
                row.userData as AssetTreeNode<AbilityConfig>;
            bool canMove = TryGetAbilityMovePaths(
                ability,
                target,
                out _,
                out _);
            SetAbilityDropTarget(row, canMove);
            DragAndDrop.visualMode = canMove
                ? DragAndDropVisualMode.Move
                : DragAndDropVisualMode.Rejected;
            evt.StopPropagation();
        }

        private void OnAbilityDragPerform(
            VisualElement row,
            DragPerformEvent evt)
        {
            SetAbilityDropTarget(row, false);
            AbilityConfig ability = GetDraggedAbility();
            AssetTreeNode<AbilityConfig> target =
                row.userData as AssetTreeNode<AbilityConfig>;
            if (!TryGetAbilityMovePaths(
                    ability,
                    target,
                    out string sourcePath,
                    out string destinationPath))
            {
                return;
            }

            DragAndDrop.AcceptDrag();
            DragAndDrop.SetGenericData(AbilityDragDataKey, null);
            evt.StopPropagation();
            MoveAbilityAsset(ability, sourcePath, destinationPath);
        }

        private static AbilityConfig GetDraggedAbility()
        {
            if (DragAndDrop.GetGenericData(AbilityDragDataKey)
                is AbilityConfig ability)
            {
                return ability;
            }

            Object[] references = DragAndDrop.objectReferences;
            return references != null && references.Length == 1
                ? references[0] as AbilityConfig
                : null;
        }

        private static bool TryGetAbilityMovePaths(
            AbilityConfig ability,
            AssetTreeNode<AbilityConfig> target,
            out string sourcePath,
            out string destinationPath)
        {
            sourcePath = ability == null
                ? null
                : AssetDatabase.GetAssetPath(ability);
            destinationPath = null;
            if (string.IsNullOrEmpty(sourcePath) ||
                !sourcePath.StartsWith(
                    "Assets/",
                    StringComparison.OrdinalIgnoreCase) ||
                target == null ||
                !target.IsFolder ||
                target.IsVirtualGroup ||
                !AssetDatabase.IsValidFolder(target.FolderPath))
            {
                return false;
            }

            string sourceFolder = Path.GetDirectoryName(sourcePath)
                ?.Replace('\\', '/');
            if (string.Equals(
                    sourceFolder,
                    target.FolderPath,
                    StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            destinationPath = target.FolderPath.TrimEnd('/') + "/" +
                              Path.GetFileName(sourcePath);
            return !string.Equals(
                sourcePath,
                destinationPath,
                StringComparison.OrdinalIgnoreCase);
        }

        private static void SetAbilityDropTarget(
            VisualElement row,
            bool enabled)
        {
            row.EnableInClassList(
                "gas-ability-tree-drop-target",
                enabled);
        }

        private void OnGameplayEffectDragPointerDown(
            VisualElement row,
            PointerDownEvent evt)
        {
            if (evt.button != 0 ||
                !(row.userData is AssetTreeNode<GameplayEffectConfig> node) ||
                node.Asset == null)
            {
                return;
            }

            CancelPendingGameplayEffectDrag();
            m_GameplayEffectDragCandidate = node.Asset;
            m_GameplayEffectDragSource = row;
            m_GameplayEffectDragStartPosition = evt.position;
            m_GameplayEffectDragPointerId = evt.pointerId;
            row.CapturePointer(evt.pointerId);
        }

        private void OnGameplayEffectDragPointerMove(
            VisualElement row,
            PointerMoveEvent evt)
        {
            if (m_GameplayEffectDragCandidate == null ||
                m_GameplayEffectDragSource != row ||
                m_GameplayEffectDragPointerId != evt.pointerId)
            {
                return;
            }

            var currentPosition = new Vector2(evt.position.x, evt.position.y);
            Vector2 delta = currentPosition -
                            m_GameplayEffectDragStartPosition;
            if (delta.sqrMagnitude <
                AbilityDragStartDistance * AbilityDragStartDistance)
            {
                return;
            }

            GameplayEffectConfig effect = m_GameplayEffectDragCandidate;
            CancelPendingGameplayEffectDrag();
            DragAndDrop.PrepareStartDrag();
            DragAndDrop.objectReferences = new Object[] { effect };
            DragAndDrop.SetGenericData(GameplayEffectDragDataKey, effect);
            DragAndDrop.StartDrag(
                $"Move {GetGameplayEffectDisplayName(effect)}");
            evt.StopPropagation();
        }

        private void OnGameplayEffectDragPointerUp(
            VisualElement row,
            PointerUpEvent evt)
        {
            if (m_GameplayEffectDragSource == row &&
                m_GameplayEffectDragPointerId == evt.pointerId)
            {
                CancelPendingGameplayEffectDrag();
            }
        }

        private void CancelPendingGameplayEffectDrag()
        {
            if (m_GameplayEffectDragSource != null &&
                m_GameplayEffectDragPointerId >= 0 &&
                m_GameplayEffectDragSource.HasPointerCapture(
                    m_GameplayEffectDragPointerId))
            {
                m_GameplayEffectDragSource.ReleasePointer(
                    m_GameplayEffectDragPointerId);
            }

            m_GameplayEffectDragCandidate = null;
            m_GameplayEffectDragSource = null;
            m_GameplayEffectDragPointerId = -1;
        }

        private void OnGameplayEffectDragUpdated(
            VisualElement row,
            DragUpdatedEvent evt)
        {
            GameplayEffectConfig effect = GetDraggedGameplayEffect();
            AssetTreeNode<GameplayEffectConfig> target =
                row.userData as AssetTreeNode<GameplayEffectConfig>;
            bool canMove = TryGetGameplayEffectMovePaths(
                effect,
                target,
                out _,
                out _);
            SetGameplayEffectDropTarget(row, canMove);
            DragAndDrop.visualMode = canMove
                ? DragAndDropVisualMode.Move
                : DragAndDropVisualMode.Rejected;
            evt.StopPropagation();
        }

        private void OnGameplayEffectDragPerform(
            VisualElement row,
            DragPerformEvent evt)
        {
            SetGameplayEffectDropTarget(row, false);
            GameplayEffectConfig effect = GetDraggedGameplayEffect();
            AssetTreeNode<GameplayEffectConfig> target =
                row.userData as AssetTreeNode<GameplayEffectConfig>;
            if (!TryGetGameplayEffectMovePaths(
                    effect,
                    target,
                    out string sourcePath,
                    out string destinationPath))
            {
                return;
            }

            DragAndDrop.AcceptDrag();
            DragAndDrop.SetGenericData(GameplayEffectDragDataKey, null);
            evt.StopPropagation();
            MoveGameplayEffectAsset(effect, sourcePath, destinationPath);
        }

        private static GameplayEffectConfig GetDraggedGameplayEffect()
        {
            if (DragAndDrop.GetGenericData(GameplayEffectDragDataKey)
                is GameplayEffectConfig effect)
            {
                return effect;
            }

            Object[] references = DragAndDrop.objectReferences;
            return references != null && references.Length == 1
                ? references[0] as GameplayEffectConfig
                : null;
        }

        private static bool TryGetGameplayEffectMovePaths(
            GameplayEffectConfig effect,
            AssetTreeNode<GameplayEffectConfig> target,
            out string sourcePath,
            out string destinationPath)
        {
            sourcePath = effect == null
                ? null
                : AssetDatabase.GetAssetPath(effect);
            destinationPath = null;
            if (string.IsNullOrEmpty(sourcePath) ||
                !AssetDatabase.IsMainAsset(effect) ||
                target == null ||
                !target.IsFolder ||
                target.IsVirtualGroup ||
                !AssetDatabase.IsValidFolder(target.FolderPath))
            {
                return false;
            }

            string sourceFolder = Path.GetDirectoryName(sourcePath)
                ?.Replace('\\', '/');
            if (string.Equals(
                    sourceFolder,
                    target.FolderPath,
                    StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            destinationPath = target.FolderPath.TrimEnd('/') + "/" +
                              Path.GetFileName(sourcePath);
            return !string.Equals(
                sourcePath,
                destinationPath,
                StringComparison.OrdinalIgnoreCase);
        }

        private static void SetGameplayEffectDropTarget(
            VisualElement row,
            bool enabled)
        {
            row.EnableInClassList(
                "gas-ability-tree-drop-target",
                enabled);
        }

        private static Label CreateEmptyState(string message)
        {
            var label = new Label(message);
            label.AddToClassList("gas-empty-state");
            return label;
        }

        private static ToolbarButton CreateToolbarButton(
            string text,
            string tooltip,
            Action action)
        {
            var button = new ToolbarButton(action)
            {
                text = text,
                tooltip = tooltip,
            };
            return button;
        }

        private static ToolbarButton CreateTopModuleButton(
            string text,
            string tooltip,
            Action action)
        {
            ToolbarButton button = CreateToolbarButton(text, tooltip, action);
            button.AddToClassList("gas-top-module-button");
            return button;
        }

        private void BindAbilityItem(VisualElement element, int index)
        {
            AssetTreeNode<AbilityConfig> node =
                m_AbilityTree.GetItemDataForIndex<
                    AssetTreeNode<AbilityConfig>>(index);
            element.userData = node;

            Label label = element.Q<Label>("ability-tree-label");
            label.text = node.DisplayName;
            element.tooltip = node.IsVirtualGroup
                ? "AbilityConfig assets outside configured Ability Roots"
                : node.Asset != null
                    ? AssetDatabase.GetAssetPath(node.Asset)
                    : node.FolderPath;
            element.EnableInClassList(
                "gas-resource-group",
                node.IsFolder);
            element.EnableInClassList(
                "gas-resource-unassigned",
                node.IsVirtualGroup);

            string assetPath = node.Asset != null
                ? AssetDatabase.GetAssetPath(node.Asset)
                : node.FolderPath;
            Texture iconTexture = string.IsNullOrEmpty(assetPath)
                ? null
                : AssetDatabase.GetCachedIcon(assetPath);
            if (iconTexture == null)
            {
                iconTexture = EditorGUIUtility.IconContent(
                    node.IsFolder
                        ? "Folder Icon"
                        : "ScriptableObject Icon").image;
            }

            element.Q<Image>("ability-tree-icon").image = iconTexture;
        }

        private void OnAbilitySelectionChanged(IEnumerable selection)
        {
            foreach (object item in selection)
            {
                if (item is AssetTreeNode<AbilityConfig> node &&
                    node.Asset != null)
                {
                    OpenDocument(node.Asset);
                    return;
                }
            }
        }

        private void OnAbilityItemsChosen(IEnumerable selection)
        {
            foreach (object item in selection)
            {
                if (item is AssetTreeNode<AbilityConfig> node &&
                    node.Asset != null)
                {
                    OpenDocument(node.Asset);
                    EditorGUIUtility.PingObject(node.Asset);
                    return;
                }
            }
        }

        private void OpenDocument(Object target)
        {
            if (target == null)
            {
                ActivateDocument(null);
                return;
            }

            if (!m_OpenDocuments.Contains(target))
            {
                m_OpenDocuments.Add(target);
            }

            ActivateDocument(target);
        }

        private void OpenSettingsDocument()
        {
            OpenDocument(GASLiteEditorSettings.instance);
        }

        private void ActivateDocument(Object target)
        {
            m_IsAbilitySystemWorkspaceActive = false;
            m_IsAttributeWorkspaceActive = false;
            m_IsGameplayTagWorkspaceActive = false;
            m_IsReferencesWorkspaceActive = false;
            m_ActiveDocument = target;
            RebuildDocumentTabs();
            RenderActiveDocument();
        }

        private void ActivateAbilitySystemWorkspace()
        {
            m_IsAbilitySystemWorkspaceOpen = true;
            m_IsAbilitySystemWorkspaceActive = true;
            m_IsAttributeWorkspaceActive = false;
            m_IsGameplayTagWorkspaceActive = false;
            m_IsReferencesWorkspaceActive = false;
            m_ActiveDocument = null;
            RebuildDocumentTabs();
            RenderActiveDocument();
        }

        private void ActivateAttributeWorkspace()
        {
            m_IsAttributeWorkspaceOpen = true;
            m_IsAttributeWorkspaceActive = true;
            m_IsAbilitySystemWorkspaceActive = false;
            m_IsGameplayTagWorkspaceActive = false;
            m_IsReferencesWorkspaceActive = false;
            m_ActiveDocument = null;
            RebuildDocumentTabs();
            RenderActiveDocument();
        }

        private void ActivateGameplayTagWorkspace()
        {
            m_IsGameplayTagWorkspaceOpen = true;
            m_IsGameplayTagWorkspaceActive = true;
            m_IsAbilitySystemWorkspaceActive = false;
            m_IsAttributeWorkspaceActive = false;
            m_IsReferencesWorkspaceActive = false;
            m_ActiveDocument = null;
            RebuildDocumentTabs();
            RenderActiveDocument();
        }

        private void ActivateReferencesWorkspace()
        {
            m_IsReferencesWorkspaceOpen = true;
            m_IsReferencesWorkspaceActive = true;
            m_IsAbilitySystemWorkspaceActive = false;
            m_IsAttributeWorkspaceActive = false;
            m_IsGameplayTagWorkspaceActive = false;
            m_ActiveDocument = null;
            RebuildDocumentTabs();
            RenderActiveDocument();
        }

        private void CloseAbilitySystemWorkspace()
        {
            m_IsAbilitySystemWorkspaceOpen = false;
            if (!m_IsAbilitySystemWorkspaceActive)
            {
                RebuildDocumentTabs();
                return;
            }

            m_IsAbilitySystemWorkspaceActive = false;
            if (m_IsAttributeWorkspaceOpen)
            {
                ActivateAttributeWorkspace();
                return;
            }
            if (m_IsGameplayTagWorkspaceOpen)
            {
                ActivateGameplayTagWorkspace();
                return;
            }
            if (m_IsReferencesWorkspaceOpen)
            {
                ActivateReferencesWorkspace();
                return;
            }
            Object next = m_OpenDocuments.Count > 0
                ? m_OpenDocuments[m_OpenDocuments.Count - 1]
                : null;
            ActivateDocument(next);
        }

        private void CloseAttributeWorkspace()
        {
            m_IsAttributeWorkspaceOpen = false;
            if (!m_IsAttributeWorkspaceActive)
            {
                RebuildDocumentTabs();
                return;
            }

            m_IsAttributeWorkspaceActive = false;
            if (m_IsAbilitySystemWorkspaceOpen)
            {
                ActivateAbilitySystemWorkspace();
                return;
            }
            if (m_IsGameplayTagWorkspaceOpen)
            {
                ActivateGameplayTagWorkspace();
                return;
            }
            if (m_IsReferencesWorkspaceOpen)
            {
                ActivateReferencesWorkspace();
                return;
            }
            Object next = m_OpenDocuments.Count > 0
                ? m_OpenDocuments[m_OpenDocuments.Count - 1]
                : null;
            ActivateDocument(next);
        }

        private void CloseGameplayTagWorkspace()
        {
            m_IsGameplayTagWorkspaceOpen = false;
            if (!m_IsGameplayTagWorkspaceActive)
            {
                RebuildDocumentTabs();
                return;
            }

            m_IsGameplayTagWorkspaceActive = false;
            if (m_IsAbilitySystemWorkspaceOpen)
            {
                ActivateAbilitySystemWorkspace();
                return;
            }
            if (m_IsAttributeWorkspaceOpen)
            {
                ActivateAttributeWorkspace();
                return;
            }
            if (m_IsReferencesWorkspaceOpen)
            {
                ActivateReferencesWorkspace();
                return;
            }
            Object next = m_OpenDocuments.Count > 0
                ? m_OpenDocuments[m_OpenDocuments.Count - 1]
                : null;
            ActivateDocument(next);
        }

        private void CloseReferencesWorkspace()
        {
            m_IsReferencesWorkspaceOpen = false;
            if (!m_IsReferencesWorkspaceActive)
            {
                RebuildDocumentTabs();
                return;
            }

            m_IsReferencesWorkspaceActive = false;
            if (m_IsAbilitySystemWorkspaceOpen)
            {
                ActivateAbilitySystemWorkspace();
                return;
            }
            if (m_IsAttributeWorkspaceOpen)
            {
                ActivateAttributeWorkspace();
                return;
            }
            if (m_IsGameplayTagWorkspaceOpen)
            {
                ActivateGameplayTagWorkspace();
                return;
            }
            Object next = m_OpenDocuments.Count > 0
                ? m_OpenDocuments[m_OpenDocuments.Count - 1]
                : null;
            ActivateDocument(next);
        }

        private void CloseDocument(Object target)
        {
            int index = m_OpenDocuments.IndexOf(target);
            if (index < 0)
            {
                return;
            }

            bool wasActive = SameDocument(m_ActiveDocument, target);
            m_OpenDocuments.RemoveAt(index);
            if (wasActive)
            {
                Object next = m_OpenDocuments.Count == 0
                    ? null
                    : m_OpenDocuments[Mathf.Clamp(
                        index - 1,
                        0,
                        m_OpenDocuments.Count - 1)];
                ActivateDocument(next);
            }
            else
            {
                RebuildDocumentTabs();
            }
        }

        private void RebuildDocumentTabs()
        {
            if (m_DocumentTabs == null)
            {
                return;
            }

            for (int i = m_OpenDocuments.Count - 1; i >= 0; i--)
            {
                if (m_OpenDocuments[i] == null)
                {
                    m_OpenDocuments.RemoveAt(i);
                }
            }

            m_DocumentTabs.Clear();
            m_DocumentTabs.Add(CreateDocumentTab(
                null,
                "Home",
                false));

            if (m_IsAbilitySystemWorkspaceOpen)
            {
                m_DocumentTabs.Add(CreateAbilitySystemWorkspaceTab());
            }
            if (m_IsAttributeWorkspaceOpen)
            {
                m_DocumentTabs.Add(CreateAttributeWorkspaceTab());
            }
            if (m_IsGameplayTagWorkspaceOpen)
            {
                m_DocumentTabs.Add(CreateGameplayTagWorkspaceTab());
            }
            if (m_IsReferencesWorkspaceOpen)
            {
                m_DocumentTabs.Add(CreateReferencesWorkspaceTab());
            }

            for (int i = 0; i < m_OpenDocuments.Count; i++)
            {
                Object document = m_OpenDocuments[i];
                string title = document is AbilityConfig ability
                    ? GetAbilityDisplayName(ability)
                    : document is GameplayEffectConfig effect
                        ? GetGameplayEffectDisplayName(effect)
                    : document is GASLiteEditorSettings
                        ? "Settings"
                        : document.name;
                m_DocumentTabs.Add(CreateDocumentTab(
                    document,
                    title,
                    true));
            }
        }

        private VisualElement CreateDocumentTab(
            Object target,
            string title,
            bool canClose)
        {
            var tab = new VisualElement();
            tab.AddToClassList("gas-document-tab");
            if (!m_IsAbilitySystemWorkspaceActive &&
                !m_IsAttributeWorkspaceActive &&
                !m_IsGameplayTagWorkspaceActive &&
                !m_IsReferencesWorkspaceActive &&
                SameDocument(m_ActiveDocument, target))
            {
                tab.AddToClassList("gas-document-tab--active");
            }

            var selectButton = new Button(() =>
                ActivateDocument(target))
            {
                text = title,
                tooltip = target == null
                    ? "GASLite home"
                    : target is GASLiteEditorSettings
                        ? "GASLite project settings"
                        : AssetDatabase.GetAssetPath(target),
            };
            selectButton.AddToClassList("gas-document-tab-select");
            tab.Add(selectButton);

            if (canClose)
            {
                var closeButton = new Button(() => CloseDocument(target))
                {
                    text = "×",
                    tooltip = "Close",
                };
                closeButton.AddToClassList("gas-document-tab-close");
                tab.Add(closeButton);
            }

            return tab;
        }

        private VisualElement CreateAbilitySystemWorkspaceTab()
        {
            var tab = new VisualElement();
            tab.AddToClassList("gas-document-tab");
            if (m_IsAbilitySystemWorkspaceActive)
            {
                tab.AddToClassList("gas-document-tab--active");
            }

            var selectButton = new Button(ActivateAbilitySystemWorkspace)
            {
                text = "ASC",
                tooltip = "Ability System template editor",
            };
            selectButton.AddToClassList("gas-document-tab-select");
            tab.Add(selectButton);

            var closeButton = new Button(CloseAbilitySystemWorkspace)
            {
                text = "×",
                tooltip = "Close",
            };
            closeButton.AddToClassList("gas-document-tab-close");
            tab.Add(closeButton);
            return tab;
        }

        private VisualElement CreateAttributeWorkspaceTab()
        {
            var tab = new VisualElement();
            tab.AddToClassList("gas-document-tab");
            if (m_IsAttributeWorkspaceActive)
            {
                tab.AddToClassList("gas-document-tab--active");
            }

            var selectButton = new Button(ActivateAttributeWorkspace)
            {
                text = "Attributes",
                tooltip = "Attribute editor",
            };
            selectButton.AddToClassList("gas-document-tab-select");
            tab.Add(selectButton);

            var closeButton = new Button(CloseAttributeWorkspace)
            {
                text = "×",
                tooltip = "Close",
            };
            closeButton.AddToClassList("gas-document-tab-close");
            tab.Add(closeButton);
            return tab;
        }

        private VisualElement CreateGameplayTagWorkspaceTab()
        {
            var tab = new VisualElement();
            tab.AddToClassList("gas-document-tab");
            if (m_IsGameplayTagWorkspaceActive)
            {
                tab.AddToClassList("gas-document-tab--active");
            }

            var selectButton = new Button(ActivateGameplayTagWorkspace)
            {
                text = "Tags",
                tooltip = "Gameplay Tag editor",
            };
            selectButton.AddToClassList("gas-document-tab-select");
            tab.Add(selectButton);

            var closeButton = new Button(CloseGameplayTagWorkspace)
            {
                text = "×",
                tooltip = "Close",
            };
            closeButton.AddToClassList("gas-document-tab-close");
            tab.Add(closeButton);
            return tab;
        }

        private VisualElement CreateReferencesWorkspaceTab()
        {
            var tab = new VisualElement();
            tab.AddToClassList("gas-document-tab");
            if (m_IsReferencesWorkspaceActive)
            {
                tab.AddToClassList("gas-document-tab--active");
            }

            var selectButton = new Button(ActivateReferencesWorkspace)
            {
                text = "References",
                tooltip = "GAS reference browser",
            };
            selectButton.AddToClassList("gas-document-tab-select");
            tab.Add(selectButton);

            var closeButton = new Button(CloseReferencesWorkspace)
            {
                text = "×",
                tooltip = "Close",
            };
            closeButton.AddToClassList("gas-document-tab-close");
            tab.Add(closeButton);
            return tab;
        }

        private void RenderActiveDocument()
        {
            if (m_DocumentContent == null)
            {
                return;
            }

            m_DocumentContent.Clear();
            if (m_IsAbilitySystemWorkspaceActive)
            {
                m_Breadcrumb.text = "Ability Systems";
                if (m_AbilitySystemWorkspace == null)
                {
                    m_AbilitySystemWorkspace = new AbilitySystemWorkspaceView(
                        OpenSettingsDocument,
                        OpenReferencesObject);
                }
                else
                {
                    m_AbilitySystemWorkspace.Refresh();
                }
                m_DocumentContent.Add(m_AbilitySystemWorkspace);
                return;
            }
            if (m_IsAttributeWorkspaceActive)
            {
                m_Breadcrumb.text = "Attributes";
                if (m_AttributeWorkspace == null)
                {
                    m_AttributeWorkspace = new AttributeWorkspaceView(OpenSettingsDocument, OpenReferencesAttribute);
                }
                else
                {
                    m_AttributeWorkspace.Refresh();
                }
                m_DocumentContent.Add(m_AttributeWorkspace);
                return;
            }
            if (m_IsGameplayTagWorkspaceActive)
            {
                m_Breadcrumb.text = "Tags";
                if (m_GameplayTagWorkspace == null)
                {
                    m_GameplayTagWorkspace = new GameplayTagWorkspaceView(OpenReferencesTag);
                }
                else
                {
                    m_GameplayTagWorkspace.Refresh();
                }
                m_DocumentContent.Add(m_GameplayTagWorkspace);
                return;
            }
            if (m_IsReferencesWorkspaceActive)
            {
                m_Breadcrumb.text = "References";
                if (m_ReferencesWorkspace == null)
                {
                    m_ReferencesWorkspace = new ReferencesWorkspaceView(OpenReferenceObject, OpenTagReference);
                }
                else
                {
                    m_ReferencesWorkspace.Refresh();
                }
                m_DocumentContent.Add(m_ReferencesWorkspace);
                return;
            }

            if (m_ActiveDocument == null)
            {
                m_Breadcrumb.text = string.Empty;

                var home = new VisualElement();
                home.AddToClassList("gas-home");
                var title = new Label("GASLite Editor");
                title.AddToClassList("gas-home-title");
                home.Add(title);
                home.Add(new Label(
                    "Select a resource from the surrounding lists to open it here."));
                home.Add(new Label(
                    "Detailed module layouts will be added as each runtime module stabilizes."));
                m_DocumentContent.Add(home);
                return;
            }

            if (m_ActiveDocument is GASLiteEditorSettings)
            {
                m_Breadcrumb.text = "Settings";

                var settingsScroll = new ScrollView(
                    ScrollViewMode.Vertical)
                {
                    horizontalScrollerVisibility =
                        ScrollerVisibility.Hidden,
                };
                settingsScroll.AddToClassList("gas-settings-scroll");
                var settingsContent = new VisualElement();
                GASLiteSettingsProvider.BuildSettings(settingsContent);
                settingsScroll.Add(settingsContent);
                m_DocumentContent.Add(settingsScroll);
                return;
            }

            string assetType = m_ActiveDocument is AbilityConfig
                ? "Ability"
                : m_ActiveDocument is GameplayEffectConfig
                    ? "Gameplay Effect"
                    : m_ActiveDocument.GetType().Name;
            string documentName = m_ActiveDocument is AbilityConfig ability
                ? GetAbilityDisplayName(ability)
                : m_ActiveDocument is GameplayEffectConfig effect
                    ? GetGameplayEffectDisplayName(effect)
                    : m_ActiveDocument.name;
            m_Breadcrumb.text = $"{assetType} / {documentName}";

            var scrollView = new ScrollView();
            scrollView.AddToClassList("gas-inspector-scroll");
            if (m_ActiveDocument is AbilityConfig activeAbility)
            {
                scrollView.AddToClassList(
                    "gas-ability-inspector-scroll");
                AddStretchingEditor(scrollView, new AbilityConfigEditorView(
                    activeAbility,
                    RefreshAbilityDisplay,
                    OpenDocument));
            }
            else if (m_ActiveDocument is GameplayEffectConfig activeEffect)
            {
                scrollView.AddToClassList("gas-effect-inspector-scroll");
                AddStretchingEditor(scrollView, new GameplayEffectConfigEditorView(
                    activeEffect,
                    RefreshGameplayEffectDisplay));
            }
            else
            {
                var inspector = new InspectorElement(m_ActiveDocument);
                inspector.AddToClassList("gas-inspector");
                scrollView.Add(inspector);
            }

            m_DocumentContent.Add(scrollView);
        }

        private static void AddStretchingEditor(ScrollView scrollView, VisualElement editor)
        {
            scrollView.Add(editor);
            scrollView.contentViewport.RegisterCallback<GeometryChangedEvent>(evt => editor.style.minHeight = evt.newRect.height);
        }

        private void RefreshAbilityDisplay()
        {
            RefreshFilteredAbilities();
            RebuildDocumentTabs();
            if (m_ActiveDocument is AbilityConfig ability)
            {
                m_Breadcrumb.text =
                    $"Ability / {GetAbilityDisplayName(ability)}";
            }
        }

        private void RefreshGameplayEffectDisplay()
        {
            RefreshFilteredGameplayEffects();
            RebuildDocumentTabs();
            if (m_ActiveDocument is GameplayEffectConfig effect)
            {
                m_Breadcrumb.text =
                    $"Gameplay Effect / {GetGameplayEffectDisplayName(effect)}";
            }
        }

        private void RefreshAssets()
        {
            RefreshAssets(true);
        }

        private void RefreshAssets(bool renderActiveDocument)
        {
            m_AllAbilities.Clear();
            string[] abilityGuids = AssetDatabase.FindAssets(
                "t:AbilityConfig");
            var loadedGuids = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < abilityGuids.Length; i++)
            {
                if (!loadedGuids.Add(abilityGuids[i]))
                {
                    continue;
                }

                string path = AssetDatabase.GUIDToAssetPath(abilityGuids[i]);
                if (!path.StartsWith(
                        "Assets/",
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                AbilityConfig ability =
                    AssetDatabase.LoadAssetAtPath<AbilityConfig>(path);
                if (ability != null)
                {
                    m_AllAbilities.Add(ability);
                }
            }

            m_AllAbilities.Sort((left, right) => string.Compare(
                GetAbilityDisplayName(left),
                GetAbilityDisplayName(right),
                StringComparison.OrdinalIgnoreCase));

            m_AllGameplayEffects.Clear();
            string[] effectGuids = AssetDatabase.FindAssets(
                "t:GameplayEffectConfig");
            loadedGuids.Clear();
            for (int i = 0; i < effectGuids.Length; i++)
            {
                if (!loadedGuids.Add(effectGuids[i]))
                {
                    continue;
                }

                string path = AssetDatabase.GUIDToAssetPath(effectGuids[i]);
                if (!path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                GameplayEffectConfig effect =
                    AssetDatabase.LoadAssetAtPath<GameplayEffectConfig>(path);
                if (effect != null && AssetDatabase.IsMainAsset(effect))
                {
                    m_AllGameplayEffects.Add(effect);
                }
            }

            m_AllGameplayEffects.Sort((left, right) => string.Compare(
                GetGameplayEffectDisplayName(left),
                GetGameplayEffectDisplayName(right),
                StringComparison.OrdinalIgnoreCase));
            RefreshFilteredResources();
            m_AbilitySystemWorkspace?.Refresh();
            m_AttributeWorkspace?.Refresh();
            m_GameplayTagWorkspace?.Refresh();
            m_ReferencesWorkspace?.Refresh();
            RebuildDocumentTabs();
            if (renderActiveDocument)
            {
                RenderActiveDocument();
            }
        }

        private void RefreshFilteredResources()
        {
            RefreshFilteredAbilities();
            RefreshFilteredGameplayEffects();
        }

        private void RefreshFilteredAbilities()
        {
            string globalFilter = m_GlobalSearch?.value;
            string localFilter = m_AbilitySearch?.value;

            m_FilteredAbilities.Clear();
            for (int i = 0; i < m_AllAbilities.Count; i++)
            {
                AbilityConfig ability = m_AllAbilities[i];
                if (MatchesAbilityFilter(ability, globalFilter) &&
                    MatchesAbilityFilter(ability, localFilter))
                {
                    m_FilteredAbilities.Add(ability);
                }
            }

            if (m_AbilityTree != null)
            {
                List<TreeViewItemData<AssetTreeNode<AbilityConfig>>> treeItems =
                    BuildAbilityTreeItems();
                m_AbilityTree.SetRootItems(treeItems);
                m_AbilityTree.Rebuild();
                if (m_UnassignedTreeId >= 0)
                {
                    m_AbilityTree.ExpandItem(m_UnassignedTreeId);
                }

                if (!m_IsAbilityTreeExpansionInitialized &&
                    treeItems.Count > 0)
                {
                    m_AbilityTree.ExpandAll();
                    m_IsAbilityTreeExpansionInitialized = true;
                }
                else if (!string.IsNullOrWhiteSpace(globalFilter) ||
                    !string.IsNullOrWhiteSpace(localFilter))
                {
                    m_AbilityTree.ExpandAll();
                }

                m_AbilityTree.style.display =
                    m_FilteredAbilities.Count == 0
                        ? DisplayStyle.None
                        : DisplayStyle.Flex;
            }

            if (m_AbilityEmptyState != null)
            {
                int validRootCount = GetValidAbilityRoots().Count;
                if (validRootCount == 0)
                {
                    m_AbilityEmptyState.text =
                        "No Ability roots configured.\n" +
                        "Open Settings to add one.";
                }
                else if (m_AllAbilities.Count == 0)
                {
                    m_AbilityEmptyState.text =
                        "No AbilityConfig assets found.\n" +
                        "Use + to create one.";
                }
                else
                {
                    m_AbilityEmptyState.text =
                        "No AbilityConfig matches the current search.";
                }

                m_AbilityEmptyState.style.display =
                    m_FilteredAbilities.Count == 0
                        ? DisplayStyle.Flex
                        : DisplayStyle.None;
            }
        }

        private void RefreshFilteredGameplayEffects()
        {
            string globalFilter = m_GlobalSearch?.value;
            string localFilter = m_GameplayEffectSearch?.value;
            m_FilteredGameplayEffects.Clear();
            for (int i = 0; i < m_AllGameplayEffects.Count; i++)
            {
                GameplayEffectConfig effect = m_AllGameplayEffects[i];
                if (MatchesGameplayEffectFilter(effect, globalFilter) &&
                    MatchesGameplayEffectFilter(effect, localFilter))
                {
                    m_FilteredGameplayEffects.Add(effect);
                }
            }

            if (m_GameplayEffectTree != null)
            {
                List<TreeViewItemData<AssetTreeNode<GameplayEffectConfig>>>
                    treeItems = BuildGameplayEffectTreeItems();
                m_GameplayEffectTree.SetRootItems(treeItems);
                m_GameplayEffectTree.Rebuild();
                if (m_UnassignedGameplayEffectTreeId >= 0)
                {
                    m_GameplayEffectTree.ExpandItem(
                        m_UnassignedGameplayEffectTreeId);
                }

                if (!m_IsGameplayEffectTreeExpansionInitialized &&
                    treeItems.Count > 0)
                {
                    m_GameplayEffectTree.ExpandAll();
                    m_IsGameplayEffectTreeExpansionInitialized = true;
                }
                else if (!string.IsNullOrWhiteSpace(globalFilter) ||
                    !string.IsNullOrWhiteSpace(localFilter))
                {
                    m_GameplayEffectTree.ExpandAll();
                }

                m_GameplayEffectTree.style.display =
                    m_FilteredGameplayEffects.Count == 0
                        ? DisplayStyle.None
                        : DisplayStyle.Flex;
            }

            if (m_GameplayEffectEmptyState != null)
            {
                int validRootCount = GetValidGameplayEffectRoots().Count;
                if (validRootCount == 0)
                {
                    m_GameplayEffectEmptyState.text =
                        "No Gameplay Effect roots configured.\n" +
                        "Open Settings to add one.";
                }
                else if (m_AllGameplayEffects.Count == 0)
                {
                    m_GameplayEffectEmptyState.text =
                        "No GameplayEffectConfig assets found.\n" +
                        "Use + to create one.";
                }
                else
                {
                    m_GameplayEffectEmptyState.text =
                        "No GameplayEffectConfig matches the current search.";
                }

                m_GameplayEffectEmptyState.style.display =
                    m_FilteredGameplayEffects.Count == 0
                        ? DisplayStyle.Flex
                        : DisplayStyle.None;
            }
        }

        private List<TreeViewItemData<AssetTreeNode<GameplayEffectConfig>>>
            BuildGameplayEffectTreeItems()
        {
            List<AssetRootSetting> roots = GetValidGameplayEffectRoots();
            m_UnassignedGameplayEffectTreeId = -1;
            var builders = new List<
                AssetFolderBuilder<GameplayEffectConfig>>(roots.Count);
            for (int i = 0; i < roots.Count; i++)
            {
                builders.Add(new AssetFolderBuilder<GameplayEffectConfig>
                {
                    DisplayName = GetRootDisplayName(roots[i]),
                    FolderPath = roots[i].FolderPath,
                });
            }

            var unassignedBuilder =
                new AssetFolderBuilder<GameplayEffectConfig>
                {
                    DisplayName = "Unassigned",
                    FolderPath = "Assets",
                };

            for (int i = 0; i < m_FilteredGameplayEffects.Count; i++)
            {
                GameplayEffectConfig effect = m_FilteredGameplayEffects[i];
                string assetPath = AssetDatabase.GetAssetPath(effect);
                int rootIndex = FindOwningRoot(assetPath, roots);
                if (rootIndex >= 0)
                {
                    AddGameplayEffectToFolder(
                        builders[rootIndex],
                        roots[rootIndex].FolderPath,
                        assetPath,
                        effect);
                    continue;
                }

                AddGameplayEffectToFolder(
                    unassignedBuilder,
                    unassignedBuilder.FolderPath,
                    assetPath,
                    effect);
            }

            var items = new List<
                TreeViewItemData<AssetTreeNode<GameplayEffectConfig>>>();
            List<TreeViewItemData<AssetTreeNode<GameplayEffectConfig>>>
                unassignedChildren = BuildGameplayEffectFolderChildren(
                    unassignedBuilder);
            for (int i = 0; i < builders.Count; i++)
            {
                AssetFolderBuilder<GameplayEffectConfig> builder = builders[i];
                List<TreeViewItemData<AssetTreeNode<GameplayEffectConfig>>>
                    children = BuildGameplayEffectFolderChildren(builder);
                if (children.Count == 0)
                {
                    continue;
                }

                if (string.IsNullOrEmpty(builder.DisplayName))
                {
                    items.AddRange(children);
                    continue;
                }

                var rootNode = new AssetTreeNode<GameplayEffectConfig>
                {
                    DisplayName = builder.DisplayName,
                    FolderPath = builder.FolderPath,
                };
                items.Add(new TreeViewItemData<
                    AssetTreeNode<GameplayEffectConfig>>(
                    GetGameplayEffectTreeId("root:" + builder.FolderPath),
                    rootNode,
                    children));
            }

            if (unassignedChildren.Count > 0)
            {
                var unassignedNode = new AssetTreeNode<GameplayEffectConfig>
                {
                    DisplayName = "Unassigned",
                    IsVirtualGroup = true,
                };
                m_UnassignedGameplayEffectTreeId =
                    GetGameplayEffectTreeId("root:unassigned");
                items.Add(new TreeViewItemData<
                    AssetTreeNode<GameplayEffectConfig>>(
                    m_UnassignedGameplayEffectTreeId,
                    unassignedNode,
                    unassignedChildren));
            }

            return items;
        }

        private static void AddGameplayEffectToFolder(
            AssetFolderBuilder<GameplayEffectConfig> root,
            string rootPath,
            string assetPath,
            GameplayEffectConfig effect)
        {
            string relativePath = assetPath
                .Substring(rootPath.TrimEnd('/').Length)
                .TrimStart('/');
            string directory = Path.GetDirectoryName(relativePath)
                ?.Replace('\\', '/');
            AssetFolderBuilder<GameplayEffectConfig> current = root;
            if (!string.IsNullOrEmpty(directory))
            {
                string currentPath = rootPath.TrimEnd('/');
                string[] segments = directory.Split('/');
                for (int i = 0; i < segments.Length; i++)
                {
                    string segment = segments[i];
                    currentPath += "/" + segment;
                    if (!current.Folders.TryGetValue(
                            segment,
                            out AssetFolderBuilder<GameplayEffectConfig> child))
                    {
                        child = new AssetFolderBuilder<GameplayEffectConfig>
                        {
                            DisplayName = segment,
                            FolderPath = currentPath,
                        };
                        current.Folders.Add(segment, child);
                    }

                    current = child;
                }
            }

            current.Assets.Add(effect);
        }

        private List<TreeViewItemData<AssetTreeNode<GameplayEffectConfig>>>
            BuildGameplayEffectFolderChildren(
                AssetFolderBuilder<GameplayEffectConfig> folder)
        {
            var children = new List<
                TreeViewItemData<AssetTreeNode<GameplayEffectConfig>>>();
            foreach (KeyValuePair<
                         string,
                         AssetFolderBuilder<GameplayEffectConfig>> pair
                     in folder.Folders)
            {
                AssetFolderBuilder<GameplayEffectConfig> childFolder =
                    pair.Value;
                var node = new AssetTreeNode<GameplayEffectConfig>
                {
                    DisplayName = childFolder.DisplayName,
                    FolderPath = childFolder.FolderPath,
                };
                children.Add(new TreeViewItemData<
                    AssetTreeNode<GameplayEffectConfig>>(
                    GetGameplayEffectTreeId(
                        "folder:" + childFolder.FolderPath),
                    node,
                    BuildGameplayEffectFolderChildren(childFolder)));
            }

            folder.Assets.Sort((left, right) => string.Compare(
                GetGameplayEffectDisplayName(left),
                GetGameplayEffectDisplayName(right),
                StringComparison.OrdinalIgnoreCase));
            for (int i = 0; i < folder.Assets.Count; i++)
            {
                GameplayEffectConfig effect = folder.Assets[i];
                string assetPath = AssetDatabase.GetAssetPath(effect);
                string guid = AssetDatabase.AssetPathToGUID(assetPath);
                var node = new AssetTreeNode<GameplayEffectConfig>
                {
                    DisplayName = GetGameplayEffectDisplayName(effect),
                    FolderPath = Path.GetDirectoryName(assetPath)
                        ?.Replace('\\', '/'),
                    Asset = effect,
                };
                children.Add(new TreeViewItemData<
                    AssetTreeNode<GameplayEffectConfig>>(
                    GetGameplayEffectTreeId("effect:" + guid),
                    node));
            }

            return children;
        }

        private List<TreeViewItemData<AssetTreeNode<AbilityConfig>>>
            BuildAbilityTreeItems()
        {
            List<AssetRootSetting> roots = GetValidAbilityRoots();
            m_UnassignedTreeId = -1;
            var builders = new List<AssetFolderBuilder<AbilityConfig>>(
                roots.Count);
            for (int i = 0; i < roots.Count; i++)
            {
                builders.Add(new AssetFolderBuilder<AbilityConfig>
                {
                    DisplayName = GetRootDisplayName(roots[i]),
                    FolderPath = roots[i].FolderPath,
                });
            }

            var unassignedBuilder = new AssetFolderBuilder<AbilityConfig>
            {
                DisplayName = "Unassigned",
                FolderPath = "Assets",
            };

            for (int i = 0; i < m_FilteredAbilities.Count; i++)
            {
                AbilityConfig ability = m_FilteredAbilities[i];
                string assetPath = AssetDatabase.GetAssetPath(ability);
                int rootIndex = FindOwningRoot(assetPath, roots);
                if (rootIndex >= 0)
                {
                    AddAbilityToFolder(
                        builders[rootIndex],
                        roots[rootIndex].FolderPath,
                        assetPath,
                        ability);
                    continue;
                }

                AddAbilityToFolder(
                    unassignedBuilder,
                    unassignedBuilder.FolderPath,
                    assetPath,
                    ability);
            }

            var items = new List<
                TreeViewItemData<AssetTreeNode<AbilityConfig>>>();
            List<TreeViewItemData<AssetTreeNode<AbilityConfig>>>
                unassignedChildren =
                BuildFolderChildren(unassignedBuilder);
            for (int i = 0; i < builders.Count; i++)
            {
                AssetFolderBuilder<AbilityConfig> builder = builders[i];
                List<TreeViewItemData<AssetTreeNode<AbilityConfig>>> children =
                    BuildFolderChildren(builder);
                if (children.Count == 0)
                {
                    continue;
                }

                if (string.IsNullOrEmpty(builder.DisplayName))
                {
                    items.AddRange(children);
                    continue;
                }

                var rootNode = new AssetTreeNode<AbilityConfig>
                {
                    DisplayName = builder.DisplayName,
                    FolderPath = builder.FolderPath,
                };
                items.Add(new TreeViewItemData<AssetTreeNode<AbilityConfig>>(
                    GetAbilityTreeId("root:" + builder.FolderPath),
                    rootNode,
                    children));
            }

            if (unassignedChildren.Count > 0)
            {
                var unassignedNode = new AssetTreeNode<AbilityConfig>
                {
                    DisplayName = "Unassigned",
                    IsVirtualGroup = true,
                };
                m_UnassignedTreeId = GetAbilityTreeId("root:unassigned");
                items.Add(new TreeViewItemData<AssetTreeNode<AbilityConfig>>(
                    m_UnassignedTreeId,
                    unassignedNode,
                    unassignedChildren));
            }

            return items;
        }

        private static void AddAbilityToFolder(
            AssetFolderBuilder<AbilityConfig> root,
            string rootPath,
            string assetPath,
            AbilityConfig ability)
        {
            string relativePath = assetPath
                .Substring(rootPath.TrimEnd('/').Length)
                .TrimStart('/');
            string directory = Path.GetDirectoryName(relativePath)
                ?.Replace('\\', '/');
            AssetFolderBuilder<AbilityConfig> current = root;
            if (!string.IsNullOrEmpty(directory))
            {
                string currentPath = rootPath.TrimEnd('/');
                string[] segments = directory.Split('/');
                for (int i = 0; i < segments.Length; i++)
                {
                    string segment = segments[i];
                    currentPath += "/" + segment;
                    if (!current.Folders.TryGetValue(
                            segment,
                            out AssetFolderBuilder<AbilityConfig> child))
                    {
                        child = new AssetFolderBuilder<AbilityConfig>
                        {
                            DisplayName = segment,
                            FolderPath = currentPath,
                        };
                        current.Folders.Add(segment, child);
                    }

                    current = child;
                }
            }

            current.Assets.Add(ability);
        }

        private List<TreeViewItemData<AssetTreeNode<AbilityConfig>>>
            BuildFolderChildren(AssetFolderBuilder<AbilityConfig> folder)
        {
            var children = new List<
                TreeViewItemData<AssetTreeNode<AbilityConfig>>>();
            foreach (KeyValuePair<string, AssetFolderBuilder<AbilityConfig>> pair
                     in folder.Folders)
            {
                AssetFolderBuilder<AbilityConfig> childFolder = pair.Value;
                var node = new AssetTreeNode<AbilityConfig>
                {
                    DisplayName = childFolder.DisplayName,
                    FolderPath = childFolder.FolderPath,
                };
                children.Add(new TreeViewItemData<AssetTreeNode<AbilityConfig>>(
                    GetAbilityTreeId("folder:" + childFolder.FolderPath),
                    node,
                    BuildFolderChildren(childFolder)));
            }

            folder.Assets.Sort((left, right) => string.Compare(
                GetAbilityDisplayName(left),
                GetAbilityDisplayName(right),
                StringComparison.OrdinalIgnoreCase));
            for (int i = 0; i < folder.Assets.Count; i++)
            {
                AbilityConfig ability = folder.Assets[i];
                string assetPath = AssetDatabase.GetAssetPath(ability);
                string guid = AssetDatabase.AssetPathToGUID(assetPath);
                var node = new AssetTreeNode<AbilityConfig>
                {
                    DisplayName = GetAbilityDisplayName(ability),
                    FolderPath = Path.GetDirectoryName(assetPath)
                        ?.Replace('\\', '/'),
                    Asset = ability,
                };
                children.Add(new TreeViewItemData<AssetTreeNode<AbilityConfig>>(
                    GetAbilityTreeId("ability:" + guid),
                    node));
            }

            return children;
        }

        private static int FindOwningRoot(
            string assetPath,
            IReadOnlyList<AssetRootSetting> roots)
        {
            int selectedIndex = -1;
            int selectedLength = -1;
            for (int i = 0; i < roots.Count; i++)
            {
                string rootPath = roots[i].FolderPath;
                if (GASLiteEditorSettings.IsPathInsideRoot(
                        assetPath,
                        rootPath) &&
                    rootPath.Length > selectedLength)
                {
                    selectedIndex = i;
                    selectedLength = rootPath.Length;
                }
            }

            return selectedIndex;
        }

        private static List<AssetRootSetting> GetValidAbilityRoots()
        {
            var roots = new List<AssetRootSetting>();
            IReadOnlyList<AssetRootSetting> configuredRoots =
                GASLiteEditorSettings.instance.AbilityRoots;
            for (int i = 0; i < configuredRoots.Count; i++)
            {
                if (AssetDatabase.IsValidFolder(
                        configuredRoots[i].FolderPath))
                {
                    roots.Add(configuredRoots[i]);
                }
            }

            return roots;
        }

        private static List<AssetRootSetting> GetValidGameplayEffectRoots()
        {
            var roots = new List<AssetRootSetting>();
            IReadOnlyList<AssetRootSetting> configuredRoots =
                GASLiteEditorSettings.instance.GameplayEffectRoots;
            for (int i = 0; i < configuredRoots.Count; i++)
            {
                if (AssetDatabase.IsValidFolder(
                        configuredRoots[i].FolderPath))
                {
                    roots.Add(configuredRoots[i]);
                }
            }

            return roots;
        }

        private static string GetRootDisplayName(AssetRootSetting root)
        {
            return string.IsNullOrWhiteSpace(root.DisplayName)
                ? null
                : root.DisplayName.Trim();
        }

        private int GetAbilityTreeId(string key)
        {
            if (!m_AbilityTreeIds.TryGetValue(key, out int id))
            {
                id = m_NextAbilityTreeId++;
                m_AbilityTreeIds.Add(key, id);
            }

            return id;
        }

        private int GetGameplayEffectTreeId(string key)
        {
            if (!m_GameplayEffectTreeIds.TryGetValue(key, out int id))
            {
                id = m_NextGameplayEffectTreeId++;
                m_GameplayEffectTreeIds.Add(key, id);
            }

            return id;
        }

        private static bool MatchesAbilityFilter(
            AbilityConfig ability,
            string filter)
        {
            return string.IsNullOrWhiteSpace(filter) ||
                   MatchesFilter(GetAbilityDisplayName(ability), filter) ||
                   MatchesFilter(
                       AssetDatabase.GetAssetPath(ability),
                       filter);
        }

        private static bool MatchesGameplayEffectFilter(
            GameplayEffectConfig effect,
            string filter)
        {
            return string.IsNullOrWhiteSpace(filter) ||
                   MatchesFilter(GetGameplayEffectDisplayName(effect), filter) ||
                   MatchesFilter(AssetDatabase.GetAssetPath(effect), filter);
        }

        private static bool MatchesFilter(string value, string filter)
        {
            return string.IsNullOrWhiteSpace(filter) ||
                   value.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string GetAbilityDisplayName(AbilityConfig ability)
        {
            return ability != null &&
                   !string.IsNullOrWhiteSpace(ability.DebugName)
                ? ability.DebugName
                : ability != null
                    ? ability.name
                    : "Missing Ability";
        }

        private static string GetGameplayEffectDisplayName(
            GameplayEffectConfig effect)
        {
            return effect != null && !string.IsNullOrWhiteSpace(effect.DebugName)
                ? effect.DebugName
                : effect != null
                    ? effect.name
                    : "Missing Gameplay Effect";
        }

        private void CreateAbilityAsset()
        {
            string preferredFolder = GetSelectedAbilityFolder();
            if (string.IsNullOrEmpty(preferredFolder) &&
                !GASLiteEditorSettings.instance.TryGetDefaultAbilityRoot(
                    out preferredFolder))
            {
                ShowNotification(new GUIContent(
                    "Configure an Ability root in GASLite Settings."));
                OpenSettingsDocument();
                return;
            }

            ShowAbilityTypeMenu(preferredFolder);
        }

        private void CreateAbilityAsset(string preferredFolder)
        {
            ShowAbilityTypeMenu(preferredFolder);
        }

        private void ShowAbilityTypeMenu(string preferredFolder)
        {
            var types = new List<Type>();
            foreach (Type type in TypeCache.GetTypesDerivedFrom<AbilityConfig>())
            {
                if (!type.IsAbstract && !type.IsGenericType)
                {
                    types.Add(type);
                }
            }

            types.Sort((left, right) => string.Compare(
                GetAbilityTypeMenuPath(left),
                GetAbilityTypeMenuPath(right),
                StringComparison.OrdinalIgnoreCase));
            if (types.Count == 0)
            {
                EditorUtility.DisplayDialog(
                    "Create Ability Config",
                    "No concrete AbilityConfig types were found.",
                    "OK");
                return;
            }

            var menu = new GenericMenu();
            foreach (Type type in types)
            {
                Type selectedType = type;
                menu.AddItem(
                    new GUIContent(GetAbilityTypeMenuPath(selectedType)),
                    false,
                    () => CreateAbilityAsset(preferredFolder, selectedType));
            }

            menu.ShowAsContext();
        }

        private static string GetAbilityTypeMenuPath(Type type)
        {
            AbilityConfigMenuAttribute menu =
                type.GetCustomAttribute<AbilityConfigMenuAttribute>();
            return string.IsNullOrWhiteSpace(menu?.Path)
                ? ManagedReferenceTypeMenu.GetDisplayName(type)
                : menu.Path.Replace('\\', '/').Trim('/');
        }

        private void CreateAbilityAsset(
            string preferredFolder,
            Type abilityType)
        {
            string defaultName =
                ManagedReferenceTypeMenu.GetDisplayName(abilityType)
                    .Replace(" ", string.Empty);
            string selectedPath = EditorUtility.SaveFilePanelInProject(
                "Create Ability Config",
                defaultName,
                "asset",
                "Choose where to save the new AbilityConfig.",
                preferredFolder);
            if (string.IsNullOrEmpty(selectedPath))
            {
                return;
            }

            if (!GASLiteEditorSettings.instance.ContainsAbilityPath(
                    selectedPath))
            {
                EditorUtility.DisplayDialog(
                    "Create Ability Config",
                    "Choose a location inside one of the configured " +
                    "Ability roots.",
                    "OK");
                return;
            }

            string assetPath =
                AssetDatabase.GenerateUniqueAssetPath(selectedPath);
            var ability = CreateInstance(abilityType) as AbilityConfig;
            if (ability == null)
            {
                throw new InvalidOperationException(
                    $"Unable to create AbilityConfig of type " +
                    $"'{abilityType.FullName}'.");
            }

            ability.name = Path.GetFileNameWithoutExtension(assetPath);
            var serializedAbility = new SerializedObject(ability);
            serializedAbility.FindProperty("m_DebugName").stringValue =
                ability.name;
            serializedAbility.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(ability, assetPath);
            AssetDatabase.SaveAssets();

            RefreshAssets();
            OpenDocument(ability);
            Selection.activeObject = ability;
            EditorGUIUtility.PingObject(ability);
        }

        private string GetSelectedAbilityFolder()
        {
            if (m_AbilityTree?.selectedItem is
                AssetTreeNode<AbilityConfig> node)
            {
                if (node.IsFolder &&
                    AssetDatabase.IsValidFolder(node.FolderPath))
                {
                    return node.FolderPath;
                }

                if (node.Asset != null)
                {
                    string abilityPath =
                        AssetDatabase.GetAssetPath(node.Asset);
                    string folderPath = Path.GetDirectoryName(abilityPath)
                        ?.Replace('\\', '/');
                    if (AssetDatabase.IsValidFolder(folderPath))
                    {
                        return folderPath;
                    }
                }
            }

            return null;
        }

        private void MoveAbilityAsset(
            AbilityConfig ability,
            string sourcePath,
            string destinationPath)
        {
            if (ability == null ||
                string.IsNullOrEmpty(sourcePath) ||
                string.IsNullOrEmpty(destinationPath))
            {
                return;
            }

            if (!string.IsNullOrEmpty(
                    AssetDatabase.AssetPathToGUID(destinationPath)))
            {
                EditorUtility.DisplayDialog(
                    "Move AbilityConfig",
                    "The destination already contains an asset with " +
                    $"the same name:\n\n{destinationPath}",
                    "OK");
                return;
            }

            bool confirmed = EditorUtility.DisplayDialog(
                "Move AbilityConfig",
                $"Move '{GetAbilityDisplayName(ability)}'?\n\n" +
                $"From:\n{sourcePath}\n\n" +
                $"To:\n{destinationPath}\n\n" +
                "Asset references will be preserved. This move " +
                "cannot be undone from GASLite.",
                "Move",
                "Cancel");
            if (!confirmed)
            {
                return;
            }

            string abilityGuid = AssetDatabase.AssetPathToGUID(sourcePath);
            string moveError = null;
            m_IsAssetMutationInProgress = true;
            try
            {
                moveError = AssetDatabase.MoveAsset(
                    sourcePath,
                    destinationPath);
            }
            catch (Exception exception)
            {
                moveError = exception.Message;
            }
            finally
            {
                m_IsAssetMutationInProgress = false;
            }

            if (!string.IsNullOrEmpty(moveError))
            {
                EditorUtility.DisplayDialog(
                    "Move AbilityConfig",
                    $"Failed to move:\n{sourcePath}\n\n" +
                    $"Destination:\n{destinationPath}\n\n" +
                    moveError,
                    "OK");
                return;
            }

            RefreshAssets();
            Selection.activeObject = ability;
            if (!string.IsNullOrEmpty(abilityGuid) &&
                m_AbilityTree != null)
            {
                m_AbilityTree.SetSelectionById(
                    GetAbilityTreeId("ability:" + abilityGuid));
            }

            ShowNotification(new GUIContent(
                $"Moved to {Path.GetDirectoryName(destinationPath)}"));
        }

        private void MoveGameplayEffectAsset(
            GameplayEffectConfig effect,
            string sourcePath,
            string destinationPath)
        {
            if (effect == null ||
                string.IsNullOrEmpty(sourcePath) ||
                string.IsNullOrEmpty(destinationPath))
            {
                return;
            }

            if (!string.IsNullOrEmpty(
                    AssetDatabase.AssetPathToGUID(destinationPath)))
            {
                EditorUtility.DisplayDialog(
                    "Move GameplayEffectConfig",
                    "The destination already contains an asset with " +
                    $"the same name:\n\n{destinationPath}",
                    "OK");
                return;
            }

            bool confirmed = EditorUtility.DisplayDialog(
                "Move GameplayEffectConfig",
                $"Move '{GetGameplayEffectDisplayName(effect)}'?\n\n" +
                $"From:\n{sourcePath}\n\n" +
                $"To:\n{destinationPath}\n\n" +
                "Asset references will be preserved. This move " +
                "cannot be undone from GASLite.",
                "Move",
                "Cancel");
            if (!confirmed)
            {
                return;
            }

            string effectGuid = AssetDatabase.AssetPathToGUID(sourcePath);
            string moveError = null;
            m_IsAssetMutationInProgress = true;
            try
            {
                moveError = AssetDatabase.MoveAsset(
                    sourcePath,
                    destinationPath);
            }
            catch (Exception exception)
            {
                moveError = exception.Message;
            }
            finally
            {
                m_IsAssetMutationInProgress = false;
            }

            if (!string.IsNullOrEmpty(moveError))
            {
                EditorUtility.DisplayDialog(
                    "Move GameplayEffectConfig",
                    $"Failed to move:\n{sourcePath}\n\n" +
                    $"Destination:\n{destinationPath}\n\n" +
                    moveError,
                    "OK");
                return;
            }

            RefreshAssets();
            Selection.activeObject = effect;
            if (!string.IsNullOrEmpty(effectGuid) &&
                m_GameplayEffectTree != null)
            {
                m_GameplayEffectTree.SetSelectionById(
                    GetGameplayEffectTreeId("effect:" + effectGuid));
            }

            ShowNotification(new GUIContent(
                $"Moved to {Path.GetDirectoryName(destinationPath)}"));
        }

        private void DeleteSelectedAbility()
        {
            AbilityConfig ability =
                (m_AbilityTree?.selectedItem as
                    AssetTreeNode<AbilityConfig>)?.Asset;
            if (ability == null)
            {
                ShowNotification(new GUIContent(
                    "Select an AbilityConfig to delete."));
                return;
            }

            DeleteAbilityAsset(ability);
        }

        private void DeleteAbilityAsset(AbilityConfig ability)
        {
            if (ability == null)
            {
                return;
            }

            string assetPath = AssetDatabase.GetAssetPath(ability);
            if (string.IsNullOrEmpty(assetPath))
            {
                return;
            }

            string displayName = GetAbilityDisplayName(ability);
            bool confirmed = EditorUtility.DisplayDialog(
                "Delete AbilityConfig",
                $"Delete '{displayName}'?\n\n{assetPath}\n\n" +
                "This action cannot be undone.",
                "Delete",
                "Cancel");
            if (!confirmed)
            {
                return;
            }

            int openIndex = m_OpenDocuments.IndexOf(ability);
            bool wasActive = SameDocument(m_ActiveDocument, ability);
            if (wasActive)
            {
                if (openIndex >= 0)
                {
                    m_OpenDocuments.RemoveAt(openIndex);
                }

                Object next = m_OpenDocuments.Count == 0
                    ? null
                    : m_OpenDocuments[Mathf.Clamp(
                        openIndex - 1,
                        0,
                        m_OpenDocuments.Count - 1)];
                ActivateDocument(next);
            }

            bool deleted = false;
            string deleteError = null;
            m_IsAssetMutationInProgress = true;
            try
            {
                deleted = AssetDatabase.DeleteAsset(assetPath);
            }
            catch (Exception exception)
            {
                deleteError = exception.Message;
            }
            finally
            {
                m_IsAssetMutationInProgress = false;
            }

            if (!deleted)
            {
                if (wasActive)
                {
                    int restoreIndex = Mathf.Clamp(
                        openIndex,
                        0,
                        m_OpenDocuments.Count);
                    m_OpenDocuments.Insert(restoreIndex, ability);
                    ActivateDocument(ability);
                }

                string errorDetails = string.IsNullOrEmpty(deleteError)
                    ? string.Empty
                    : $"\n\n{deleteError}";
                EditorUtility.DisplayDialog(
                    "Delete AbilityConfig",
                    $"Failed to delete:\n{assetPath}{errorDetails}",
                    "OK");
                return;
            }

            if (!wasActive && openIndex >= 0)
            {
                m_OpenDocuments.RemoveAt(openIndex);
            }

            RefreshAssets();
        }

        private void CreateGameplayEffectAsset()
        {
            string preferredFolder = GetSelectedGameplayEffectFolder();
            if (string.IsNullOrEmpty(preferredFolder) &&
                !GASLiteEditorSettings.instance
                    .TryGetDefaultGameplayEffectRoot(out preferredFolder))
            {
                ShowNotification(new GUIContent(
                    "Configure a Gameplay Effect root in GASLite Settings."));
                OpenSettingsDocument();
                return;
            }

            CreateGameplayEffectAsset(preferredFolder);
        }

        private void CreateGameplayEffectAsset(string preferredFolder)
        {
            string selectedAssetPath = EditorUtility.SaveFilePanelInProject(
                "Create Gameplay Effect Config",
                "GameplayEffectConfig",
                "asset",
                "Choose where to save the new GameplayEffectConfig.",
                preferredFolder);
            if (string.IsNullOrEmpty(selectedAssetPath))
            {
                return;
            }

            if (!GASLiteEditorSettings.instance.ContainsGameplayEffectPath(
                    selectedAssetPath))
            {
                EditorUtility.DisplayDialog(
                    "Create Gameplay Effect Config",
                    "Choose a location inside one of the configured " +
                    "Gameplay Effect roots.",
                    "OK");
                return;
            }

            string assetPath =
                AssetDatabase.GenerateUniqueAssetPath(selectedAssetPath);
            var effect = CreateInstance<GameplayEffectConfig>();
            effect.name = Path.GetFileNameWithoutExtension(assetPath);
            AssetDatabase.CreateAsset(effect, assetPath);
            AssetDatabase.SaveAssets();

            RefreshAssets();
            OpenDocument(effect);
            Selection.activeObject = effect;
            EditorGUIUtility.PingObject(effect);
        }

        private string GetSelectedGameplayEffectFolder()
        {
            if (m_GameplayEffectTree?.selectedItem is
                AssetTreeNode<GameplayEffectConfig> node)
            {
                if (node.IsFolder &&
                    AssetDatabase.IsValidFolder(node.FolderPath))
                {
                    return node.FolderPath;
                }

                if (node.Asset != null)
                {
                    string effectPath = AssetDatabase.GetAssetPath(node.Asset);
                    string folderPath = Path.GetDirectoryName(effectPath)
                        ?.Replace('\\', '/');
                    if (AssetDatabase.IsValidFolder(folderPath))
                    {
                        return folderPath;
                    }
                }
            }

            return null;
        }

        private void DeleteSelectedGameplayEffect()
        {
            GameplayEffectConfig effect =
                (m_GameplayEffectTree?.selectedItem as
                    AssetTreeNode<GameplayEffectConfig>)?.Asset;
            if (effect == null)
            {
                ShowNotification(new GUIContent("Select a GameplayEffectConfig to delete."));
                return;
            }

            DeleteGameplayEffectAsset(effect);
        }

        private void DeleteGameplayEffectAsset(GameplayEffectConfig effect)
        {
            if (effect == null)
            {
                return;
            }

            string assetPath = AssetDatabase.GetAssetPath(effect);
            if (string.IsNullOrEmpty(assetPath))
            {
                return;
            }

            string displayName = GetGameplayEffectDisplayName(effect);
            bool confirmed = EditorUtility.DisplayDialog(
                "Delete GameplayEffectConfig",
                $"Delete '{displayName}'?\n\n{assetPath}\n\nThis action cannot be undone.",
                "Delete",
                "Cancel");
            if (!confirmed)
            {
                return;
            }

            int openIndex = m_OpenDocuments.IndexOf(effect);
            bool wasActive = SameDocument(m_ActiveDocument, effect);
            if (wasActive)
            {
                if (openIndex >= 0)
                {
                    m_OpenDocuments.RemoveAt(openIndex);
                }

                Object next = m_OpenDocuments.Count == 0
                    ? null
                    : m_OpenDocuments[Mathf.Clamp(openIndex - 1, 0, m_OpenDocuments.Count - 1)];
                ActivateDocument(next);
            }

            bool deleted = false;
            string deleteError = null;
            m_IsAssetMutationInProgress = true;
            try
            {
                deleted = AssetDatabase.DeleteAsset(assetPath);
            }
            catch (Exception exception)
            {
                deleteError = exception.Message;
            }
            finally
            {
                m_IsAssetMutationInProgress = false;
            }

            if (!deleted)
            {
                if (wasActive)
                {
                    int restoreIndex = Mathf.Clamp(openIndex, 0, m_OpenDocuments.Count);
                    m_OpenDocuments.Insert(restoreIndex, effect);
                    ActivateDocument(effect);
                }

                string details = string.IsNullOrEmpty(deleteError) ? string.Empty : $"\n\n{deleteError}";
                EditorUtility.DisplayDialog(
                    "Delete GameplayEffectConfig",
                    $"Failed to delete:\n{assetPath}{details}",
                    "OK");
                return;
            }

            if (!wasActive && openIndex >= 0)
            {
                m_OpenDocuments.RemoveAt(openIndex);
            }

            RefreshAssets();
        }

        private void OnProjectChanged()
        {
            if (!m_IsAssetMutationInProgress && m_AbilityTree != null)
            {
                RefreshAssets();
            }
        }

        private void OnSettingsChanged()
        {
            if (m_AbilityTree != null)
            {
                RefreshAssets(
                    !(m_ActiveDocument is GASLiteEditorSettings));
            }
        }

        private void OpenTagReference(long tagId)
        {
            ActivateGameplayTagWorkspace();
            m_GameplayTagWorkspace?.SelectTag(tagId);
        }

        private void OpenReferenceObject(Object target)
        {
            if (target is AbilitySystemConfig abilitySystem &&
                GASLiteEditorSettings.instance.ContainsAbilitySystemPath(
                    AssetDatabase.GetAssetPath(abilitySystem)))
            {
                ActivateAbilitySystemWorkspace();
                m_AbilitySystemWorkspace?.SelectConfig(abilitySystem);
                return;
            }
            if (target is AttributeConfig attribute &&
                GASLiteEditorSettings.instance.ContainsAttributePath(AssetDatabase.GetAssetPath(attribute)))
            {
                ActivateAttributeWorkspace();
                m_AttributeWorkspace?.SelectAttribute(attribute);
                return;
            }
            OpenDocument(target);
        }

        private void OpenReferencesObject(Object target)
        {
            ActivateReferencesWorkspace();
            m_ReferencesWorkspace?.SelectObject(target);
        }

        private void OpenReferencesAttribute(AttributeConfig attribute)
        {
            OpenReferencesObject(attribute);
        }

        private void OpenReferencesTag(long tagId)
        {
            ActivateReferencesWorkspace();
            m_ReferencesWorkspace?.SelectTag(tagId);
        }

        private static bool SameDocument(Object left, Object right)
        {
            return left == right;
        }
    }
}
