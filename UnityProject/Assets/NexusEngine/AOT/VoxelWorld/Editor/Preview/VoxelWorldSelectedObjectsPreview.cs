using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VoxelWorld.Runtime;
using Log = NexusEngine.Log;
using RuntimeVoxelWorld = VoxelWorld.Runtime.VoxelWorld;

namespace VoxelWorld.Editor
{
    [InitializeOnLoad]
    internal static class VoxelWorldSelectedObjectsPreview
    {
        private static readonly List<VoxelWorldData> m_Maps = new List<VoxelWorldData>();
        private static readonly List<Bounds> m_SelectedBounds = new List<Bounds>();
        private static readonly HashSet<int> m_SelectedRendererIds = new HashSet<int>();
        private static readonly HashSet<VoxelCoordinate> m_VisibleVoxels = new HashSet<VoxelCoordinate>();
        private static readonly HashSet<VoxelChunkCoordinate> m_VisibleChunks = new HashSet<VoxelChunkCoordinate>();
        private static bool m_MapsDirty = true;

        static VoxelWorldSelectedObjectsPreview()
        {
            SceneView.duringSceneGui += OnSceneGUI;
            Selection.selectionChanged += OnSelectionChanged;
            EditorApplication.hierarchyChanged += OnHierarchyChanged;
            Undo.undoRedoPerformed += OnUndoRedoPerformed;
        }

        private static void OnSelectionChanged()
        {
            SceneView.RepaintAll();
        }

        private static void OnHierarchyChanged()
        {
            m_MapsDirty = true;
            SceneView.RepaintAll();
        }

        private static void OnUndoRedoPerformed()
        {
            RefreshMapsIfNeeded();
            for (int i = 0; i < m_Maps.Count; i++)
            {
                VoxelWorldData map = m_Maps[i];
                if (map != null)
                {
                    try
                    {
                    }
                    catch (System.Exception exception)
                    {
                        Log.Exception(exception, map);
                    }
                }
            }

            SceneView.RepaintAll();
        }

        private static void OnSceneGUI(SceneView sceneView)
        {
            Event current = Event.current;
            if (current == null || current.type != EventType.Repaint)
            {
                return;
            }

            RefreshMapsIfNeeded();
            if (!HasVisibleFilteredMap())
            {
                return;
            }

            if (!CollectSelectedRendererBounds())
            {
                return;
            }

            for (int i = 0; i < m_Maps.Count; i++)
            {
                VoxelWorldData map = m_Maps[i];
                if (map == null
                    || !map.isActiveAndEnabled
                    || map.StaticAsset == null
                    || !map.ShowInSceneView
                    || !map.ShowSelectedObjectsOnly)
                {
                    continue;
                }

                RuntimeVoxelWorld world;
                try
                {
                    world = new RuntimeVoxelWorld(map);
                }
                catch (System.InvalidOperationException)
                {
                    continue;
                }

                DrawSelectedVoxels(map, world);
            }
        }

        private static bool HasVisibleFilteredMap()
        {
            for (int i = 0; i < m_Maps.Count; i++)
            {
                VoxelWorldData map = m_Maps[i];
                if (map != null
                    && map.isActiveAndEnabled
                    && map.StaticAsset != null
                    && map.ShowInSceneView
                    && map.ShowSelectedObjectsOnly)
                {
                    return true;
                }
            }

            return false;
        }

        private static void RefreshMapsIfNeeded()
        {
            if (!m_MapsDirty)
            {
                return;
            }

            m_MapsDirty = false;
            m_Maps.Clear();
            VoxelWorldData[] maps = Object.FindObjectsOfType<VoxelWorldData>(true);
            for (int i = 0; i < maps.Length; i++)
            {
                VoxelWorldData map = maps[i];
                if (map != null && map.gameObject.scene.IsValid() && map.gameObject.scene.isLoaded)
                {
                    m_Maps.Add(map);
                }
            }
        }

        private static bool CollectSelectedRendererBounds()
        {
            m_SelectedBounds.Clear();
            m_SelectedRendererIds.Clear();

            GameObject[] selectedObjects = Selection.gameObjects;
            for (int i = 0; i < selectedObjects.Length; i++)
            {
                GameObject selectedObject = selectedObjects[i];
                if (selectedObject == null)
                {
                    continue;
                }

                Renderer[] renderers = selectedObject.GetComponentsInChildren<Renderer>(true);
                for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
                {
                    Renderer renderer = renderers[rendererIndex];
                    if (renderer == null
                        || !renderer.enabled
                        || !renderer.gameObject.activeInHierarchy
                        || !m_SelectedRendererIds.Add(renderer.GetInstanceID()))
                    {
                        continue;
                    }

                    m_SelectedBounds.Add(renderer.bounds);
                }
            }

            return m_SelectedBounds.Count > 0;
        }

        private static void DrawSelectedVoxels(VoxelWorldData map, RuntimeVoxelWorld world)
        {
            VoxelWorldSettings settings = world.StaticLayer.Settings;
            m_VisibleVoxels.Clear();
            m_VisibleChunks.Clear();

            Matrix4x4 previousMatrix = Handles.matrix;
            Color previousColor = Handles.color;
            Handles.matrix = map.transform.localToWorldMatrix;

            for (int boundsIndex = 0; boundsIndex < m_SelectedBounds.Count; boundsIndex++)
            {
                Bounds selectedBounds = m_SelectedBounds[boundsIndex];
                if (!VoxelWorldSceneGeometryUtility.TryGetVoxelBounds(
                    map.transform,
                        selectedBounds,
                        settings,
                        out VoxelWorldBounds voxelBounds))
                {
                    continue;
                }

                for (long z = voxelBounds.MinInclusive.Z; z < voxelBounds.MaxExclusive.Z; z++)
                {
                    for (long y = voxelBounds.MinInclusive.Y; y < voxelBounds.MaxExclusive.Y; y++)
                    {
                        for (long x = voxelBounds.MinInclusive.X; x < voxelBounds.MaxExclusive.X; x++)
                        {
                            VoxelCoordinate coordinate = new VoxelCoordinate((int)x, (int)y, (int)z);
                            if (!world.IsSolid(coordinate.ToWorldCenter(settings)) || !m_VisibleVoxels.Add(coordinate))
                            {
                                continue;
                            }

                            Vector3 localCenter = coordinate.ToWorldCenter(settings);
                            Vector3 worldCenter = map.transform.TransformPoint(localCenter);
                            if (!selectedBounds.Contains(worldCenter))
                            {
                                m_VisibleVoxels.Remove(coordinate);
                                continue;
                            }

                            Handles.color = new Color(1f, 0.65f, 0.15f, 0.35f);
                            Handles.color = new Color(1f, 0.8f, 0.25f, 0.8f);
                            Handles.DrawWireCube(localCenter, settings.VoxelSize);
                            m_VisibleChunks.Add(coordinate.ToChunkCoordinate(settings));
                        }
                    }
                }
            }

            Handles.color = new Color(0.25f, 0.75f, 1f, 0.6f);
            foreach (VoxelChunkCoordinate chunkCoordinate in m_VisibleChunks)
            {
                Bounds chunkBounds = chunkCoordinate.ToWorldBounds(settings);
                Handles.DrawWireCube(chunkBounds.center, chunkBounds.size);
            }

            Handles.color = previousColor;
            Handles.matrix = previousMatrix;
        }
    }

    internal static class VoxelWorldSceneGeometryUtility
    {
        public static bool TryGetVoxelBounds(
            Transform coordinateTransform,
            Bounds worldBounds,
            VoxelWorldSettings settings,
            out VoxelWorldBounds voxelBounds)
        {
            Vector3 min = worldBounds.min;
            Vector3 max = worldBounds.max;
            Vector3[] corners =
            {
                new Vector3(min.x, min.y, min.z),
                new Vector3(min.x, min.y, max.z),
                new Vector3(min.x, max.y, min.z),
                new Vector3(min.x, max.y, max.z),
                new Vector3(max.x, min.y, min.z),
                new Vector3(max.x, min.y, max.z),
                new Vector3(max.x, max.y, min.z),
                new Vector3(max.x, max.y, max.z)
            };

            Vector3 localMin = coordinateTransform.InverseTransformPoint(corners[0]);
            Vector3 localMax = localMin;
            for (int i = 1; i < corners.Length; i++)
            {
                Vector3 local = coordinateTransform.InverseTransformPoint(corners[i]);
                localMin = Vector3.Min(localMin, local);
                localMax = Vector3.Max(localMax, local);
            }

            Vector3 relativeMin = localMin - settings.WorldOrigin;
            Vector3 relativeMax = localMax - settings.WorldOrigin;
            VoxelCoordinate minCoordinate = new VoxelCoordinate(
                Mathf.FloorToInt(relativeMin.x / settings.VoxelSize.x),
                Mathf.FloorToInt(relativeMin.y / settings.VoxelSize.y),
                Mathf.FloorToInt(relativeMin.z / settings.VoxelSize.z));
            VoxelCoordinate maxCoordinate = new VoxelCoordinate(
                Mathf.CeilToInt(relativeMax.x / settings.VoxelSize.x),
                Mathf.CeilToInt(relativeMax.y / settings.VoxelSize.y),
                Mathf.CeilToInt(relativeMax.z / settings.VoxelSize.z));

            if (maxCoordinate.X <= minCoordinate.X
                || maxCoordinate.Y <= minCoordinate.Y
                || maxCoordinate.Z <= minCoordinate.Z)
            {
                voxelBounds = default(VoxelWorldBounds);
                return false;
            }

            voxelBounds = new VoxelWorldBounds(minCoordinate, maxCoordinate);
            return true;
        }
    }
}
