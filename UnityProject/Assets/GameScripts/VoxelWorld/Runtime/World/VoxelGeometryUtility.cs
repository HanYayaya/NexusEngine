using UnityEngine;

namespace VoxelWorld.Runtime
{
    internal static class VoxelGeometryUtility
    {
        internal static bool CapsuleIntersectsBounds(
            VoxelCapsule capsule,
            Bounds bounds,
            Vector3 offset)
        {
            Bounds capsuleBounds = capsule.WorldBounds;
            capsuleBounds.center += offset;
            if (!capsuleBounds.Intersects(bounds))
            {
                return false;
            }

            Vector3 start = capsule.BottomCenter + offset;
            Vector3 end = capsule.TopCenter + offset;
            Vector3 segment = end - start;
            float low = 0f;
            float high = 1f;
            for (int i = 0; i < 20; i++)
            {
                float first = (low * 2f + high) / 3f;
                float second = (low + high * 2f) / 3f;
                if (DistanceSquaredToBounds(start + segment * first, bounds)
                    <= DistanceSquaredToBounds(start + segment * second, bounds))
                {
                    high = second;
                }
                else
                {
                    low = first;
                }
            }

            float distanceSquared = DistanceSquaredToBounds(start + segment * ((low + high) * 0.5f), bounds);
            return distanceSquared <= capsule.Radius * capsule.Radius;
        }

        internal static Bounds GetOffsetBounds(IVoxelShape shape, Vector3 offset)
        {
            Bounds bounds = shape.WorldBounds;
            bounds.center += offset;
            return bounds;
        }

        internal static Bounds GetOffsetBounds<TShape>(in TShape shape, Vector3 offset)
            where TShape : struct, IVoxelShape
        {
            Bounds bounds = shape.WorldBounds;
            bounds.center += offset;
            return bounds;
        }

        internal static Bounds TransformBounds(Matrix4x4 matrix, Bounds bounds)
        {
            Vector3 min = bounds.min;
            Vector3 max = bounds.max;
            Vector3 transformedMin = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            Vector3 transformedMax = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < 8; i++)
            {
                Vector3 point = matrix.MultiplyPoint3x4(new Vector3(
                    (i & 1) == 0 ? min.x : max.x,
                    (i & 2) == 0 ? min.y : max.y,
                    (i & 4) == 0 ? min.z : max.z));
                transformedMin = Vector3.Min(transformedMin, point);
                transformedMax = Vector3.Max(transformedMax, point);
            }

            return new Bounds((transformedMin + transformedMax) * 0.5f, transformedMax - transformedMin);
        }

        internal static Bounds GetVoxelWorldBounds(
            VoxelCoordinate coordinate,
            VoxelWorldSettings settings,
            Matrix4x4 localToWorld)
        {
            Bounds localBounds = new Bounds(
                coordinate.ToWorldMin(settings) + settings.VoxelSize * 0.5f,
                settings.VoxelSize);
            return TransformBounds(localToWorld, localBounds);
        }

        private static float DistanceSquaredToBounds(Vector3 point, Bounds bounds)
        {
            Vector3 closest = new Vector3(
                Mathf.Clamp(point.x, bounds.min.x, bounds.max.x),
                Mathf.Clamp(point.y, bounds.min.y, bounds.max.y),
                Mathf.Clamp(point.z, bounds.min.z, bounds.max.z));
            return (point - closest).sqrMagnitude;
        }
    }
}
