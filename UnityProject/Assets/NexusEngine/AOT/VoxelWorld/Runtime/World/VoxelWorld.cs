using System;
using System.Collections.Generic;
using UnityEngine;

namespace VoxelWorld.Runtime
{
    /// <summary>
    /// Runtime voxel world composed of a read-only static layer and a mutable dynamic layer.
    /// SetVoxel and the box helpers are editor/build-time helpers for constructing static data.
    /// </summary>
    public sealed class VoxelWorld
    {
        private readonly Dictionary<VoxelChunkCoordinate, VoxelChunk> m_BuildChunks;
        private readonly Matrix4x4 m_LocalToWorld;
        private readonly Matrix4x4 m_WorldToLocal;

        public StaticVoxelLayer StaticLayer { get; }
        public DynamicVoxelLayer DynamicLayer { get; }

        /// <summary>
        /// Creates a runtime world from the explicitly supplied scene data.
        /// </summary>
        public VoxelWorld(VoxelWorldData data)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            StaticLayer = new StaticVoxelLayer(data.StaticAsset);
            DynamicLayer = new DynamicVoxelLayer();
            m_BuildChunks = new Dictionary<VoxelChunkCoordinate, VoxelChunk>();
            m_LocalToWorld = data.transform.localToWorldMatrix;
            m_WorldToLocal = m_LocalToWorld.inverse;

            IReadOnlyList<DynamicVoxelObject> dynamicObjects = data.DynamicObjects;
            for (int i = 0; i < dynamicObjects.Count; i++)
            {
                DynamicVoxelObject dynamicObject = dynamicObjects[i];
                if (dynamicObject != null)
                {
                    dynamicObject.Bind(this);
                }
            }
        }

        private VoxelChunk GetOrCreateBuildChunk(VoxelChunkCoordinate coordinate)
        {
            if (m_BuildChunks.TryGetValue(coordinate, out VoxelChunk chunk))
            {
                return chunk;
            }

            chunk = new VoxelChunk(coordinate, RequireStaticSettings());
            m_BuildChunks.Add(coordinate, chunk);
            return chunk;
        }

        /// <summary>
        /// Returns the final occupancy at a position expressed in this world's
        /// continuous coordinate space. Static and dynamic layers are queried
        /// with their own grid settings and combined by union semantics.
        /// </summary>
        public VoxelData GetVoxel(Vector3 worldPosition)
        {
            return IsSolid(worldPosition) ? VoxelData.Solid : VoxelData.Empty;
        }

        public void SetVoxel(VoxelCoordinate coordinate, VoxelData data)
        {
            VoxelWorldSettings settings = RequireStaticSettings();
            VoxelChunkCoordinate chunkCoordinate = coordinate.ToChunkCoordinate(settings);
            VoxelLocalCoordinate localCoordinate = coordinate.ToLocalCoordinate(settings);

            if (!m_BuildChunks.TryGetValue(chunkCoordinate, out VoxelChunk chunk))
            {
                if (data.State == VoxelState.Empty)
                {
                    return;
                }

                chunk = GetOrCreateBuildChunk(chunkCoordinate);
            }

            chunk.SetVoxel(localCoordinate, data);
        }

        public void FillBox(VoxelWorldBounds bounds, VoxelData data)
        {
            for (long z = bounds.MinInclusive.Z; z < bounds.MaxExclusive.Z; z++)
            {
                for (long y = bounds.MinInclusive.Y; y < bounds.MaxExclusive.Y; y++)
                {
                    for (long x = bounds.MinInclusive.X; x < bounds.MaxExclusive.X; x++)
                    {
                        SetVoxel(new VoxelCoordinate((int)x, (int)y, (int)z), data);
                    }
                }
            }
        }

        public void ClearBox(VoxelWorldBounds bounds)
        {
            FillBox(bounds, VoxelData.Empty);
        }

        public void SetColumn(int x, int z, int minYInclusive, int maxYExclusive, VoxelData data)
        {
            ValidateRange(minYInclusive, maxYExclusive, nameof(minYInclusive), nameof(maxYExclusive));
            for (long y = minYInclusive; y < maxYExclusive; y++)
            {
                SetVoxel(new VoxelCoordinate(x, (int)y, z), data);
            }
        }

        public void SetLayer(int y, int minXInclusive, int minZInclusive, int maxXExclusive, int maxZExclusive, VoxelData data)
        {
            ValidateRange(minXInclusive, maxXExclusive, nameof(minXInclusive), nameof(maxXExclusive));
            ValidateRange(minZInclusive, maxZExclusive, nameof(minZInclusive), nameof(maxZExclusive));
            for (long z = minZInclusive; z < maxZExclusive; z++)
            {
                for (long x = minXInclusive; x < maxXExclusive; x++)
                {
                    SetVoxel(new VoxelCoordinate((int)x, y, (int)z), data);
                }
            }
        }

        public bool IsSolid(Vector3 worldPosition)
        {
            VoxelWorldSettings settings = StaticLayer.Settings;
            if (settings == null)
            {
                return DynamicLayer.IsSolid(worldPosition);
            }

            Vector3 localPosition = m_WorldToLocal.MultiplyPoint3x4(worldPosition);
            VoxelCoordinate coordinate = settings.WorldToVoxel(localPosition);
            if (TryGetBuildVoxel(coordinate, out VoxelData buildData))
            {
                return buildData.IsSolid || DynamicLayer.IsSolid(worldPosition);
            }

            return StaticLayer.IsSolid(coordinate) || DynamicLayer.IsSolid(worldPosition);
        }

        /// <summary>
        /// Returns whether a runtime shape intersects any solid voxel.
        /// </summary>
        public bool IsBlocked(IVoxelShape shape)
        {
            ValidateShape(shape);
            return IsBlocked(shape, Vector3.zero);
        }

        /// <summary>
        /// Allocation-free query overload for value-type shapes.
        /// </summary>
        public bool IsBlocked<TShape>(in TShape shape)
            where TShape : struct, IVoxelShape
        {
            return IsBlocked(in shape, Vector3.zero);
        }

        public bool IsFree(IVoxelShape shape)
        {
            ValidateShape(shape);
            return !IsBlocked(shape, Vector3.zero);
        }

        public bool IsFree<TShape>(in TShape shape)
            where TShape : struct, IVoxelShape
        {
            return !IsBlocked(in shape, Vector3.zero);
        }

        /// <summary>
        /// Checks for support below a shape without requiring a transform
        /// update or a precomputed navigation surface.
        /// </summary>
        public bool IsGrounded(IVoxelShape shape, float probeDistance)
        {
            ValidateShape(shape);
            ValidateDistance(probeDistance);
            if (probeDistance <= Mathf.Epsilon)
            {
                return IsSolid(shape.BottomCenter + Vector3.down * 0.001f);
            }

            return FindGround(shape, probeDistance, out _);
        }

        public bool IsGrounded<TShape>(in TShape shape, float probeDistance)
            where TShape : struct, IVoxelShape
        {
            ValidateDistance(probeDistance);
            if (probeDistance <= Mathf.Epsilon)
            {
                return IsSolid(shape.BottomCenter + Vector3.down * 0.001f);
            }

            return FindGround(in shape, probeDistance, out _);
        }

        /// <summary>
        /// Finds the nearest support below a shape and returns the downward
        /// distance to it. The first implementation uses bounded probing and
        /// binary refinement over the final interval.
        /// </summary>
        public bool FindGround(IVoxelShape shape, float maxDistance, out float distance)
        {
            ValidateShape(shape);
            ValidateDistance(maxDistance);
            distance = 0f;

            // Lift by a tiny epsilon so touching a support surface is treated
            // as contact rather than as penetration.
            const float ContactEpsilon = 0.001f;
            Vector3 liftedOffset = Vector3.up * ContactEpsilon;
            if (IsBlocked(shape, liftedOffset))
            {
                return false;
            }

            if (maxDistance <= Mathf.Epsilon)
            {
                return IsSolid(shape.BottomCenter + Vector3.down * ContactEpsilon);
            }

            float searchDistance = maxDistance + ContactEpsilon;
            float step = Mathf.Max(0.01f, searchDistance / 16f);
            float previousDistance = 0f;
            for (float currentDistance = step; currentDistance < searchDistance; currentDistance += step)
            {
                Vector3 offset = liftedOffset + Vector3.down * currentDistance;
                if (IsBlocked(shape, offset))
                {
                    distance = Mathf.Max(0f, RefineGroundDistance(shape, previousDistance, currentDistance) - ContactEpsilon);
                    return distance <= maxDistance;
                }

                previousDistance = currentDistance;
            }

            if (IsBlocked(shape, liftedOffset + Vector3.down * searchDistance))
            {
                distance = Mathf.Max(0f, RefineGroundDistance(shape, previousDistance, searchDistance) - ContactEpsilon);
                return distance <= maxDistance;
            }

            return false;
        }

        public bool FindGround<TShape>(in TShape shape, float maxDistance, out float distance)
            where TShape : struct, IVoxelShape
        {
            ValidateDistance(maxDistance);
            distance = 0f;

            const float ContactEpsilon = 0.001f;
            Vector3 liftedOffset = Vector3.up * ContactEpsilon;
            if (IsBlocked(in shape, liftedOffset))
            {
                return false;
            }

            if (maxDistance <= Mathf.Epsilon)
            {
                return IsSolid(shape.BottomCenter + Vector3.down * ContactEpsilon);
            }

            float searchDistance = maxDistance + ContactEpsilon;
            float step = Mathf.Max(0.01f, searchDistance / 16f);
            float previousDistance = 0f;
            for (float currentDistance = step; currentDistance < searchDistance; currentDistance += step)
            {
                Vector3 offset = liftedOffset + Vector3.down * currentDistance;
                if (IsBlocked(in shape, offset))
                {
                    distance = Mathf.Max(0f, RefineGroundDistance(in shape, previousDistance, currentDistance) - ContactEpsilon);
                    return distance <= maxDistance;
                }

                previousDistance = currentDistance;
            }

            if (IsBlocked(in shape, liftedOffset + Vector3.down * searchDistance))
            {
                distance = Mathf.Max(0f, RefineGroundDistance(in shape, previousDistance, searchDistance) - ContactEpsilon);
                return distance <= maxDistance;
            }

            return false;
        }

        public bool IsStandable(IVoxelShape shape, float groundCheckDistance)
        {
            ValidateShape(shape);
            return IsFree(shape) && IsGrounded(shape, groundCheckDistance);
        }

        public bool IsStandable<TShape>(in TShape shape, float groundCheckDistance)
            where TShape : struct, IVoxelShape
        {
            return IsFree(in shape) && IsGrounded(in shape, groundCheckDistance);
        }

        public void Clear()
        {
            m_BuildChunks.Clear();
            StaticLayer.Clear();
            DynamicLayer.Clear();
        }

        public IEnumerable<VoxelCoordinate> GetBuildSolidVoxels()
        {
            if (m_BuildChunks.Count == 0)
            {
                foreach (VoxelCoordinate coordinate in StaticLayer.GetSolidVoxels())
                {
                    yield return coordinate;
                }

                yield break;
            }

            foreach (VoxelChunk chunk in m_BuildChunks.Values)
            {
                VoxelWorldSettings settings = StaticLayer.Settings;
                for (int z = 0; z < settings.ChunkSize.z; z++)
                {
                    for (int y = 0; y < settings.ChunkSize.y; y++)
                    {
                        for (int x = 0; x < settings.ChunkSize.x; x++)
                        {
                            if (!chunk.GetVoxel(new VoxelLocalCoordinate(x, y, z)).IsSolid)
                            {
                                continue;
                            }

                            yield return new VoxelCoordinate(
                                chunk.Coordinate.X * settings.ChunkSize.x + x,
                                chunk.Coordinate.Y * settings.ChunkSize.y + y,
                                chunk.Coordinate.Z * settings.ChunkSize.z + z);
                        }
                    }
                }
            }
        }

        public IEnumerable<VoxelCoordinate> GetSolidVoxels()
        {
            HashSet<VoxelCoordinate> coordinates = new HashSet<VoxelCoordinate>();
            IEnumerable<VoxelCoordinate> staticCoordinates = m_BuildChunks.Count > 0
                ? GetBuildSolidVoxels()
                : StaticLayer.GetSolidVoxels();
            foreach (VoxelCoordinate coordinate in staticCoordinates)
            {
                coordinates.Add(coordinate);
                yield return coordinate;
            }

            foreach (VoxelCoordinate coordinate in DynamicLayer.GetSolidVoxels())
            {
                if (coordinates.Add(coordinate))
                {
                    yield return coordinate;
                }
            }
        }

        private bool TryGetBuildVoxel(VoxelCoordinate coordinate, out VoxelData data)
        {
            VoxelWorldSettings settings = StaticLayer.Settings;
            if (settings == null)
            {
                data = default(VoxelData);
                return false;
            }
            VoxelChunkCoordinate chunkCoordinate = coordinate.ToChunkCoordinate(settings);
            if (!m_BuildChunks.TryGetValue(chunkCoordinate, out VoxelChunk chunk))
            {
                data = default(VoxelData);
                return false;
            }

            data = chunk.GetVoxel(coordinate.ToLocalCoordinate(settings));
            return true;
        }

        private VoxelWorldSettings RequireStaticSettings()
        {
            if (StaticLayer.Settings == null)
            {
                throw new InvalidOperationException("VoxelWorld has no StaticVoxelAsset settings for static data construction.");
            }

            return StaticLayer.Settings;
        }

        private static void ValidateRange(int minInclusive, int maxExclusive, string minName, string maxName)
        {
            if (maxExclusive <= minInclusive)
            {
                throw new ArgumentException($"Range must satisfy {minName} < {maxName}.", maxName);
            }
        }

        private bool IsBlocked(IVoxelShape shape, Vector3 offset)
        {
            return StaticLayer.IsBlocked(shape, offset, m_LocalToWorld, m_WorldToLocal)
                || DynamicLayer.IsBlocked(shape, offset);
        }

        private bool IsBlocked<TShape>(in TShape shape, Vector3 offset)
            where TShape : struct, IVoxelShape
        {
            return StaticLayer.IsBlocked(in shape, offset, m_LocalToWorld, m_WorldToLocal)
                || DynamicLayer.IsBlocked(in shape, offset);
        }

        private float RefineGroundDistance(IVoxelShape shape, float freeDistance, float blockedDistance)
        {
            const float ContactEpsilon = 0.001f;
            Vector3 liftedOffset = Vector3.up * ContactEpsilon;
            for (int i = 0; i < 8; i++)
            {
                float midpoint = (freeDistance + blockedDistance) * 0.5f;
                if (IsBlocked(shape, liftedOffset + Vector3.down * midpoint))
                {
                    blockedDistance = midpoint;
                }
                else
                {
                    freeDistance = midpoint;
                }
            }

            return blockedDistance;
        }

        private float RefineGroundDistance<TShape>(in TShape shape, float freeDistance, float blockedDistance)
            where TShape : struct, IVoxelShape
        {
            const float ContactEpsilon = 0.001f;
            Vector3 liftedOffset = Vector3.up * ContactEpsilon;
            for (int i = 0; i < 8; i++)
            {
                float midpoint = (freeDistance + blockedDistance) * 0.5f;
                if (IsBlocked(in shape, liftedOffset + Vector3.down * midpoint))
                {
                    blockedDistance = midpoint;
                }
                else
                {
                    freeDistance = midpoint;
                }
            }

            return blockedDistance;
        }

        private static void ValidateShape(IVoxelShape shape)
        {
            if (shape == null)
            {
                throw new ArgumentNullException(nameof(shape));
            }
        }

        private static void ValidateDistance(float distance)
        {
            if (float.IsNaN(distance) || float.IsInfinity(distance) || distance < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(distance), distance, "Distance must be finite and non-negative.");
            }
        }
    }
}
