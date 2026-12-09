using System;

namespace VoxelWorld.Runtime
{
    /// <summary>
    /// Minimal data stored for one voxel.
    /// </summary>
    public readonly struct VoxelData : IEquatable<VoxelData>
    {
        public VoxelState State { get; }

        public bool IsSolid => State == VoxelState.Solid;

        public static VoxelData Empty => new VoxelData(VoxelState.Empty);

        public static VoxelData Solid => new VoxelData(VoxelState.Solid);

        public VoxelData(VoxelState state)
        {
            if (state != VoxelState.Empty && state != VoxelState.Solid)
            {
                throw new ArgumentOutOfRangeException(nameof(state), state, "Unsupported voxel state.");
            }

            State = state;
        }

        public bool Equals(VoxelData other)
        {
            return State == other.State;
        }

        public override bool Equals(object obj)
        {
            return obj is VoxelData other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (int)State;
        }

        public override string ToString()
        {
            return State.ToString();
        }

        public static bool operator ==(VoxelData left, VoxelData right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(VoxelData left, VoxelData right)
        {
            return !left.Equals(right);
        }
    }
}
