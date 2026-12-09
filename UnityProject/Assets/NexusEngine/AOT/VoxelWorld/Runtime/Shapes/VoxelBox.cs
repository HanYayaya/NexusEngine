using UnityEngine;

namespace VoxelWorld.Runtime
{
    /// <summary>
    /// A world-axis-aligned rectangular box.
    /// </summary>
    public readonly struct VoxelBox : IVoxelShape
    {
        public Vector3 Center { get; }
        public Vector3 Size { get; }

        public Bounds WorldBounds => new Bounds(Center, Size);
        public Vector3 BottomCenter => Center + Vector3.down * (Size.y * 0.5f);

        public VoxelBox(Vector3 center, Vector3 size)
        {
            Center = center;
            Size = size;
        }

        public bool Intersects(Bounds voxelBounds, Vector3 offset)
        {
            Bounds bounds = WorldBounds;
            bounds.center += offset;
            return bounds.Intersects(voxelBounds);
        }
    }
}
