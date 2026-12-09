using UnityEngine;

namespace VoxelWorld.Runtime
{
    /// <summary>
    /// Runtime geometry contract used by VoxelWorld spatial queries.
    /// </summary>
    public interface IVoxelShape
    {
        Bounds WorldBounds { get; }

        Vector3 BottomCenter { get; }

        bool Intersects(Bounds voxelBounds, Vector3 offset);
    }
}
