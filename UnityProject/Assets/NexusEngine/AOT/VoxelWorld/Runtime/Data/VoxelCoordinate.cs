using System;
using UnityEngine;

namespace VoxelWorld.Runtime
{
    /// <summary>
    /// Integer coordinate of a voxel in world space.
    /// </summary>
    public readonly struct VoxelCoordinate : IEquatable<VoxelCoordinate>
    {
        public int X { get; }

        public int Y { get; }

        public int Z { get; }

        public VoxelCoordinate(int x, int y, int z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static VoxelCoordinate FromWorld(VoxelWorldSettings settings, Vector3 worldPosition)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.WorldToVoxel(worldPosition);
        }

        public Vector3 ToWorldMin(VoxelWorldSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.VoxelToWorldMin(this);
        }

        public Vector3 ToWorldCenter(VoxelWorldSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return settings.VoxelToWorldCenter(this);
        }

        public VoxelChunkCoordinate ToChunkCoordinate(VoxelWorldSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return new VoxelChunkCoordinate(
                FloorDivide(X, settings.ChunkSize.x),
                FloorDivide(Y, settings.ChunkSize.y),
                FloorDivide(Z, settings.ChunkSize.z));
        }

        public VoxelLocalCoordinate ToLocalCoordinate(VoxelWorldSettings settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return new VoxelLocalCoordinate(
                PositiveModulo(X, settings.ChunkSize.x),
                PositiveModulo(Y, settings.ChunkSize.y),
                PositiveModulo(Z, settings.ChunkSize.z));
        }

        public bool Equals(VoxelCoordinate other)
        {
            return X == other.X && Y == other.Y && Z == other.Z;
        }

        public override bool Equals(object obj)
        {
            return obj is VoxelCoordinate other && Equals(other);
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

        public static bool operator ==(VoxelCoordinate left, VoxelCoordinate right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(VoxelCoordinate left, VoxelCoordinate right)
        {
            return !left.Equals(right);
        }

        private static int FloorDivide(int value, int divisor)
        {
            int quotient = value / divisor;
            if (value % divisor < 0)
            {
                quotient--;
            }

            return quotient;
        }

        private static int PositiveModulo(int value, int divisor)
        {
            int remainder = value % divisor;
            return remainder < 0 ? remainder + divisor : remainder;
        }
    }
}
