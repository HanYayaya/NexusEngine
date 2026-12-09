using UnityEngine;

namespace VoxelWorld.Runtime
{
    public enum VoxelShapeType : byte
    {
        Capsule = 0,
        Box = 1,
        Sphere = 2
    }

    /// <summary>
    /// Scene component used to edit and expose a runtime voxel query shape.
    /// The serialized values are local to this GameObject; GetShape creates a
    /// world-space shape from the current Transform and parameters on demand.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("Voxel World/Voxel Shape")]
    public sealed class VoxelShape : MonoBehaviour
    {
        [SerializeField]
        private VoxelShapeType m_ShapeType = VoxelShapeType.Capsule;

        [SerializeField]
        private Vector3 m_LocalCenter;

        [SerializeField]
        private float m_Radius = 0.5f;

        [SerializeField]
        private float m_Height = 2f;

        [SerializeField]
        private Vector3 m_Size = Vector3.one;

        [SerializeField]
        private bool m_ShowInSceneView = true;

        public VoxelShapeType ShapeType => m_ShapeType;
        public Vector3 LocalCenter => m_LocalCenter;
        public float Radius => m_Radius;
        public float Height => m_Height;
        public Vector3 Size => m_Size;
        public bool ShowInSceneView => m_ShowInSceneView;

        public IVoxelShape GetShape()
        {
            Vector3 worldCenter = transform.TransformPoint(m_LocalCenter);
            Vector3 scale = Abs(transform.lossyScale);
            switch (m_ShapeType)
            {
                case VoxelShapeType.Box:
                    return new VoxelBox(worldCenter, Vector3.Scale(m_Size, scale));
                case VoxelShapeType.Sphere:
                    return new VoxelSphere(worldCenter, m_Radius * MaxComponent(scale));
                default:
                    float radius = m_Radius * Mathf.Max(scale.x, scale.z);
                    float height = Mathf.Max(m_Height * scale.y, radius * 2f);
                    return new VoxelCapsule(worldCenter, radius, height);
            }
        }

        private static Vector3 Abs(Vector3 value)
        {
            return new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
        }

        private static float MaxComponent(Vector3 value)
        {
            return Mathf.Max(value.x, Mathf.Max(value.y, value.z));
        }
    }
}
