using System;
using UnityEngine;

namespace VoxelWorld.Runtime
{
    /// <summary>
    /// Integer coordinate of a Chunk in world space.
    /// </summary>
    public readonly struct VoxelChunkCoordinate : IEquatable<VoxelChunkCoordinate>
    {
        public int X { get; }

        public int Y { get; }

        public int Z { get; }

        public VoxelChunkCoordinate(int x, int y, int z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public Vector3 ToWorldMin(VoxelWorldSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.ChunkToWorldMin(this);
        }

        public Bounds ToWorldBounds(VoxelWorldSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.ChunkToWorldBounds(this);
        }

        public bool Equals(VoxelChunkCoordinate other)
        {
            return X == other.X && Y == other.Y && Z == other.Z;
        }

        public override bool Equals(object obj)
        {
            return obj is VoxelChunkCoordinate other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + X;
                hash = hash * 31 + Y;
                hash = hash * 31 + Z;
                return hash;
            }
        }

        public override string ToString()
        {
            return $"({X}, {Y}, {Z})";
        }

        public static bool operator ==(VoxelChunkCoordinate left, VoxelChunkCoordinate right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(VoxelChunkCoordinate left, VoxelChunkCoordinate right)
        {
            return !left.Equals(right);
        }
    }
}
