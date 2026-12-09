using System;
using System.Collections.Generic;
using UnityEngine;

namespace VoxelWorld.Runtime
{
    internal sealed class DynamicVoxelObjectEntry
    {
        private readonly VoxelWorldSettings m_Settings;
        private readonly Transform m_Transform;
        private readonly HashSet<VoxelCoordinate> m_Voxels;
        private readonly Bounds m_LocalBounds;

        internal DynamicVoxelObjectEntry(
            VoxelWorldSettings settings,
            IEnumerable<VoxelCoordinate> coordinates,
            Transform transform)
        {
            m_Settings = settings ?? throw new ArgumentNullException(nameof(settings));
            m_Transform = transform ?? throw new ArgumentNullException(nameof(transform));
            if (coordinates == null)
            {
                throw new ArgumentNullException(nameof(coordinates));
            }

            m_Voxels = new HashSet<VoxelCoordinate>(coordinates);
            m_LocalBounds = CalculateLocalBounds(m_Settings, m_Voxels);
            IsActive = true;
        }

        internal bool IsActive { get; set; }

        internal bool IsSolid(Vector3 worldPosition)
        {
            if (!IsActive || m_Voxels.Count == 0 || m_Transform == null)
            {
                return false;
            }

            Bounds worldBounds = CalculateWorldBounds();
            if (!worldBounds.Contains(worldPosition))
            {
                return false;
            }

            Vector3 localPosition = m_Transform.InverseTransformPoint(worldPosition);
            return m_Voxels.Contains(m_Settings.WorldToVoxel(localPosition));
        }

        internal bool IsBlocked(IVoxelShape shape, Vector3 offset)
        {
            Bounds queryBounds = VoxelGeometryUtility.GetOffsetBounds(shape, offset);
            if (!IsActive || m_Voxels.Count == 0 || m_Transform == null
                || !queryBounds.Intersects(CalculateWorldBounds()))
            {
                return false;
            }

            Matrix4x4 localToWorld = m_Transform.localToWorldMatrix;
            foreach (VoxelCoordinate coordinate in m_Voxels)
            {
                Bounds voxelBounds = VoxelGeometryUtility.GetVoxelWorldBounds(
                    coordinate,
                    m_Settings,
                    localToWorld);
                if (shape.Intersects(voxelBounds, offset))
                {
                    return true;
                }
            }

            return false;
        }

        internal bool IsBlocked<TShape>(in TShape shape, Vector3 offset)
            where TShape : struct, IVoxelShape
        {
            Bounds queryBounds = VoxelGeometryUtility.GetOffsetBounds(in shape, offset);
            if (!IsActive || m_Voxels.Count == 0 || m_Transform == null
                || !queryBounds.Intersects(CalculateWorldBounds()))
            {
                return false;
            }

            Matrix4x4 localToWorld = m_Transform.localToWorldMatrix;
            foreach (VoxelCoordinate coordinate in m_Voxels)
            {
                Bounds voxelBounds = VoxelGeometryUtility.GetVoxelWorldBounds(
                    coordinate,
                    m_Settings,
                    localToWorld);
                if (shape.Intersects(voxelBounds, offset))
                {
                    return true;
                }
            }

            return false;
        }

        private Bounds CalculateWorldBounds()
        {
            Vector3 min = m_LocalBounds.min;
            Vector3 max = m_LocalBounds.max;
            Vector3 worldMin = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            Vector3 worldMax = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < 8; i++)
            {
                Vector3 localPoint = new Vector3(
                    (i & 1) == 0 ? min.x : max.x,
                    (i & 2) == 0 ? min.y : max.y,
                    (i & 4) == 0 ? min.z : max.z);
                Vector3 worldPoint = m_Transform.TransformPoint(localPoint);
                worldMin = Vector3.Min(worldMin, worldPoint);
                worldMax = Vector3.Max(worldMax, worldPoint);
            }

            return new Bounds((worldMin + worldMax) * 0.5f, worldMax - worldMin);
        }

        private static Bounds CalculateLocalBounds(
            VoxelWorldSettings settings,
            IEnumerable<VoxelCoordinate> coordinates)
        {
            Vector3 min = Vector3.positiveInfinity;
            Vector3 max = Vector3.negativeInfinity;
            bool hasVoxel = false;
            foreach (VoxelCoordinate coordinate in coordinates)
            {
                Vector3 voxelMin = coordinate.ToWorldMin(settings);
                Vector3 voxelMax = voxelMin + settings.VoxelSize;
                min = Vector3.Min(min, voxelMin);
                max = Vector3.Max(max, voxelMax);
                hasVoxel = true;
            }

            if (!hasVoxel)
            {
                return new Bounds(Vector3.zero, Vector3.zero);
            }

            return new Bounds((min + max) * 0.5f, max - min);
        }
    }
}
