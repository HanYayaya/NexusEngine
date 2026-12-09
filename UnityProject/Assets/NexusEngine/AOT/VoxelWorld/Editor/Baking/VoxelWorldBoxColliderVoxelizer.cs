using UnityEngine;
using VoxelWorld.Runtime;

namespace VoxelWorld.Editor
{
    internal static class VoxelWorldBoxColliderVoxelizer
    {
        private const float IntersectionEpsilon = 0.00001f;

        public static int Voxelize(Transform coordinateTransform, VoxelWorldBakeContext bakeContext)
        {
            BoxCollider[] colliders = Object.FindObjectsOfType<BoxCollider>(true);
            int voxelizedColliderCount = 0;

            for (int i = 0; i < colliders.Length; i++)
            {
                BoxCollider collider = colliders[i];
                if (!IsEligible(collider, bakeContext)
                    || !TryCreateOrientedBox(coordinateTransform, collider, out OrientedBox box)
                    || !VoxelWorldSceneGeometryUtility.TryGetVoxelBounds(
                        coordinateTransform,
                        collider.bounds,
                        bakeContext.Settings,
                        out VoxelWorldBounds voxelBounds))
                {
                    continue;
                }

                for (long z = voxelBounds.MinInclusive.Z; z < voxelBounds.MaxExclusive.Z; z++)
                {
                    for (long y = voxelBounds.MinInclusive.Y; y < voxelBounds.MaxExclusive.Y; y++)
                    {
                        for (long x = voxelBounds.MinInclusive.X; x < voxelBounds.MaxExclusive.X; x++)
                        {
                            VoxelCoordinate coordinate = new VoxelCoordinate((int)x, (int)y, (int)z);
                            if (IntersectsVoxel(coordinate.ToWorldCenter(bakeContext.Settings), bakeContext.Settings.VoxelSize * 0.5f, box))
                            {
                                bakeContext.Add(collider, coordinate);
                            }
                        }
                    }
                }

                voxelizedColliderCount++;
            }

            return voxelizedColliderCount;
        }

        private static bool IsEligible(BoxCollider collider, VoxelWorldBakeContext bakeContext)
        {
            if (collider == null
                || !collider.enabled
                || !collider.gameObject.activeInHierarchy
                || !collider.gameObject.scene.IsValid()
                || !collider.gameObject.scene.isLoaded)
            {
                return false;
            }

            if (collider.GetComponent<Camera>() != null || collider.GetComponent<Light>() != null)
            {
                return false;
            }

            DynamicVoxelObject target = bakeContext == null ? null : bakeContext.TargetDynamicObject;
            if (target != null)
            {
                return collider.GetComponentInParent<DynamicVoxelObject>() == target;
            }

            if (collider.GetComponentInParent<VoxelWorldData>() != null)
            {
                return false;
            }

            return true;
        }

        private static bool TryCreateOrientedBox(
            Transform coordinateTransform,
            BoxCollider collider,
            out OrientedBox box)
        {
            Vector3 worldCenter = collider.transform.TransformPoint(collider.center);
            Vector3 localCenter = coordinateTransform.InverseTransformPoint(worldCenter);

            Vector3 localAxisX = coordinateTransform.InverseTransformVector(
                collider.transform.TransformVector(Vector3.right * (collider.size.x * 0.5f)));
            Vector3 localAxisY = coordinateTransform.InverseTransformVector(
                collider.transform.TransformVector(Vector3.up * (collider.size.y * 0.5f)));
            Vector3 localAxisZ = coordinateTransform.InverseTransformVector(
                collider.transform.TransformVector(Vector3.forward * (collider.size.z * 0.5f)));

            float extentX = localAxisX.magnitude;
            float extentY = localAxisY.magnitude;
            float extentZ = localAxisZ.magnitude;
            if (extentX <= IntersectionEpsilon
                || extentY <= IntersectionEpsilon
                || extentZ <= IntersectionEpsilon)
            {
                box = default(OrientedBox);
                return false;
            }

            box = new OrientedBox(
                localCenter,
                localAxisX / extentX,
                localAxisY / extentY,
                localAxisZ / extentZ,
                extentX,
                extentY,
                extentZ);
            return true;
        }

        private static bool IntersectsVoxel(Vector3 voxelCenter, Vector3 voxelExtents, OrientedBox box)
        {
            Vector3 separation = box.Center - voxelCenter;

            // Test the three voxel axes and the three BoxCollider axes.
            for (int axisIndex = 0; axisIndex < 3; axisIndex++)
            {
                Vector3 axis = GetVoxelAxis(axisIndex);
                float radius = GetVoxelRadius(voxelExtents, axis);
                float otherRadius = Mathf.Abs(Vector3.Dot(axis, box.AxisX)) * box.ExtentX
                    + Mathf.Abs(Vector3.Dot(axis, box.AxisY)) * box.ExtentY
                    + Mathf.Abs(Vector3.Dot(axis, box.AxisZ)) * box.ExtentZ;
                if (Mathf.Abs(Vector3.Dot(separation, axis)) > radius + otherRadius + IntersectionEpsilon)
                {
                    return false;
                }
            }

            for (int axisIndex = 0; axisIndex < 3; axisIndex++)
            {
                Vector3 axis = GetBoxAxis(box, axisIndex);
                float radius = GetVoxelRadius(voxelExtents, axis);
                float otherRadius = GetBoxExtent(box, axisIndex);
                if (Mathf.Abs(Vector3.Dot(separation, axis)) > radius + otherRadius + IntersectionEpsilon)
                {
                    return false;
                }
            }

            // Test the nine cross-product axes. Parallel axes are skipped.
            for (int voxelAxisIndex = 0; voxelAxisIndex < 3; voxelAxisIndex++)
            {
                Vector3 voxelAxis = GetVoxelAxis(voxelAxisIndex);
                for (int boxAxisIndex = 0; boxAxisIndex < 3; boxAxisIndex++)
                {
                    Vector3 axis = Vector3.Cross(voxelAxis, GetBoxAxis(box, boxAxisIndex));
                    float axisMagnitude = axis.magnitude;
                    if (axisMagnitude <= IntersectionEpsilon)
                    {
                        continue;
                    }

                    axis /= axisMagnitude;
                    float radius = GetVoxelRadius(voxelExtents, axis);
                    float otherRadius = Mathf.Abs(Vector3.Dot(axis, box.AxisX)) * box.ExtentX
                        + Mathf.Abs(Vector3.Dot(axis, box.AxisY)) * box.ExtentY
                        + Mathf.Abs(Vector3.Dot(axis, box.AxisZ)) * box.ExtentZ;
                    if (Mathf.Abs(Vector3.Dot(separation, axis)) > radius + otherRadius + IntersectionEpsilon)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static float GetVoxelRadius(Vector3 extents, Vector3 axis)
        {
            return Mathf.Abs(axis.x) * extents.x
                + Mathf.Abs(axis.y) * extents.y
                + Mathf.Abs(axis.z) * extents.z;
        }

        private static Vector3 GetVoxelAxis(int index)
        {
            return index == 0 ? Vector3.right : index == 1 ? Vector3.up : Vector3.forward;
        }

        private static Vector3 GetBoxAxis(OrientedBox box, int index)
        {
            return index == 0 ? box.AxisX : index == 1 ? box.AxisY : box.AxisZ;
        }

        private static float GetBoxExtent(OrientedBox box, int index)
        {
            return index == 0 ? box.ExtentX : index == 1 ? box.ExtentY : box.ExtentZ;
        }

        private readonly struct OrientedBox
        {
            public readonly Vector3 Center;
            public readonly Vector3 AxisX;
            public readonly Vector3 AxisY;
            public readonly Vector3 AxisZ;
            public readonly float ExtentX;
            public readonly float ExtentY;
            public readonly float ExtentZ;

            public OrientedBox(
                Vector3 center,
                Vector3 axisX,
                Vector3 axisY,
                Vector3 axisZ,
                float extentX,
                float extentY,
                float extentZ)
            {
                Center = center;
                AxisX = axisX;
                AxisY = axisY;
                AxisZ = axisZ;
                ExtentX = extentX;
                ExtentY = extentY;
                ExtentZ = extentZ;
            }
        }
    }
}
