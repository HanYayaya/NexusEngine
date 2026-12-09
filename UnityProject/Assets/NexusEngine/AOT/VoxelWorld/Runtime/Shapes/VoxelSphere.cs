using UnityEngine;

namespace VoxelWorld.Runtime
{
    public readonly struct VoxelSphere : IVoxelShape
    {
        public Vector3 Center { get; }
        public float Radius { get; }

        public Bounds WorldBounds => new Bounds(Center, Vector3.one * (Radius * 2f));
        public Vector3 BottomCenter => Center + Vector3.down * Radius;

        public VoxelSphere(Vector3 center, float radius)
        {
            Center = center;
            Radius = radius;
        }

        public bool Intersects(Bounds voxelBounds, Vector3 offset)
        {
            Vector3 center = Center + offset;
            Vector3 closest = voxelBounds.ClosestPoint(center);
            return (center - closest).sqrMagnitude <= Radius * Radius;
        }
    }
}
