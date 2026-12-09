using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GameLogic.Combat.GAS.Editor
{
    [Serializable]
    internal sealed class AssetRootSetting
    {
        [SerializeField]
        private string m_DisplayName;

        [SerializeField]
        private string m_FolderGuid;

        [SerializeField]
        private bool m_IsDefault;

        internal AssetRootSetting(
            string displayName,
            string folderGuid,
            bool isDefault)
        {
            m_DisplayName = displayName;
            m_FolderGuid = folderGuid;
            m_IsDefault = isDefault;
        }

        internal string DisplayName
        {
            get => m_DisplayName;
            set => m_DisplayName = value;
        }

        internal string FolderGuid
        {
            get => m_FolderGuid;
            set => m_FolderGuid = value;
        }

        internal bool IsDefault
        {
            get => m_IsDefault;
            set => m_IsDefault = value;
        }

        internal string FolderPath =>
            AssetDatabase.GUIDToAssetPath(m_FolderGuid);
    }

    [FilePath(
        "ProjectSettings/GASLiteEditorSettings.asset",
        FilePathAttribute.Location.ProjectFolder)]
    internal sealed class GASLiteEditorSettings
        : ScriptableSingleton<GASLiteEditorSettings>
    {
        [SerializeField]
        private List<AssetRootSetting> m_AbilityRoots =
            new List<AssetRootSetting>();

        [SerializeField]
        private List<AssetRootSetting> m_GameplayEffectRoots =
            new List<AssetRootSetting>();

        [SerializeField]
        private List<AssetRootSetting> m_AttributeRoots =
            new List<AssetRootSetting>();

        [SerializeField]
        private List<AssetRootSetting> m_AbilitySystemRoots =
            new List<AssetRootSetting>();

        [SerializeField]
        private string m_GameplayTagConfigGuid;

        internal static event Action Changed;

        internal IReadOnlyList<AssetRootSetting> AbilityRoots
        {
            get
            {
                if (m_AbilityRoots == null)
                {
                    m_AbilityRoots = new List<AssetRootSetting>();
                }

                return m_AbilityRoots;
            }
        }

        internal IReadOnlyList<AssetRootSetting> GameplayEffectRoots
        {
            get
            {
                if (m_GameplayEffectRoots == null)
                {
                    m_GameplayEffectRoots = new List<AssetRootSetting>();
                }

                return m_GameplayEffectRoots;
            }
        }

        internal IReadOnlyList<AssetRootSetting> AttributeRoots
        {
            get
            {
                if (m_AttributeRoots == null)
                {
                    m_AttributeRoots = new List<AssetRootSetting>();
                }

                return m_AttributeRoots;
            }
        }

        internal IReadOnlyList<AssetRootSetting> AbilitySystemRoots
        {
            get
            {
                if (m_AbilitySystemRoots == null)
                {
                    m_AbilitySystemRoots = new List<AssetRootSetting>();
                }

                return m_AbilitySystemRoots;
            }
        }

        internal GameplayTagConfig GameplayTagConfig
        {
            get
            {
                string path = AssetDatabase.GUIDToAssetPath(m_GameplayTagConfigGuid);
                return string.IsNullOrEmpty(path)
                    ? null
                    : AssetDatabase.LoadAssetAtPath<GameplayTagConfig>(path);
            }
        }

        internal void SetGameplayTagConfig(GameplayTagConfig config)
        {
            string guid = string.Empty;
            if (config != null)
            {
                string path = AssetDatabase.GetAssetPath(config);
                if (string.IsNullOrEmpty(path) || !AssetDatabase.IsMainAsset(config))
                {
                    throw new ArgumentException(
                        "Gameplay Tag Config must be a main project asset.",
                        nameof(config));
                }
                guid = AssetDatabase.AssetPathToGUID(path);
            }

            if (string.Equals(m_GameplayTagConfigGuid, guid, StringComparison.Ordinal))
            {
                return;
            }

            m_GameplayTagConfigGuid = guid;
            SaveAndNotify();
        }

        internal bool AddAbilityRoot(string folderPath)
        {
            return AddRoot(m_AbilityRoots, folderPath);
        }

        internal bool SetAbilityRootFolder(int index, string folderPath)
        {
            return SetRootFolder(m_AbilityRoots, index, folderPath);
        }

        internal void SetAbilityRootName(int index, string displayName)
        {
            SetRootName(m_AbilityRoots, index, displayName);
        }

        internal void SetDefaultAbilityRoot(int index)
        {
            SetDefaultRoot(m_AbilityRoots, index);
        }

        internal void RemoveAbilityRoot(int index)
        {
            RemoveRoot(m_AbilityRoots, index);
        }

        internal bool TryGetDefaultAbilityRoot(out string folderPath)
        {
            return TryGetDefaultRoot(AbilityRoots, out folderPath);
        }

        internal bool ContainsAbilityPath(string assetPath)
        {
            return ContainsPath(AbilityRoots, assetPath);
        }

        internal bool AddGameplayEffectRoot(string folderPath)
        {
            return AddRoot(m_GameplayEffectRoots, folderPath);
        }

        internal bool SetGameplayEffectRootFolder(
            int index,
            string folderPath)
        {
            return SetRootFolder(m_GameplayEffectRoots, index, folderPath);
        }

        internal void SetGameplayEffectRootName(
            int index,
            string displayName)
        {
            SetRootName(m_GameplayEffectRoots, index, displayName);
        }

        internal void SetDefaultGameplayEffectRoot(int index)
        {
            SetDefaultRoot(m_GameplayEffectRoots, index);
        }

        internal void RemoveGameplayEffectRoot(int index)
        {
            RemoveRoot(m_GameplayEffectRoots, index);
        }

        internal bool TryGetDefaultGameplayEffectRoot(out string folderPath)
        {
            return TryGetDefaultRoot(GameplayEffectRoots, out folderPath);
        }

        internal bool ContainsGameplayEffectPath(string assetPath)
        {
            return ContainsPath(GameplayEffectRoots, assetPath);
        }

        internal bool AddAttributeRoot(string folderPath)
        {
            return AddRoot(m_AttributeRoots, folderPath);
        }

        internal bool SetAttributeRootFolder(int index, string folderPath)
        {
            return SetRootFolder(m_AttributeRoots, index, folderPath);
        }

        internal void SetAttributeRootName(int index, string displayName)
        {
            SetRootName(m_AttributeRoots, index, displayName);
        }

        internal void SetDefaultAttributeRoot(int index)
        {
            SetDefaultRoot(m_AttributeRoots, index);
        }

        internal void RemoveAttributeRoot(int index)
        {
            RemoveRoot(m_AttributeRoots, index);
        }

        internal bool TryGetDefaultAttributeRoot(out string folderPath)
        {
            return TryGetDefaultRoot(AttributeRoots, out folderPath);
        }

        internal bool ContainsAttributePath(string assetPath)
        {
            return ContainsPath(AttributeRoots, assetPath);
        }

        internal bool AddAbilitySystemRoot(string folderPath)
        {
            return AddRoot(m_AbilitySystemRoots, folderPath);
        }

        internal bool SetAbilitySystemRootFolder(int index, string folderPath)
        {
            return SetRootFolder(m_AbilitySystemRoots, index, folderPath);
        }

        internal void SetAbilitySystemRootName(int index, string displayName)
        {
            SetRootName(m_AbilitySystemRoots, index, displayName);
        }

        internal void SetDefaultAbilitySystemRoot(int index)
        {
            SetDefaultRoot(m_AbilitySystemRoots, index);
        }

        internal void RemoveAbilitySystemRoot(int index)
        {
            RemoveRoot(m_AbilitySystemRoots, index);
        }

        internal bool TryGetDefaultAbilitySystemRoot(out string folderPath)
        {
            return TryGetDefaultRoot(AbilitySystemRoots, out folderPath);
        }

        internal bool ContainsAbilitySystemPath(string assetPath)
        {
            return ContainsPath(AbilitySystemRoots, assetPath);
        }

        internal static bool IsPathInsideRoot(
            string assetPath,
            string rootPath)
        {
            if (string.IsNullOrEmpty(assetPath) ||
                string.IsNullOrEmpty(rootPath))
            {
                return false;
            }

            string normalizedAsset = assetPath.Replace('\\', '/');
            string normalizedRoot = rootPath
                .Replace('\\', '/')
                .TrimEnd('/');
            return normalizedAsset.Equals(
                       normalizedRoot,
                       StringComparison.OrdinalIgnoreCase) ||
                   normalizedAsset.StartsWith(
                       normalizedRoot + "/",
                       StringComparison.OrdinalIgnoreCase);
        }

        private bool AddRoot(List<AssetRootSetting> roots, string folderPath)
        {
            string guid = AssetDatabase.AssetPathToGUID(folderPath);
            if (string.IsNullOrEmpty(guid) || FindRootIndex(roots, guid) >= 0)
            {
                return false;
            }

            roots.Add(new AssetRootSetting(
                Path.GetFileName(folderPath),
                guid,
                roots.Count == 0));
            SaveAndNotify();
            return true;
        }

        private bool SetRootFolder(
            List<AssetRootSetting> roots,
            int index,
            string folderPath)
        {
            if (!IsValidIndex(roots, index))
            {
                return false;
            }

            string guid = AssetDatabase.AssetPathToGUID(folderPath);
            int existingIndex = FindRootIndex(roots, guid);
            if (string.IsNullOrEmpty(guid) ||
                existingIndex >= 0 && existingIndex != index)
            {
                return false;
            }

            roots[index].FolderGuid = guid;
            SaveAndNotify();
            return true;
        }

        private void SetRootName(
            List<AssetRootSetting> roots,
            int index,
            string displayName)
        {
            if (!IsValidIndex(roots, index))
            {
                return;
            }

            roots[index].DisplayName = displayName;
            SaveAndNotify();
        }

        private void SetDefaultRoot(List<AssetRootSetting> roots, int index)
        {
            if (!IsValidIndex(roots, index))
            {
                return;
            }

            for (int i = 0; i < roots.Count; i++)
            {
                roots[i].IsDefault = i == index;
            }

            SaveAndNotify();
        }

        private void RemoveRoot(List<AssetRootSetting> roots, int index)
        {
            if (!IsValidIndex(roots, index))
            {
                return;
            }

            bool removedDefault = roots[index].IsDefault;
            roots.RemoveAt(index);
            if (removedDefault && roots.Count > 0)
            {
                roots[0].IsDefault = true;
            }

            SaveAndNotify();
        }

        private static bool TryGetDefaultRoot(
            IReadOnlyList<AssetRootSetting> roots,
            out string folderPath)
        {
            folderPath = null;
            for (int i = 0; i < roots.Count; i++)
            {
                AssetRootSetting root = roots[i];
                if (root.IsDefault &&
                    AssetDatabase.IsValidFolder(root.FolderPath))
                {
                    folderPath = root.FolderPath;
                    return true;
                }
            }

            for (int i = 0; i < roots.Count; i++)
            {
                if (AssetDatabase.IsValidFolder(roots[i].FolderPath))
                {
                    folderPath = roots[i].FolderPath;
                    return true;
                }
            }

            return false;
        }

        private static bool ContainsPath(
            IReadOnlyList<AssetRootSetting> roots,
            string assetPath)
        {
            for (int i = 0; i < roots.Count; i++)
            {
                if (IsPathInsideRoot(assetPath, roots[i].FolderPath))
                {
                    return true;
                }
            }

            return false;
        }

        private static int FindRootIndex(
            IReadOnlyList<AssetRootSetting> roots,
            string guid)
        {
            if (string.IsNullOrEmpty(guid))
            {
                return -1;
            }

            for (int i = 0; i < roots.Count; i++)
            {
                if (string.Equals(
                        roots[i].FolderGuid,
                        guid,
                        StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool IsValidIndex(
            IReadOnlyList<AssetRootSetting> roots,
            int index)
        {
            return index >= 0 && index < roots.Count;
        }

        private void SaveAndNotify()
        {
            Save(true);
            Changed?.Invoke();
        }
    }

    internal sealed class GASLiteSettingsProvider : SettingsProvider
    {
        private enum RootKind
        {
            Ability,
            GameplayEffect,
            Attribute,
            AbilitySystem,
        }

        internal const string ProviderPath = "Project/GASLite";

        private const string StyleSheetPath =
            "Assets/GameScripts/GASLite/Editor/Window/GASLiteEditorWindow.uss";

        private GASLiteSettingsProvider()
            : base(ProviderPath, SettingsScope.Project)
        {
            label = "GASLite";
            keywords = new HashSet<string>(new[]
            {
                "GASLite",
                "Ability",
                "Gameplay Effect",
                "Attribute",
                "Ability System",
                "Tag",
                "Root",
                "Folder",
            });
            activateHandler = (_, root) => BuildSettings(root);
        }

        [SettingsProvider]
        private static SettingsProvider CreateProvider()
        {
            return new GASLiteSettingsProvider();
        }

        internal static void BuildSettings(VisualElement root)
        {
            root.Clear();
            root.AddToClassList("gas-settings-page");
            StyleSheet styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(
                StyleSheetPath);
            if (styleSheet != null && !root.styleSheets.Contains(styleSheet))
            {
                root.styleSheets.Add(styleSheet);
            }

            var title = new Label("GASLite");
            title.AddToClassList("gas-settings-title");
            root.Add(title);

            var description = new Label(
                "Resource roots define which folders appear in the " +
                "GASLite trees. Paths are stored by folder GUID.");
            description.AddToClassList("gas-settings-description");
            root.Add(description);

            root.Add(CreateGameplayTagSection());
            root.Add(CreateRootSection(root, RootKind.Ability));
            root.Add(CreateRootSection(root, RootKind.GameplayEffect));
            root.Add(CreateRootSection(root, RootKind.Attribute));
            root.Add(CreateRootSection(root, RootKind.AbilitySystem));
        }

        private static VisualElement CreateGameplayTagSection()
        {
            var section = new VisualElement();
            section.AddToClassList("gas-settings-section");

            var title = new Label("Gameplay Tag Config");
            title.AddToClassList("gas-settings-section-title");
            section.Add(title);

            var field = new ObjectField("Config")
            {
                objectType = typeof(GameplayTagConfig),
                allowSceneObjects = false,
                value = GASLiteEditorSettings.instance.GameplayTagConfig,
            };
            field.AddToClassList("gas-settings-tag-config");
            field.RegisterValueChangedCallback(evt =>
                GASLiteEditorSettings.instance.SetGameplayTagConfig(
                    evt.newValue as GameplayTagConfig));
            section.Add(field);

            if (field.value == null)
            {
                section.Add(new HelpBox(
                    "Choose or create one GameplayTagConfig for the project-wide Tag tree.",
                    HelpBoxMessageType.Info));
            }
            return section;
        }

        private static VisualElement CreateRootSection(
            VisualElement settingsRoot,
            RootKind kind)
        {
            string resourceName = GetResourceName(kind);
            var section = new VisualElement();
            section.AddToClassList("gas-settings-section");

            var sectionTitle = new Label(resourceName + " Roots");
            sectionTitle.AddToClassList("gas-settings-section-title");
            section.Add(sectionTitle);

            IReadOnlyList<AssetRootSetting> roots = GetRoots(kind);
            if (roots.Count == 0)
            {
                section.Add(new HelpBox(
                    $"Add at least one {resourceName} root before " +
                    $"creating or browsing {resourceName} assets.",
                    HelpBoxMessageType.Info));
            }

            for (int i = 0; i < roots.Count; i++)
            {
                section.Add(CreateRootRow(
                    settingsRoot,
                    i,
                    roots[i],
                    kind));
            }

            var addButton = new Button(() =>
            {
                if (!TrySelectProjectFolder(
                        $"Select {resourceName} Root",
                        out string folderPath))
                {
                    return;
                }

                bool added = AddRoot(kind, folderPath);
                if (!added)
                {
                    EditorUtility.DisplayDialog(
                        resourceName + " Root",
                        "That folder is already configured or is invalid.",
                        "OK");
                    return;
                }

                BuildSettings(settingsRoot);
            })
            {
                text = $"Add {resourceName} Root",
            };
            addButton.AddToClassList("gas-settings-add-root");
            section.Add(addButton);
            return section;
        }

        private static VisualElement CreateRootRow(
            VisualElement settingsRoot,
            int index,
            AssetRootSetting setting,
            RootKind kind)
        {
            string resourceName = GetResourceName(kind);
            var card = new VisualElement();
            card.AddToClassList("gas-settings-root-card");

            var nameRow = CreateRootFieldRow("Display Name");
            var nameField = new TextField
            {
                value = setting.DisplayName,
                tooltip = "Leave empty to show this root's contents " +
                          "directly at the top level.",
            };
            nameField.AddToClassList("gas-settings-root-name");
            nameField.RegisterValueChangedCallback(evt =>
            {
                SetRootName(kind, index, evt.newValue);
            });
            nameRow.Add(nameField);
            card.Add(nameRow);

            var pathRow = CreateRootFieldRow("Folder");

            var pathLabel = new Label(string.IsNullOrEmpty(setting.FolderPath)
                ? "Missing folder"
                : setting.FolderPath);
            pathLabel.tooltip = setting.FolderPath;
            pathLabel.AddToClassList("gas-settings-root-path");
            pathRow.Add(pathLabel);

            var changeButton = new Button(() =>
            {
                if (!TrySelectProjectFolder(
                        $"Select {resourceName} Root",
                        out string folderPath))
                {
                    return;
                }

                bool changed = SetRootFolder(kind, index, folderPath);
                if (!changed)
                {
                    EditorUtility.DisplayDialog(
                        resourceName + " Root",
                        "That folder is already configured or is invalid.",
                        "OK");
                    return;
                }

                BuildSettings(settingsRoot);
            })
            {
                text = "Change",
            };
            changeButton.AddToClassList("gas-settings-root-action");
            pathRow.Add(changeButton);

            var removeButton = new Button(() =>
            {
                RemoveRoot(kind, index);

                BuildSettings(settingsRoot);
            })
            {
                text = "Remove",
            };
            removeButton.AddToClassList("gas-settings-root-action");
            pathRow.Add(removeButton);
            card.Add(pathRow);

            var defaultRow = CreateRootFieldRow("Creation");
            var defaultToggle = new Toggle("Use as default root")
            {
                value = setting.IsDefault,
            };
            defaultToggle.AddToClassList("gas-settings-root-default");
            defaultToggle.RegisterValueChangedCallback(evt =>
            {
                if (!evt.newValue)
                {
                    defaultToggle.SetValueWithoutNotify(true);
                    return;
                }

                SetDefaultRoot(kind, index);

                BuildSettings(settingsRoot);
            });
            defaultRow.Add(defaultToggle);
            card.Add(defaultRow);

            if (!AssetDatabase.IsValidFolder(setting.FolderPath))
            {
                card.Add(new HelpBox(
                    "The configured folder no longer exists.",
                    HelpBoxMessageType.Warning));
            }

            return card;
        }

        private static string GetResourceName(RootKind kind)
        {
            switch (kind)
            {
                case RootKind.Ability:
                    return "Ability";
                case RootKind.GameplayEffect:
                    return "Gameplay Effect";
                case RootKind.Attribute:
                    return "Attribute";
                case RootKind.AbilitySystem:
                    return "Ability System";
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        private static IReadOnlyList<AssetRootSetting> GetRoots(RootKind kind)
        {
            switch (kind)
            {
                case RootKind.Ability:
                    return GASLiteEditorSettings.instance.AbilityRoots;
                case RootKind.GameplayEffect:
                    return GASLiteEditorSettings.instance.GameplayEffectRoots;
                case RootKind.Attribute:
                    return GASLiteEditorSettings.instance.AttributeRoots;
                case RootKind.AbilitySystem:
                    return GASLiteEditorSettings.instance.AbilitySystemRoots;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        private static bool AddRoot(RootKind kind, string folderPath)
        {
            switch (kind)
            {
                case RootKind.Ability:
                    return GASLiteEditorSettings.instance.AddAbilityRoot(folderPath);
                case RootKind.GameplayEffect:
                    return GASLiteEditorSettings.instance.AddGameplayEffectRoot(folderPath);
                case RootKind.Attribute:
                    return GASLiteEditorSettings.instance.AddAttributeRoot(folderPath);
                case RootKind.AbilitySystem:
                    return GASLiteEditorSettings.instance.AddAbilitySystemRoot(folderPath);
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        private static bool SetRootFolder(RootKind kind, int index, string folderPath)
        {
            switch (kind)
            {
                case RootKind.Ability:
                    return GASLiteEditorSettings.instance.SetAbilityRootFolder(index, folderPath);
                case RootKind.GameplayEffect:
                    return GASLiteEditorSettings.instance.SetGameplayEffectRootFolder(index, folderPath);
                case RootKind.Attribute:
                    return GASLiteEditorSettings.instance.SetAttributeRootFolder(index, folderPath);
                case RootKind.AbilitySystem:
                    return GASLiteEditorSettings.instance.SetAbilitySystemRootFolder(index, folderPath);
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        private static void SetRootName(RootKind kind, int index, string displayName)
        {
            switch (kind)
            {
                case RootKind.Ability:
                    GASLiteEditorSettings.instance.SetAbilityRootName(index, displayName);
                    break;
                case RootKind.GameplayEffect:
                    GASLiteEditorSettings.instance.SetGameplayEffectRootName(index, displayName);
                    break;
                case RootKind.Attribute:
                    GASLiteEditorSettings.instance.SetAttributeRootName(index, displayName);
                    break;
                case RootKind.AbilitySystem:
                    GASLiteEditorSettings.instance.SetAbilitySystemRootName(index, displayName);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        private static void SetDefaultRoot(RootKind kind, int index)
        {
            switch (kind)
            {
                case RootKind.Ability:
                    GASLiteEditorSettings.instance.SetDefaultAbilityRoot(index);
                    break;
                case RootKind.GameplayEffect:
                    GASLiteEditorSettings.instance.SetDefaultGameplayEffectRoot(index);
                    break;
                case RootKind.Attribute:
                    GASLiteEditorSettings.instance.SetDefaultAttributeRoot(index);
                    break;
                case RootKind.AbilitySystem:
                    GASLiteEditorSettings.instance.SetDefaultAbilitySystemRoot(index);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        private static void RemoveRoot(RootKind kind, int index)
        {
            switch (kind)
            {
                case RootKind.Ability:
                    GASLiteEditorSettings.instance.RemoveAbilityRoot(index);
                    break;
                case RootKind.GameplayEffect:
                    GASLiteEditorSettings.instance.RemoveGameplayEffectRoot(index);
                    break;
                case RootKind.Attribute:
                    GASLiteEditorSettings.instance.RemoveAttributeRoot(index);
                    break;
                case RootKind.AbilitySystem:
                    GASLiteEditorSettings.instance.RemoveAbilitySystemRoot(index);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        private static VisualElement CreateRootFieldRow(string labelText)
        {
            var row = new VisualElement();
            row.AddToClassList("gas-settings-root-row");

            var label = new Label(labelText);
            label.AddToClassList("gas-settings-root-field-label");
            row.Add(label);
            return row;
        }

        private static bool TrySelectProjectFolder(
            string title,
            out string assetPath)
        {
            string selectedPath = EditorUtility.OpenFolderPanel(
                title,
                Application.dataPath,
                string.Empty);
            if (string.IsNullOrEmpty(selectedPath))
            {
                assetPath = null;
                return false;
            }

            assetPath = FileUtil.GetProjectRelativePath(selectedPath)
                .Replace('\\', '/')
                .TrimEnd('/');
            bool isInsideAssets = assetPath.Equals(
                                      "Assets",
                                      StringComparison.OrdinalIgnoreCase) ||
                                  assetPath.StartsWith(
                                      "Assets/",
                                      StringComparison.OrdinalIgnoreCase);
            if (!isInsideAssets)
            {
                EditorUtility.DisplayDialog(
                    "GASLite Root",
                    "Choose a folder inside this Unity project.",
                    "OK");
                assetPath = null;
                return false;
            }

            if (!AssetDatabase.IsValidFolder(assetPath) && Directory.Exists(selectedPath))
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            if (AssetDatabase.IsValidFolder(assetPath))
            {
                return true;
            }

            EditorUtility.DisplayDialog(
                "GASLite Root",
                "Choose a folder inside this Unity project.",
                "OK");
            assetPath = null;
            return false;
        }
    }
}
