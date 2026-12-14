using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using VoxelWorld.Runtime;
using Log = NexusEngine.Log;

namespace VoxelWorld.Editor
{
    [InitializeOnLoad]
    [CustomEditor(typeof(DynamicVoxelObject))]
    public sealed class DynamicVoxelObjectEditor : UnityEditor.Editor
    {
        private static readonly List<DynamicVoxelObject> m_VisibleObjects = new List<DynamicVoxelObject>();

        static DynamicVoxelObjectEditor()
        {
            // Draw dynamic previews directly from the SceneView callback. This keeps
            // the preview independent from the SceneView Gizmos master switch and
            // from VoxelWorldData's preview/filter settings.
            SceneView.duringSceneGui += OnSceneGUI;
        }

        private void OnDisable()
        {
            SceneView.RepaintAll();
        }

        public override void OnInspectorGUI()
        {
            DynamicVoxelObject dynamicObject = (DynamicVoxelObject)target;
            serializedObject.Update();
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("m_Asset"),
                new GUIContent("Dynamic Voxel Asset"));
            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("m_ShowBakedInSceneView"),
                new GUIContent("Show Baked Voxels In SceneView"));
            bool propertiesChanged = EditorGUI.EndChangeCheck();
            serializedObject.ApplyModifiedProperties();

            DynamicVoxelAsset asset = dynamicObject.Asset;
            if (asset != null)
            {
                SerializedObject assetSerializedObject = new SerializedObject(asset);
                assetSerializedObject.Update();
                EditorGUILayout.PropertyField(
                    assetSerializedObject.FindProperty("m_Settings"),
                    new GUIContent("Voxel Settings"),
                    true);
                EditorGUILayout.PropertyField(
                    assetSerializedObject.FindProperty("m_Voxels"),
                    new GUIContent("Baked Voxels"),
                    true);
                if (assetSerializedObject.ApplyModifiedProperties())
                {
                    dynamicObject.Release();
                    EditorUtility.SetDirty(asset);
                    AssetDatabase.SaveAssets();
                    propertiesChanged = true;
                }

                if (!VoxelWorldSettingsValidation.TryValidate(asset.Settings, out string settingsError))
                {
                    EditorGUILayout.HelpBox(settingsError, MessageType.Error);
                }
            }

            if (propertiesChanged)
            {
                SceneView.RepaintAll();
            }

            // Capture button clicks before performing AssetDatabase/Undo work.
            // Those operations may trigger an immediate GUI exit or repaint;
            // running them inside a layout scope causes EndLayoutGroup errors.
            EditorGUILayout.BeginHorizontal();
            bool bakeRequested = GUILayout.Button("Bake");
            bool clearRequested = GUILayout.Button("Clear");
            EditorGUILayout.EndHorizontal();

            if (bakeRequested)
            {
                BakeObject(dynamicObject);
            }

            if (clearRequested)
            {
                Clear(dynamicObject);
            }
        }

        private static void OnSceneGUI(SceneView sceneView)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            m_VisibleObjects.Clear();
            DynamicVoxelObject[] objects = Object.FindObjectsOfType<DynamicVoxelObject>(true);
            for (int i = 0; i < objects.Length; i++)
            {
                DynamicVoxelObject dynamicObject = objects[i];
                if (dynamicObject != null
                    && dynamicObject.isActiveAndEnabled
                    && dynamicObject.ShowBakedInSceneView
                    && dynamicObject.BakedVoxelCount > 0)
                {
                    m_VisibleObjects.Add(dynamicObject);
                }
            }

            for (int i = 0; i < m_VisibleObjects.Count; i++)
            {
                DrawBakedVoxels(m_VisibleObjects[i]);
            }
        }

        private static void DrawBakedVoxels(DynamicVoxelObject dynamicObject)
        {
            VoxelWorldSettings settings;
            try
            {
                settings = dynamicObject.Settings;
                if (settings == null)
                {
                    return;
                }

                if (!VoxelWorldSettingsValidation.TryValidate(settings, out _))
                {
                    return;
                }
            }
            catch (System.InvalidOperationException)
            {
                return;
            }

            // Baked coordinates are always local to this object's transform.
            Matrix4x4 previewMatrix = dynamicObject.transform.localToWorldMatrix;

            Matrix4x4 previousMatrix = Handles.matrix;
            Color previousColor = Handles.color;
            CompareFunction previousZTest = Handles.zTest;
            Handles.matrix = previewMatrix;
            // Baked voxels are often inside the source collider. Always draw the
            // wireframe on top so the preview remains visible through opaque meshes.
            Handles.zTest = CompareFunction.Always;
            Handles.color = new Color(0.2f, 1f, 0.35f, 0.85f);
            foreach (VoxelCoordinate coordinate in dynamicObject.GetBakedVoxels())
            {
                Handles.DrawWireCube(coordinate.ToWorldCenter(settings), settings.VoxelSize);
            }

            Handles.color = previousColor;
            Handles.zTest = previousZTest;
            Handles.matrix = previousMatrix;
        }

        internal static void BakeObject(DynamicVoxelObject dynamicObject)
        {
            if (!EnsureAsset(dynamicObject))
            {
                return;
            }

            if (!VoxelWorldSettingsValidation.TryValidate(dynamicObject.Settings, out string settingsError))
            {
                Log.Error(dynamicObject, "Dynamic voxel baking failed: {0}", settingsError);
                return;
            }

            try
            {
                Undo.RecordObject(dynamicObject.Asset, "Bake Dynamic Voxel Data");
                dynamicObject.Release();
                dynamicObject.SetBakedVoxels(System.Array.Empty<VoxelCoordinate>());

                VoxelWorldBakeContext context = new VoxelWorldBakeContext(dynamicObject.Settings, dynamicObject);
                int colliderCount = VoxelWorldBoxColliderVoxelizer.Voxelize(dynamicObject.transform, context);
                colliderCount += VoxelWorldMeshColliderVoxelizer.Voxelize(dynamicObject.transform, context);
                context.Apply(null);

                EditorUtility.SetDirty(dynamicObject.Asset);
                AssetDatabase.SaveAssets();
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(dynamicObject.gameObject.scene);
                SceneView.RepaintAll();

                if (colliderCount == 0)
                {
                    Log.Warning(dynamicObject, "No eligible BoxCollider or MeshCollider was found for this DynamicVoxelObject.");
                }
            }
            catch (System.Exception exception)
            {
                Log.Exception(new System.InvalidOperationException("Dynamic voxel baking failed.", exception), dynamicObject);
            }
        }

        private static void Clear(DynamicVoxelObject dynamicObject)
        {
            if (dynamicObject.Asset == null)
            {
                return;
            }

            Undo.RecordObject(dynamicObject.Asset, "Clear Dynamic Voxel Data");
            dynamicObject.Release();
            dynamicObject.SetBakedVoxels(System.Array.Empty<VoxelCoordinate>());
            EditorUtility.SetDirty(dynamicObject.Asset);
            AssetDatabase.SaveAssets();
            SceneView.RepaintAll();
        }

        private static bool EnsureAsset(DynamicVoxelObject dynamicObject)
        {
            if (dynamicObject.Asset != null)
            {
                return true;
            }

            string path = EditorUtility.SaveFilePanelInProject(
                "Create Dynamic Voxel Asset",
                $"{dynamicObject.gameObject.name}DynamicVoxelAsset",
                "asset",
                "Choose a location for the dynamic voxel asset.");
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            DynamicVoxelAsset asset = ScriptableObject.CreateInstance<DynamicVoxelAsset>();
            try
            {
                AssetDatabase.CreateAsset(asset, path);
                AssetDatabase.SaveAssets();
                Undo.RecordObject(dynamicObject, "Assign Dynamic Voxel Asset");
                dynamicObject.SetAsset(asset);
                EditorUtility.SetDirty(dynamicObject);
                return true;
            }
            catch (System.Exception exception)
            {
                Log.Exception(new System.InvalidOperationException($"Failed to create DynamicVoxelAsset at '{path}'.", exception), dynamicObject);
                DestroyImmediate(asset);
                return false;
            }
        }
    }
}
