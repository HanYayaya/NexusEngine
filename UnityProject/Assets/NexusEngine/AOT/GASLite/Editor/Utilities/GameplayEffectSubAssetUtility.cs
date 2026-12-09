using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GameLogic.Combat.GAS.Editor
{
    internal static class GameplayEffectSubAssetUtility
    {
        internal static bool IsEmbedded(GameplayEffectConfig effect)
        {
            return effect != null && AssetDatabase.IsSubAsset(effect);
        }

        internal static bool IsEmbeddedIn(GameplayEffectConfig effect, Object owner)
        {
            if (!IsEmbedded(effect) || owner == null)
            {
                return false;
            }

            return string.Equals(
                AssetDatabase.GetAssetPath(effect),
                AssetDatabase.GetAssetPath(owner),
                StringComparison.OrdinalIgnoreCase);
        }

        internal static GameplayEffectConfig CreateEmbedded(
            AbilityConfig owner,
            string preferredName,
            GameplayEffectConfig source = null)
        {
            string ownerPath = AssetDatabase.GetAssetPath(owner);
            if (string.IsNullOrEmpty(ownerPath) || !AssetDatabase.IsMainAsset(owner))
            {
                throw new InvalidOperationException(
                    "An embedded Gameplay Effect requires a saved AbilityConfig asset.");
            }

            var effect = ScriptableObject.CreateInstance<GameplayEffectConfig>();
            if (source != null)
            {
                EditorUtility.CopySerialized(source, effect);
            }

            effect.name = GetUniqueSubAssetName(ownerPath, preferredName);
            AssetDatabase.AddObjectToAsset(effect, owner);
            Undo.RegisterCreatedObjectUndo(effect, "Create Embedded Gameplay Effect");
            EditorUtility.SetDirty(owner);
            EditorUtility.SetDirty(effect);
            return effect;
        }

        internal static GameplayEffectConfig CreateSharedCopy(
            GameplayEffectConfig source,
            string assetPath)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            var effect = ScriptableObject.CreateInstance<GameplayEffectConfig>();
            EditorUtility.CopySerialized(source, effect);
            effect.name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            AssetDatabase.CreateAsset(effect, assetPath);
            Undo.RegisterCreatedObjectUndo(effect, "Create Shared Gameplay Effect");
            AssetDatabase.SaveAssets();
            return effect;
        }

        internal static void DestroyEmbedded(GameplayEffectConfig effect)
        {
            if (!IsEmbedded(effect))
            {
                return;
            }

            Undo.DestroyObjectImmediate(effect);
        }

        internal static bool IsReferenced(
            SerializedObject owner,
            GameplayEffectConfig effect)
        {
            if (owner == null || effect == null || owner.targetObject == null)
            {
                return false;
            }

            owner.UpdateIfRequiredOrScript();
            SerializedProperty iterator = owner.GetIterator();
            bool hasProperty = iterator.Next(true);
            while (hasProperty)
            {
                if (iterator.propertyType == SerializedPropertyType.ObjectReference &&
                    iterator.objectReferenceValue == effect)
                {
                    return true;
                }

                hasProperty = iterator.Next(true);
            }

            return false;
        }

        private static string GetUniqueSubAssetName(
            string ownerPath,
            string preferredName)
        {
            string baseName = string.IsNullOrWhiteSpace(preferredName)
                ? "Gameplay Effect"
                : preferredName.Trim();
            var existingNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(ownerPath);
            for (int i = 0; i < assets.Length; i++)
            {
                existingNames.Add(assets[i].name);
            }

            if (!existingNames.Contains(baseName))
            {
                return baseName;
            }

            for (int suffix = 2; ; suffix++)
            {
                string candidate = $"{baseName} {suffix}";
                if (!existingNames.Contains(candidate))
                {
                    return candidate;
                }
            }
        }
    }
}
