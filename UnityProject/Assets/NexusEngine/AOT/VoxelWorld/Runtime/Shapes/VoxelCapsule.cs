using UnityEngine;

namespace VoxelWorld.Runtime
{
    /// <summary>
    /// A vertical capsule whose axis is the world-space Y axis.
    /// </summary>
    public readonly struct VoxelCapsule : IVoxelShape
    {
        public Vector3 Center { get; }
        public float Radius { get; }
        public float Height { get; }

        public Vector3 BottomCenter => Center + Vector3.down * (Height * 0.5f - Radius);
        public Vector3 TopCenter => Center + Vector3.up * (Height * 0.5f - Radius);
        public Bounds WorldBounds => new Bounds(
            Center,
            new Vector3(Radius * 2f, Height, Radius * 2f));

        public VoxelCapsule(Vector3 center, float radius, float height)
        {
            Center = center;
            Radius = radius;
            Height = height;
        }

        public bool Intersects(Bounds voxelBounds, Vector3 offset)
        {
            return VoxelGeometryUtility.CapsuleIntersectsBounds(this, voxelBounds, offset);
        }
    }
}
