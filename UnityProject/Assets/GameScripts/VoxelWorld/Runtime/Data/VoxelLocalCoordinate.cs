using System;
using UnityEngine;

namespace VoxelWorld.Runtime
{
    /// <summary>
    /// Integer coordinate inside a Chunk.
    /// </summary>
    public readonly struct VoxelLocalCoordinate : IEquatable<VoxelLocalCoordinate>
    {
        public int X { get; }

        public int Y { get; }

        public int Z { get; }

        public VoxelLocalCoordinate(int x, int y, int z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public bool IsValid(Vector3Int chunkSize)
        {
            return chunkSize.x > 0 && chunkSize.y > 0 && chunkSize.z > 0
                && X >= 0 && X < chunkSize.x
                && Y >= 0 && Y < chunkSize.y
                && Z >= 0 && Z < chunkSize.z;
        }

        public bool Equals(VoxelLocalCoordinate other)
        {
            return X == other.X && Y == other.Y && Z == other.Z;
        }

        public override bool Equals(object obj)
        {
            return obj is VoxelLocalCoordinate other && Equals(other);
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

        public static bool operator ==(VoxelLocalCoordinate left, VoxelLocalCoordinate right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(VoxelLocalCoordinate left, VoxelLocalCoordinate right)
        {
            return !left.Equals(right);
        }
    }
}
