using UnityEditor;
using UnityEngine;
using VoxelWorld.Runtime;

namespace VoxelWorld.Editor
{
    [InitializeOnLoad]
    [CustomEditor(typeof(VoxelShape))]
    public sealed class VoxelShapeEditor : UnityEditor.Editor
    {
        static VoxelShapeEditor()
        {
            SceneView.duringSceneGui += OnSceneGUI;
        }

        private void OnDisable()
        {
            SceneView.RepaintAll();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUI.BeginChangeCheck();

            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("m_ShapeType"),
                new GUIContent("Shape Type"));
            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("m_LocalCenter"),
                new GUIContent("Local Center"));

            VoxelShapeType shapeType = (VoxelShapeType)serializedObject.FindProperty("m_ShapeType").enumValueIndex;
            switch (shapeType)
            {
                case VoxelShapeType.Box:
                    EditorGUILayout.PropertyField(
                        serializedObject.FindProperty("m_Size"),
                        new GUIContent("Size"));
                    break;
                case VoxelShapeType.Sphere:
                    EditorGUILayout.PropertyField(
                        serializedObject.FindProperty("m_Radius"),
                        new GUIContent("Radius"));
                    break;
                default:
                    EditorGUILayout.PropertyField(
                        serializedObject.FindProperty("m_Radius"),
                        new GUIContent("Radius"));
                    EditorGUILayout.PropertyField(
                        serializedObject.FindProperty("m_Height"),
                        new GUIContent("Height"));
                    break;
            }

            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("m_ShowInSceneView"),
                new GUIContent("Show In SceneView"));
            bool changed = EditorGUI.EndChangeCheck();
            changed |= serializedObject.ApplyModifiedProperties();

            DrawValidation((VoxelShape)target, shapeType);
            if (changed)
            {
                SceneView.RepaintAll();
            }
        }

        private static void OnSceneGUI(SceneView sceneView)
        {
            Event currentEvent = Event.current;
            if (currentEvent == null)
            {
                return;
            }

            VoxelShape[] shapes = Object.FindObjectsOfType<VoxelShape>(true);
            for (int i = 0; i < shapes.Length; i++)
            {
                VoxelShape shape = shapes[i];
                if (shape == null || !shape.isActiveAndEnabled || !shape.ShowInSceneView)
                {
                    continue;
                }

                if (!TryGetShape(shape, out IVoxelShape runtimeShape))
                {
                    continue;
                }

                if (currentEvent.type == EventType.Repaint)
                {
                    DrawShape(runtimeShape, shape == Selection.activeGameObject?.GetComponent<VoxelShape>());
                }

                if (shape.gameObject == Selection.activeGameObject)
                {
                    DrawEditHandles(shape, runtimeShape);
                }
            }
        }

        private static void DrawShape(IVoxelShape shape, bool selected)
        {
            Color previousColor = Handles.color;
            Handles.color = selected
                ? new Color(1f, 0.8f, 0.2f, 0.95f)
                : new Color(0.2f, 1f, 0.35f, 0.8f);

            if (shape is VoxelCapsule capsule)
            {
                DrawCapsule(capsule);
            }
            else if (shape is VoxelBox box)
            {
                Handles.DrawWireCube(box.WorldBounds.center, box.WorldBounds.size);
            }
            else if (shape is VoxelSphere sphere)
            {
                Handles.DrawWireDisc(sphere.Center, Vector3.up, sphere.Radius);
                Handles.DrawWireDisc(sphere.Center, Vector3.right, sphere.Radius);
                Handles.DrawWireDisc(sphere.Center, Vector3.forward, sphere.Radius);
            }

            Handles.color = previousColor;
        }

        private static void DrawCapsule(VoxelCapsule capsule)
        {
            Vector3 bottomCenter = capsule.BottomCenter;
            Vector3 topCenter = capsule.TopCenter;
            float radius = capsule.Radius;

            // The two circles are the seams between the cylindrical section and
            // the hemispherical ends.
            Handles.DrawWireDisc(bottomCenter, Vector3.up, radius);
            Handles.DrawWireDisc(topCenter, Vector3.up, radius);

            // Draw four meridians around the capsule. Each meridian consists of
            // one 90-degree arc on each hemisphere and one straight cylinder edge.
            DrawCapsuleMeridian(bottomCenter, topCenter, radius, Vector3.right);
            DrawCapsuleMeridian(bottomCenter, topCenter, radius, Vector3.left);
            DrawCapsuleMeridian(bottomCenter, topCenter, radius, Vector3.forward);
            DrawCapsuleMeridian(bottomCenter, topCenter, radius, Vector3.back);
        }

        private static void DrawCapsuleMeridian(
            Vector3 bottomCenter,
            Vector3 topCenter,
            float radius,
            Vector3 radial)
        {
            Vector3 topArcNormal = Vector3.Cross(radial, Vector3.up);
            Handles.DrawWireArc(topCenter, topArcNormal, radial, 90f, radius);

            Vector3 bottomArcNormal = Vector3.Cross(Vector3.down, radial);
            Handles.DrawWireArc(bottomCenter, bottomArcNormal, Vector3.down, 90f, radius);

            Vector3 offset = radial * radius;
            Handles.DrawLine(bottomCenter + offset, topCenter + offset);
        }

        private static void DrawEditHandles(VoxelShape component, IVoxelShape shape)
        {
            Vector3 center = shape.WorldBounds.center;
            float handleSize = HandleUtility.GetHandleSize(center);

            EditorGUI.BeginChangeCheck();
            Vector3 newCenter = Handles.PositionHandle(center, Quaternion.identity);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(component, "Move Voxel Shape Center");
                SerializedObject serializedComponent = new SerializedObject(component);
                serializedComponent.FindProperty("m_LocalCenter").vector3Value =
                    component.transform.InverseTransformPoint(newCenter);
                serializedComponent.ApplyModifiedProperties();
            }

            if (shape is VoxelCapsule capsule)
            {
                EditorGUI.BeginChangeCheck();
                float height = Handles.ScaleValueHandle(
                    capsule.Height,
                    center + Vector3.up * (capsule.Height * 0.5f),
                    Quaternion.identity,
                    handleSize,
                    Handles.CubeHandleCap,
                    0.05f);
                if (EditorGUI.EndChangeCheck())
                {
                    SetHeight(component, height);
                }
            }
            else if (shape is VoxelSphere sphere)
            {
                EditorGUI.BeginChangeCheck();
                float radius = Handles.RadiusHandle(Quaternion.identity, center, sphere.Radius);
                if (EditorGUI.EndChangeCheck())
                {
                    SetRadius(component, radius);
                }
            }
            else if (shape is VoxelBox box)
            {
                EditorGUI.BeginChangeCheck();
                Vector3 size = Handles.ScaleHandle(
                    box.Size,
                    center,
                    Quaternion.identity,
                    handleSize);
                if (EditorGUI.EndChangeCheck())
                {
                    SetSize(component, size);
                }
            }
        }

        private static bool TryGetShape(VoxelShape component, out IVoxelShape shape)
        {
            shape = null;
            bool valid;
            switch (component.ShapeType)
            {
                case VoxelShapeType.Box:
                    valid = IsPositive(component.Size);
                    break;
                case VoxelShapeType.Sphere:
                    valid = component.Radius > 0f && !float.IsNaN(component.Radius) && !float.IsInfinity(component.Radius);
                    break;
                default:
                    valid = component.Radius > 0f
                        && component.Height >= component.Radius * 2f
                        && !float.IsNaN(component.Radius)
                        && !float.IsNaN(component.Height)
                        && !float.IsInfinity(component.Radius)
                        && !float.IsInfinity(component.Height);
                    break;
            }

            if (valid)
            {
                shape = component.GetShape();
            }

            return valid;
        }

        private static void DrawValidation(VoxelShape component, VoxelShapeType shapeType)
        {
            switch (shapeType)
            {
                case VoxelShapeType.Box:
                    if (!IsPositive(component.Size))
                    {
                        EditorGUILayout.HelpBox("Box size must be finite and greater than zero on every axis.", MessageType.Error);
                    }
                    break;
                case VoxelShapeType.Sphere:
                    if (component.Radius <= 0f || float.IsNaN(component.Radius) || float.IsInfinity(component.Radius))
                    {
                        EditorGUILayout.HelpBox("Sphere radius must be finite and greater than zero.", MessageType.Error);
                    }
                    break;
                default:
                    if (component.Radius <= 0f || component.Height < component.Radius * 2f
                        || float.IsNaN(component.Radius) || float.IsNaN(component.Height)
                        || float.IsInfinity(component.Radius) || float.IsInfinity(component.Height))
                    {
                        EditorGUILayout.HelpBox("Capsule requires finite Radius > 0 and Height >= 2 * Radius.", MessageType.Error);
                    }
                    break;
            }
        }

        private static bool IsPositive(Vector3 value)
        {
            return value.x > 0f && value.y > 0f && value.z > 0f
                && !float.IsNaN(value.x) && !float.IsNaN(value.y) && !float.IsNaN(value.z)
                && !float.IsInfinity(value.x) && !float.IsInfinity(value.y) && !float.IsInfinity(value.z);
        }

        private static void SetRadius(VoxelShape component, float radius)
        {
            if (radius <= 0f || float.IsNaN(radius) || float.IsInfinity(radius))
            {
                return;
            }

            Undo.RecordObject(component, "Edit Voxel Shape Radius");
            SerializedObject serializedComponent = new SerializedObject(component);
            Vector3 lossyScale = component.transform.lossyScale;
            float scale = Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.z));
            serializedComponent.FindProperty("m_Radius").floatValue = radius / Mathf.Max(scale, 0.0001f);
            serializedComponent.ApplyModifiedProperties();
        }

        private static void SetHeight(VoxelShape component, float height)
        {
            if (height <= 0f || float.IsNaN(height) || float.IsInfinity(height))
            {
                return;
            }

            Undo.RecordObject(component, "Edit Voxel Shape Height");
            SerializedObject serializedComponent = new SerializedObject(component);
            serializedComponent.FindProperty("m_Height").floatValue = height / Mathf.Max(Mathf.Abs(component.transform.lossyScale.y), 0.0001f);
            serializedComponent.ApplyModifiedProperties();
        }

        private static void SetSize(VoxelShape component, Vector3 size)
        {
            if (!IsPositive(size))
            {
                return;
            }

            Undo.RecordObject(component, "Edit Voxel Shape Size");
            SerializedObject serializedComponent = new SerializedObject(component);
            Vector3 scale = component.transform.lossyScale;
            serializedComponent.FindProperty("m_Size").vector3Value = new Vector3(
                size.x / Mathf.Max(Mathf.Abs(scale.x), 0.0001f),
                size.y / Mathf.Max(Mathf.Abs(scale.y), 0.0001f),
                size.z / Mathf.Max(Mathf.Abs(scale.z), 0.0001f));
            serializedComponent.ApplyModifiedProperties();
        }
    }
}
