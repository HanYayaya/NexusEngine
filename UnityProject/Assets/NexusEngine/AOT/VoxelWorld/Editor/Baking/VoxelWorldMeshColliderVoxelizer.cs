using System.Collections.Generic;
using UnityEngine;
using VoxelWorld.Runtime;

namespace VoxelWorld.Editor
{
    internal static class VoxelWorldMeshColliderVoxelizer
    {
        private const float IntersectionEpsilon = 0.00001f;

        public static int Voxelize(Transform coordinateTransform, VoxelWorldBakeContext bakeContext)
        {
            MeshCollider[] colliders = Object.FindObjectsOfType<MeshCollider>(true);
            int voxelizedColliderCount = 0;
            for (int i = 0; i < colliders.Length; i++)
            {
                MeshCollider collider = colliders[i];
                if (!IsEligible(collider, bakeContext) || !TryVoxelizeCollider(coordinateTransform, collider, bakeContext))
                {
                    continue;
                }

                voxelizedColliderCount++;
            }

            return voxelizedColliderCount;
        }

        private static bool IsEligible(MeshCollider collider, VoxelWorldBakeContext bakeContext)
        {
            if (collider == null
                || !collider.enabled
                || !collider.gameObject.activeInHierarchy
                || !collider.gameObject.scene.IsValid()
                || !collider.gameObject.scene.isLoaded
                || collider.sharedMesh == null
                || !collider.sharedMesh.isReadable)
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

        private static bool TryVoxelizeCollider(
            Transform coordinateTransform,
            MeshCollider collider,
            VoxelWorldBakeContext bakeContext)
        {
            if (!VoxelWorldSceneGeometryUtility.TryGetVoxelBounds(
                    coordinateTransform,
                    collider.bounds,
                    bakeContext.Settings,
                    out VoxelWorldBounds colliderBounds))
            {
                return false;
            }

            VoxelWorldBounds floodBounds = Expand(colliderBounds, 1);
            Vector3[] localVertices;
            int[] triangles;
            try
            {
                Mesh mesh = collider.sharedMesh;
                Vector3[] vertices = mesh.vertices;
                triangles = mesh.triangles;
                localVertices = new Vector3[vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                {
                    localVertices[i] = coordinateTransform.InverseTransformPoint(
                        collider.transform.TransformPoint(vertices[i]));
                }
            }
            catch (System.Exception)
            {
                return false;
            }

            if (triangles.Length < 3)
            {
                return false;
            }

            HashSet<VoxelCoordinate> surfaceVoxels = new HashSet<VoxelCoordinate>();
            Vector3 voxelExtents = bakeContext.Settings.VoxelSize * 0.5f;
            for (int triangleIndex = 0; triangleIndex + 2 < triangles.Length; triangleIndex += 3)
            {
                int index0 = triangles[triangleIndex];
                int index1 = triangles[triangleIndex + 1];
                int index2 = triangles[triangleIndex + 2];
                if (index0 < 0 || index0 >= localVertices.Length
                    || index1 < 0 || index1 >= localVertices.Length
                    || index2 < 0 || index2 >= localVertices.Length)
                {
                    continue;
                }

                Vector3 vertex0 = localVertices[index0];
                Vector3 vertex1 = localVertices[index1];
                Vector3 vertex2 = localVertices[index2];
                if (!VoxelWorldSceneGeometryUtility.TryGetVoxelBounds(
                        coordinateTransform,
                        GetWorldBounds(coordinateTransform, vertex0, vertex1, vertex2),
                        bakeContext.Settings,
                        out VoxelWorldBounds triangleBounds))
                {
                    continue;
                }

                for (long z = triangleBounds.MinInclusive.Z; z < triangleBounds.MaxExclusive.Z; z++)
                {
                    for (long y = triangleBounds.MinInclusive.Y; y < triangleBounds.MaxExclusive.Y; y++)
                    {
                        for (long x = triangleBounds.MinInclusive.X; x < triangleBounds.MaxExclusive.X; x++)
                        {
                            VoxelCoordinate coordinate = new VoxelCoordinate((int)x, (int)y, (int)z);
                            if (IntersectsTriangleVoxel(
                                    vertex0,
                                    vertex1,
                                    vertex2,
                                    coordinate.ToWorldCenter(bakeContext.Settings),
                                    voxelExtents))
                            {
                                surfaceVoxels.Add(coordinate);
                            }
                        }
                    }
                }
            }

            if (surfaceVoxels.Count == 0)
            {
                return false;
            }

            foreach (VoxelCoordinate surfaceVoxel in surfaceVoxels)
            {
                bakeContext.Add(collider, surfaceVoxel);
            }

            HashSet<VoxelCoordinate> outsideVoxels = FloodOutside(floodBounds, surfaceVoxels);
            for (long z = floodBounds.MinInclusive.Z; z < floodBounds.MaxExclusive.Z; z++)
            {
                for (long y = floodBounds.MinInclusive.Y; y < floodBounds.MaxExclusive.Y; y++)
                {
                    for (long x = floodBounds.MinInclusive.X; x < floodBounds.MaxExclusive.X; x++)
                    {
                        VoxelCoordinate coordinate = new VoxelCoordinate((int)x, (int)y, (int)z);
                        if (!surfaceVoxels.Contains(coordinate) && !outsideVoxels.Contains(coordinate))
                        {
                            bakeContext.Add(collider, coordinate);
                        }
                    }
                }
            }

            return true;
        }

        private static Bounds GetWorldBounds(
            Transform coordinateTransform,
            Vector3 localVertex0,
            Vector3 localVertex1,
            Vector3 localVertex2)
        {
            // The vertices are already in coordinate-transform local space. Convert them to world
            // space so the shared bounds utility can apply the same path as the
            // BoxCollider and selection preview code.
            Vector3 worldVertex0 = coordinateTransform.TransformPoint(localVertex0);
            Vector3 worldVertex1 = coordinateTransform.TransformPoint(localVertex1);
            Vector3 worldVertex2 = coordinateTransform.TransformPoint(localVertex2);
            Bounds bounds = new Bounds(worldVertex0, Vector3.zero);
            bounds.Encapsulate(worldVertex1);
            bounds.Encapsulate(worldVertex2);
            return bounds;
        }

        private static VoxelWorldBounds Expand(VoxelWorldBounds bounds, int amount)
        {
            return new VoxelWorldBounds(
                new VoxelCoordinate(
                    bounds.MinInclusive.X - amount,
                    bounds.MinInclusive.Y - amount,
                    bounds.MinInclusive.Z - amount),
                new VoxelCoordinate(
                    bounds.MaxExclusive.X + amount,
                    bounds.MaxExclusive.Y + amount,
                    bounds.MaxExclusive.Z + amount));
        }

        private static HashSet<VoxelCoordinate> FloodOutside(
            VoxelWorldBounds bounds,
            HashSet<VoxelCoordinate> surfaceVoxels)
        {
            HashSet<VoxelCoordinate> outsideVoxels = new HashSet<VoxelCoordinate>();
            Queue<VoxelCoordinate> queue = new Queue<VoxelCoordinate>();

            for (int z = bounds.MinInclusive.Z; z < bounds.MaxExclusive.Z; z++)
            {
                for (int y = bounds.MinInclusive.Y; y < bounds.MaxExclusive.Y; y++)
                {
                    EnqueueIfOutside(new VoxelCoordinate(bounds.MinInclusive.X, y, z), bounds, surfaceVoxels, outsideVoxels, queue);
                    EnqueueIfOutside(new VoxelCoordinate(bounds.MaxExclusive.X - 1, y, z), bounds, surfaceVoxels, outsideVoxels, queue);
                }
            }

            for (int z = bounds.MinInclusive.Z; z < bounds.MaxExclusive.Z; z++)
            {
                for (int x = bounds.MinInclusive.X; x < bounds.MaxExclusive.X; x++)
                {
                    EnqueueIfOutside(new VoxelCoordinate(x, bounds.MinInclusive.Y, z), bounds, surfaceVoxels, outsideVoxels, queue);
                    EnqueueIfOutside(new VoxelCoordinate(x, bounds.MaxExclusive.Y - 1, z), bounds, surfaceVoxels, outsideVoxels, queue);
                }
            }

            for (int y = bounds.MinInclusive.Y; y < bounds.MaxExclusive.Y; y++)
            {
                for (int x = bounds.MinInclusive.X; x < bounds.MaxExclusive.X; x++)
                {
                    EnqueueIfOutside(new VoxelCoordinate(x, y, bounds.MinInclusive.Z), bounds, surfaceVoxels, outsideVoxels, queue);
                    EnqueueIfOutside(new VoxelCoordinate(x, y, bounds.MaxExclusive.Z - 1), bounds, surfaceVoxels, outsideVoxels, queue);
                }
            }

            while (queue.Count > 0)
            {
                VoxelCoordinate current = queue.Dequeue();
                EnqueueIfOutside(new VoxelCoordinate(current.X - 1, current.Y, current.Z), bounds, surfaceVoxels, outsideVoxels, queue);
                EnqueueIfOutside(new VoxelCoordinate(current.X + 1, current.Y, current.Z), bounds, surfaceVoxels, outsideVoxels, queue);
                EnqueueIfOutside(new VoxelCoordinate(current.X, current.Y - 1, current.Z), bounds, surfaceVoxels, outsideVoxels, queue);
                EnqueueIfOutside(new VoxelCoordinate(current.X, current.Y + 1, current.Z), bounds, surfaceVoxels, outsideVoxels, queue);
                EnqueueIfOutside(new VoxelCoordinate(current.X, current.Y, current.Z - 1), bounds, surfaceVoxels, outsideVoxels, queue);
                EnqueueIfOutside(new VoxelCoordinate(current.X, current.Y, current.Z + 1), bounds, surfaceVoxels, outsideVoxels, queue);
            }

            return outsideVoxels;
        }

        private static void EnqueueIfOutside(
            VoxelCoordinate coordinate,
            VoxelWorldBounds bounds,
            HashSet<VoxelCoordinate> surfaceVoxels,
            HashSet<VoxelCoordinate> outsideVoxels,
            Queue<VoxelCoordinate> queue)
        {
            if (bounds.Contains(coordinate)
                && !surfaceVoxels.Contains(coordinate)
                && outsideVoxels.Add(coordinate))
            {
                queue.Enqueue(coordinate);
            }
        }

        private static bool IntersectsTriangleVoxel(
            Vector3 vertex0,
            Vector3 vertex1,
            Vector3 vertex2,
            Vector3 voxelCenter,
            Vector3 voxelExtents)
        {
            Vector3 relative0 = vertex0 - voxelCenter;
            Vector3 relative1 = vertex1 - voxelCenter;
            Vector3 relative2 = vertex2 - voxelCenter;

            if (Mathf.Min(relative0.x, relative1.x, relative2.x) > voxelExtents.x + IntersectionEpsilon
                || Mathf.Max(relative0.x, relative1.x, relative2.x) < -voxelExtents.x - IntersectionEpsilon
                || Mathf.Min(relative0.y, relative1.y, relative2.y) > voxelExtents.y + IntersectionEpsilon
                || Mathf.Max(relative0.y, relative1.y, relative2.y) < -voxelExtents.y - IntersectionEpsilon
                || Mathf.Min(relative0.z, relative1.z, relative2.z) > voxelExtents.z + IntersectionEpsilon
                || Mathf.Max(relative0.z, relative1.z, relative2.z) < -voxelExtents.z - IntersectionEpsilon)
            {
                return false;
            }

            Vector3 edge0 = relative1 - relative0;
            Vector3 edge1 = relative2 - relative1;
            Vector3 edge2 = relative0 - relative2;
            Vector3 normal = Vector3.Cross(edge0, edge1);
            if (normal.sqrMagnitude > IntersectionEpsilon * IntersectionEpsilon)
            {
                float radius = GetVoxelRadius(voxelExtents, normal);
                if (Mathf.Abs(Vector3.Dot(normal, relative0)) > radius + IntersectionEpsilon)
                {
                    return false;
                }
            }

            if (HasSeparatingAxis(edge0, Vector3.right, relative0, relative1, relative2, voxelExtents)
                || HasSeparatingAxis(edge0, Vector3.up, relative0, relative1, relative2, voxelExtents)
                || HasSeparatingAxis(edge0, Vector3.forward, relative0, relative1, relative2, voxelExtents)
                || HasSeparatingAxis(edge1, Vector3.right, relative0, relative1, relative2, voxelExtents)
                || HasSeparatingAxis(edge1, Vector3.up, relative0, relative1, relative2, voxelExtents)
                || HasSeparatingAxis(edge1, Vector3.forward, relative0, relative1, relative2, voxelExtents)
                || HasSeparatingAxis(edge2, Vector3.right, relative0, relative1, relative2, voxelExtents)
                || HasSeparatingAxis(edge2, Vector3.up, relative0, relative1, relative2, voxelExtents)
                || HasSeparatingAxis(edge2, Vector3.forward, relative0, relative1, relative2, voxelExtents))
            {
                return false;
            }

            return true;
        }

        private static bool HasSeparatingAxis(
            Vector3 edge,
            Vector3 boxAxis,
            Vector3 vertex0,
            Vector3 vertex1,
            Vector3 vertex2,
            Vector3 voxelExtents)
        {
            Vector3 axis = Vector3.Cross(edge, boxAxis);
            float axisMagnitude = axis.magnitude;
            if (axisMagnitude <= IntersectionEpsilon)
            {
                return false;
            }

            float projection0 = Vector3.Dot(axis, vertex0);
            float projection1 = Vector3.Dot(axis, vertex1);
            float projection2 = Vector3.Dot(axis, vertex2);
            float triangleMin = Mathf.Min(projection0, projection1, projection2);
            float triangleMax = Mathf.Max(projection0, projection1, projection2);
            float boxRadius = GetVoxelRadius(voxelExtents, axis);
            return triangleMin > boxRadius + IntersectionEpsilon
                || triangleMax < -boxRadius - IntersectionEpsilon;
        }

        private static float GetVoxelRadius(Vector3 extents, Vector3 axis)
        {
            return Mathf.Abs(axis.x) * extents.x
                + Mathf.Abs(axis.y) * extents.y
                + Mathf.Abs(axis.z) * extents.z;
        }
    }
}
