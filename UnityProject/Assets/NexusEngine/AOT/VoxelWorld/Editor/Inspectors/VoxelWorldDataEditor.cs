using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VoxelWorld.Runtime;
using Log = NexusEngine.Log;
using RuntimeVoxelWorld = VoxelWorld.Runtime.VoxelWorld;

namespace VoxelWorld.Editor
{
    [CustomEditor(typeof(VoxelWorldData))]
    public sealed class VoxelWorldDataEditor : UnityEditor.Editor
    {
        private VoxelWorldData m_Data;

        private void OnEnable()
        {
            m_Data = (VoxelWorldData)target;
            VoxelWorldEditorSession.ActiveData = m_Data;
            VoxelWorldEditorSession.SelectedCoordinate = null;
            SceneView.duringSceneGui += OnSceneGUI;
            Undo.undoRedoPerformed += OnUndoRedoPerformed;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            Undo.undoRedoPerformed -= OnUndoRedoPerformed;
            if (VoxelWorldEditorSession.ActiveData == m_Data)
            {
                VoxelWorldEditorSession.ActiveData = null;
                VoxelWorldEditorSession.SelectedCoordinate = null;
            }
        }

        private void OnUndoRedoPerformed()
        {
            VoxelWorldEditorSession.SelectedCoordinate = null;
            SceneView.RepaintAll();
            Repaint();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_StaticAsset"), new GUIContent("Static Voxel Asset"));
            bool staticAssetChanged = EditorGUI.EndChangeCheck();
            bool dataChanged = serializedObject.ApplyModifiedProperties();

            if (m_Data.StaticAsset == null)
            {
                EditorGUILayout.HelpBox("Assign a StaticVoxelAsset before editing the data.", MessageType.Info);
            }
            else
            {
                DrawAssetSettings(m_Data.StaticAsset);
            }

            serializedObject.Update();
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_DynamicObjects"), new GUIContent("Dynamic Voxel Objects"), true);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_ShowInSceneView"), new GUIContent("Show In SceneView"));
            using (new EditorGUI.DisabledScope(!serializedObject.FindProperty("m_ShowInSceneView").boolValue))
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("m_ShowSelectedObjectsOnly"), new GUIContent("Show Selected Objects Only"));
            }
            dataChanged |= EditorGUI.EndChangeCheck();
            dataChanged |= serializedObject.ApplyModifiedProperties();

            if (staticAssetChanged || dataChanged)
            {
                SceneView.RepaintAll();
            }

            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            bool bakeStaticRequested = GUILayout.Button("Bake Static Voxel");
            bool bakeDynamicRequested = GUILayout.Button("Bake Dynamic Voxel");
            bool clearRequested = GUILayout.Button("Clear");
            EditorGUILayout.EndHorizontal();

            if (bakeStaticRequested)
            {
                BakeStaticVoxel();
            }

            if (bakeDynamicRequested)
            {
                BakeDynamicVoxel();
            }

            if (clearRequested)
            {
                ClearBakedVoxelData();
            }
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            if (m_Data == null || m_Data.StaticAsset == null || !m_Data.ShowInSceneView || m_Data.ShowSelectedObjectsOnly)
            {
                return;
            }

            if (Event.current == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            RuntimeVoxelWorld world;
            if (!VoxelWorldSettingsValidation.TryValidate(m_Data.StaticAsset.Settings, out _))
            {
                return;
            }

            try
            {
                world = new RuntimeVoxelWorld(m_Data);
            }
            catch (System.Exception)
            {
                return;
            }

            DrawWorld(world);
        }

        private void DrawWorld(RuntimeVoxelWorld world)
        {
            VoxelWorldSettings settings = world.StaticLayer.Settings;
            Matrix4x4 previousMatrix = Handles.matrix;
            Color previousColor = Handles.color;
            Handles.matrix = m_Data.transform.localToWorldMatrix;

            HashSet<VoxelChunkCoordinate> visibleChunks = new HashSet<VoxelChunkCoordinate>();
            foreach (VoxelCoordinate coordinate in world.GetBuildSolidVoxels())
            {
                visibleChunks.Add(coordinate.ToChunkCoordinate(settings));
                Handles.color = new Color(1f, 0.8f, 0.25f, 0.8f);
                Handles.DrawWireCube(coordinate.ToWorldCenter(settings), settings.VoxelSize);
            }

            foreach (VoxelChunkCoordinate chunkCoordinate in visibleChunks)
            {
                Handles.color = new Color(0.25f, 0.75f, 1f, 0.6f);
                Bounds chunkBounds = chunkCoordinate.ToWorldBounds(settings);
                Handles.DrawWireCube(chunkBounds.center, chunkBounds.size);
            }

            Handles.color = previousColor;
            Handles.matrix = previousMatrix;
        }

        private void DrawAssetSettings(StaticVoxelAsset asset)
        {
            SerializedObject assetSerializedObject = new SerializedObject(asset);
            assetSerializedObject.Update();
            EditorGUILayout.PropertyField(
                assetSerializedObject.FindProperty("m_Settings"),
                new GUIContent("Static Asset Settings"),
                true);
            EditorGUILayout.PropertyField(
                assetSerializedObject.FindProperty("m_StaticRegions"),
                new GUIContent("Static Regions"),
                true);
            if (assetSerializedObject.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssets();
                SceneView.RepaintAll();
            }

            if (!VoxelWorldSettingsValidation.TryValidate(asset.Settings, out string settingsError))
            {
                EditorGUILayout.HelpBox(settingsError, MessageType.Error);
            }
        }

        private void BakeStaticVoxel()
        {
            if (m_Data.StaticAsset == null)
            {
                CreateAsset();
                if (m_Data.StaticAsset == null)
                {
                    return;
                }
            }

            RuntimeVoxelWorld world;
            if (!VoxelWorldSettingsValidation.TryValidate(
                    m_Data.StaticAsset.Settings,
                    out string settingsError))
            {
                Log.Error(m_Data, "Voxel world initialization failed: {0}", settingsError);
                return;
            }

            try
            {
                world = new RuntimeVoxelWorld(m_Data);
            }
            catch (System.Exception exception)
            {
                Log.Exception(new InvalidOperationException("Voxel world initialization failed.", exception), m_Data);
                return;
            }

            Undo.RecordObject(m_Data.StaticAsset, "Bake Static Voxel Data");
            Undo.RecordObject(m_Data, "Cache Dynamic Voxel Objects From Scene");
            ReleaseDynamicObjectBindings();
            world.Clear();
            VoxelWorldBakeContext context = new VoxelWorldBakeContext(m_Data, null, false);
            VoxelWorldBoxColliderVoxelizer.Voxelize(m_Data.transform, context);
            VoxelWorldMeshColliderVoxelizer.Voxelize(m_Data.transform, context);
            context.Apply(world);
            m_Data.StaticAsset.CaptureFromWorld(world);
            m_Data.SetDynamicObjects(FindDynamicObjectsInScene(false));
            EditorUtility.SetDirty(m_Data.StaticAsset);
            EditorUtility.SetDirty(m_Data);
            AssetDatabase.SaveAssets();
            SceneView.RepaintAll();
        }

        private void ReleaseDynamicObjectBindings()
        {
            IReadOnlyList<DynamicVoxelObject> dynamicObjects = m_Data.DynamicObjects;
            for (int i = 0; i < dynamicObjects.Count; i++)
            {
                if (dynamicObjects[i] != null)
                {
                    dynamicObjects[i].Unbind();
                }
            }
        }

        private void BakeDynamicVoxel()
        {
            DynamicVoxelObject[] objects = FindDynamicObjectsInScene(true);
            for (int i = 0; i < objects.Length; i++)
            {
                DynamicVoxelObjectEditor.BakeObject(objects[i]);
            }

            SceneView.RepaintAll();
        }

        private void ClearBakedVoxelData()
        {
            DynamicVoxelObject[] objects = FindDynamicObjectsInScene(false);
            Undo.RecordObject(m_Data, "Clear Voxel World Data");
            m_Data.SetDynamicObjects(Array.Empty<DynamicVoxelObject>());

            if (m_Data.StaticAsset != null)
            {
                Undo.RecordObject(m_Data.StaticAsset, "Clear Static Voxel Data");
                m_Data.StaticAsset.Clear();
                EditorUtility.SetDirty(m_Data.StaticAsset);
            }

            for (int i = 0; i < objects.Length; i++)
            {
                DynamicVoxelObject dynamicObject = objects[i];
                if (dynamicObject.Asset == null)
                {
                    continue;
                }

                Undo.RecordObject(dynamicObject.Asset, "Clear Dynamic Voxel Data");
                dynamicObject.Release();
                dynamicObject.SetBakedVoxels(Array.Empty<VoxelCoordinate>());
                EditorUtility.SetDirty(dynamicObject.Asset);
            }

            EditorUtility.SetDirty(m_Data);
            AssetDatabase.SaveAssets();
            SceneView.RepaintAll();
        }

        private DynamicVoxelObject[] FindDynamicObjectsInScene(bool enabledOnly)
        {
            DynamicVoxelObject[] objects = UnityEngine.Object.FindObjectsOfType<DynamicVoxelObject>(true);
            List<DynamicVoxelObject> sceneObjects = new List<DynamicVoxelObject>();
            for (int i = 0; i < objects.Length; i++)
            {
                DynamicVoxelObject dynamicObject = objects[i];
                if (dynamicObject != null
                    && (!enabledOnly || dynamicObject.isActiveAndEnabled)
                    && dynamicObject.gameObject.scene == m_Data.gameObject.scene)
                {
                    sceneObjects.Add(dynamicObject);
                }
            }

            return sceneObjects.ToArray();
        }

        private void CreateAsset()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Static Voxel Asset",
                "StaticVoxelAsset",
                "asset",
                "Choose a location for the static voxel asset.");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            StaticVoxelAsset asset = ScriptableObject.CreateInstance<StaticVoxelAsset>();
            try
            {
                AssetDatabase.CreateAsset(asset, path);
                AssetDatabase.SaveAssets();
                SerializedObject dataSerializedObject = new SerializedObject(m_Data);
                dataSerializedObject.FindProperty("m_StaticAsset").objectReferenceValue = asset;
                dataSerializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(m_Data);
            }
            catch (System.Exception exception)
            {
                Log.Exception(new InvalidOperationException($"Failed to create StaticVoxelAsset at '{path}'.", exception));
                DestroyImmediate(asset);
            }
        }
    }

    internal static class VoxelWorldEditorSession
    {
        public static VoxelWorldData ActiveData;
        public static VoxelCoordinate? SelectedCoordinate;
        public static int EditPlaneY;
        public static int BrushSize = 1;
    }

    internal static class VoxelWorldSettingsValidation
    {
        public static bool TryValidate(VoxelWorldSettings settings, out string error)
        {
            if (settings == null)
            {
                error = "Voxel settings are missing.";
                return false;
            }

            try
            {
                settings.Validate();
                error = null;
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }
    }
}
