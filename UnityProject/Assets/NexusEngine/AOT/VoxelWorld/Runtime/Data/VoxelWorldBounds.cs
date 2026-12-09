using System;
using UnityEngine;

namespace VoxelWorld.Runtime
{
    /// <summary>
    /// Inclusive/exclusive bounds in voxel coordinates.
    /// </summary>
    public readonly struct VoxelWorldBounds : IEquatable<VoxelWorldBounds>
    {
        public VoxelCoordinate MinInclusive { get; }

        public VoxelCoordinate MaxExclusive { get; }

        public VoxelCoordinate Size => new VoxelCoordinate(
            MaxExclusive.X - MinInclusive.X,
            MaxExclusive.Y - MinInclusive.Y,
            MaxExclusive.Z - MinInclusive.Z);

        public VoxelWorldBounds(VoxelCoordinate minInclusive, VoxelCoordinate maxExclusive)
        {
            if (maxExclusive.X <= minInclusive.X
                || maxExclusive.Y <= minInclusive.Y
                || maxExclusive.Z <= minInclusive.Z)
            {
                throw new ArgumentException("Maximum bounds must be greater than minimum bounds on every axis.", nameof(maxExclusive));
            }

            MinInclusive = minInclusive;
            MaxExclusive = maxExclusive;
        }

        public bool Contains(VoxelCoordinate coordinate)
        {
            return coordinate.X >= MinInclusive.X && coordinate.X < MaxExclusive.X
                && coordinate.Y >= MinInclusive.Y && coordinate.Y < MaxExclusive.Y
                && coordinate.Z >= MinInclusive.Z && coordinate.Z < MaxExclusive.Z;
        }

        public Bounds ToWorldBounds(VoxelWorldSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            Vector3 min = MinInclusive.ToWorldMin(settings);
            Vector3 max = MaxExclusive.ToWorldMin(settings);
            return new Bounds((min + max) * 0.5f, max - min);
        }

        public bool Equals(VoxelWorldBounds other)
        {
            return MinInclusive == other.MinInclusive && MaxExclusive == other.MaxExclusive;
        }

        public override bool Equals(object obj)
        {
            return obj is VoxelWorldBounds other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (MinInclusive.GetHashCode() * 397) ^ MaxExclusive.GetHashCode();
            }
        }

        public override string ToString()
        {
            return $"[{MinInclusive}, {MaxExclusive})";
        }

        public static bool operator ==(VoxelWorldBounds left, VoxelWorldBounds right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(VoxelWorldBounds left, VoxelWorldBounds right)
        {
            return !left.Equals(right);
        }
    }
}
