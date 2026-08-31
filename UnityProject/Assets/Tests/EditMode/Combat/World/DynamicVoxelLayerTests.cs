using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VoxelWorld.Runtime;

namespace VoxelWorld.Runtime.Tests
{
    [TestFixture]
    public sealed class DynamicVoxelLayerTests
    {
        [Test]
        public void OverlappingAddsReleaseIndependently()
        {
            VoxelWorldSettings settings = new VoxelWorldSettings();
            DynamicVoxelLayer layer = new DynamicVoxelLayer();
            VoxelCoordinate coordinate = new VoxelCoordinate(0, 0, 0);

            DynamicVoxelHandle first = layer.Add(settings, new[] { coordinate });
            DynamicVoxelHandle second = layer.Add(settings, new[] { coordinate });

            Assert.That(layer.IsSolid(coordinate.ToWorldCenter(settings)), Is.True);
            first.Release();
            Assert.That(layer.IsSolid(coordinate.ToWorldCenter(settings)), Is.True);
            second.Release();
            Assert.That(layer.IsSolid(coordinate.ToWorldCenter(settings)), Is.False);
            second.Release();
        }

        [Test]
        public void AddSupportsNegativeAndCrossChunkCoordinates()
        {
            VoxelWorldSettings settings = new VoxelWorldSettings();
            DynamicVoxelLayer layer = new DynamicVoxelLayer();
            VoxelCoordinate[] coordinates =
            {
                new VoxelCoordinate(-1, -1, -1),
                new VoxelCoordinate(16, 32, 16)
            };

            DynamicVoxelHandle handle = layer.Add(settings, coordinates);
            Assert.That(layer.IsSolid(coordinates[0].ToWorldCenter(settings)), Is.True);
            Assert.That(layer.IsSolid(coordinates[1].ToWorldCenter(settings)), Is.True);
            handle.Release();
            Assert.That(layer.IsSolid(coordinates[0].ToWorldCenter(settings)), Is.False);
            Assert.That(layer.IsSolid(coordinates[1].ToWorldCenter(settings)), Is.False);
        }

        [Test]
        public void DifferentGridSettingsUseIndependentGroupsAndWorldQueries()
        {
            VoxelWorldSettings coarseSettings = new VoxelWorldSettings();
            VoxelWorldSettings fineSettings = new VoxelWorldSettings(
                new Vector3(0.1f, 0.05f, 0.1f),
                new Vector3Int(16, 32, 16));
            DynamicVoxelLayer layer = new DynamicVoxelLayer();
            DynamicVoxelHandle coarseHandle = layer.Add(
                coarseSettings,
                new[] { new VoxelCoordinate(2, 0, 2) });
            DynamicVoxelHandle fineHandle = layer.Add(
                fineSettings,
                new[] { new VoxelCoordinate(20, 0, 20) });

            try
            {
                Assert.That(layer.IsSolid(new VoxelCoordinate(2, 0, 2).ToWorldCenter(coarseSettings)), Is.True);
                Assert.That(layer.IsSolid(new VoxelCoordinate(20, 0, 20).ToWorldCenter(fineSettings)), Is.True);

                DynamicVoxelHandle worldPositionHandle = layer.AddWorld(
                    fineSettings,
                    new[] { new VoxelCoordinate(21, 0, 20).ToWorldCenter(fineSettings) });
                try
                {
                    Assert.That(
                        layer.IsSolid(new VoxelCoordinate(21, 0, 20).ToWorldCenter(fineSettings)),
                        Is.True);
                }
                finally
                {
                    worldPositionHandle.Release();
                }

                GameObject worldObject = new GameObject("DynamicVoxelWorld");
                StaticVoxelAsset worldAsset = ScriptableObject.CreateInstance<StaticVoxelAsset>();
                VoxelWorldData worldData = worldObject.AddComponent<VoxelWorldData>();
                AssignStaticAsset(worldData, worldAsset);
                VoxelWorld world = new VoxelWorld(worldData);
                DynamicVoxelHandle worldHandle = world.DynamicLayer.Add(
                    fineSettings,
                    new[] { new VoxelCoordinate(20, 0, 20) });
                try
                {
                    Assert.That(
                        world.IsSolid(new VoxelCoordinate(20, 0, 20).ToWorldCenter(fineSettings)),
                        Is.True);
                }
                finally
                {
                    worldHandle.Release();
                    Object.DestroyImmediate(worldObject);
                    Object.DestroyImmediate(worldAsset);
                }
            }
            finally
            {
                coarseHandle.Release();
                fineHandle.Release();
            }
        }

        [Test]
        public void DynamicVoxelObjectFollowsEnableDisableLifecycle()
        {
            StaticVoxelAsset asset = ScriptableObject.CreateInstance<StaticVoxelAsset>();
            DynamicVoxelAsset dynamicAsset = ScriptableObject.CreateInstance<DynamicVoxelAsset>();
            GameObject mapObject = new GameObject("VoxelWorldData");
            GameObject dynamicObject = new GameObject("Dynamic");

            try
            {
                VoxelWorldData data = mapObject.AddComponent<VoxelWorldData>();
                AssignStaticAsset(data, asset);
                VoxelWorld world = new VoxelWorld(data);
                DynamicVoxelObject component = dynamicObject.AddComponent<DynamicVoxelObject>();
                component.SetAsset(dynamicAsset);
                VoxelCoordinate coordinate = new VoxelCoordinate(2, 3, 4);
                component.SetBakedVoxels(new[] { coordinate });
                component.Bind(world);

                VoxelWorldSettings settings = world.StaticLayer.Settings;
                Assert.That(world.IsSolid(coordinate.ToWorldCenter(settings)), Is.True);
                VoxelCapsule capsule = new VoxelCapsule(
                    coordinate.ToWorldCenter(settings),
                    0.1f,
                    0.2f);
                Assert.That(world.IsBlocked(capsule), Is.True);
                component.enabled = false;
                Assert.That(world.IsSolid(coordinate.ToWorldCenter(settings)), Is.False);
                Assert.That(world.IsFree(capsule), Is.True);
                component.enabled = true;
                Assert.That(world.IsSolid(coordinate.ToWorldCenter(settings)), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(dynamicObject);
                Object.DestroyImmediate(mapObject);
                Object.DestroyImmediate(dynamicAsset);
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void DynamicVoxelObjectReadsCurrentTransformWithoutRebinding()
        {
            StaticVoxelAsset asset = ScriptableObject.CreateInstance<StaticVoxelAsset>();
            DynamicVoxelAsset dynamicAsset = ScriptableObject.CreateInstance<DynamicVoxelAsset>();
            GameObject mapObject = new GameObject("VoxelWorldData");
            GameObject dynamicObject = new GameObject("Dynamic");

            try
            {
                VoxelWorldData data = mapObject.AddComponent<VoxelWorldData>();
                AssignStaticAsset(data, asset);
                VoxelWorld world = new VoxelWorld(data);

                DynamicVoxelObject component = dynamicObject.AddComponent<DynamicVoxelObject>();
                component.SetAsset(dynamicAsset);
                VoxelCoordinate coordinate = new VoxelCoordinate(0, 0, 0);
                component.SetBakedVoxels(new[] { coordinate });
                component.Bind(world);

                VoxelWorldSettings settings = dynamicAsset.Settings;
                Vector3 initialPosition = dynamicObject.transform.TransformPoint(coordinate.ToWorldCenter(settings));
                Assert.That(world.IsSolid(initialPosition), Is.True);

                dynamicObject.transform.position = new Vector3(10f, 0f, 0f);
                Vector3 movedPosition = dynamicObject.transform.TransformPoint(coordinate.ToWorldCenter(settings));
                Assert.That(world.IsSolid(initialPosition), Is.False);
                Assert.That(world.IsSolid(movedPosition), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(dynamicObject);
                Object.DestroyImmediate(mapObject);
                Object.DestroyImmediate(dynamicAsset);
                Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void CapsuleQueriesDetectStaticSupport()
        {
            StaticVoxelAsset asset = ScriptableObject.CreateInstance<StaticVoxelAsset>();
            GameObject mapObject = new GameObject("VoxelWorldData");

            try
            {
                VoxelWorldData data = mapObject.AddComponent<VoxelWorldData>();
                AssignStaticAsset(data, asset);
                VoxelWorld buildWorld = new VoxelWorld(data);
                buildWorld.SetVoxel(new VoxelCoordinate(0, 0, 0), VoxelData.Solid);
                asset.CaptureFromWorld(buildWorld);

                VoxelWorld world = new VoxelWorld(data);
                VoxelCapsule blockedCapsule = new VoxelCapsule(
                    new Vector3(0.25f, 0.5f, 0.25f),
                    0.2f,
                    1f);
                VoxelCapsule freeCapsule = new VoxelCapsule(
                    new Vector3(0.25f, 1.1f, 0.25f),
                    0.2f,
                    1f);
                VoxelCapsule standingCapsule = new VoxelCapsule(
                    new Vector3(0.25f, 0.6f, 0.25f),
                    0.2f,
                    1f);

                Assert.That(world.IsBlocked(blockedCapsule), Is.True);
                Assert.That(world.IsFree(freeCapsule), Is.True);
                Assert.That(world.IsGrounded(freeCapsule, 1f), Is.True);
                Assert.That(world.IsGrounded(standingCapsule, 0.05f), Is.True);
                Assert.That(world.FindGround(freeCapsule, 1f, out float distance), Is.True);
                Assert.That(distance, Is.EqualTo(0.5f).Within(0.02f));

                IVoxelShape box = new VoxelBox(
                    new Vector3(0.25f, 0.05f, 0.25f),
                    new Vector3(0.2f, 0.1f, 0.2f));
                IVoxelShape sphere = new VoxelSphere(
                    new Vector3(0.25f, 0.05f, 0.25f),
                    0.1f);
                Assert.That(world.IsBlocked(box), Is.True);
                Assert.That(world.IsBlocked(sphere), Is.True);

                IVoxelShape freeBox = new VoxelBox(
                    new Vector3(0.25f, 0.65f, 0.25f),
                    new Vector3(0.2f, 0.1f, 0.2f));
                IVoxelShape freeSphere = new VoxelSphere(
                    new Vector3(0.25f, 0.7f, 0.25f),
                    0.1f);
                Assert.That(world.IsGrounded(freeBox, 1f), Is.True);
                Assert.That(world.IsGrounded(freeSphere, 1f), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(mapObject);
                Object.DestroyImmediate(asset);
            }
        }

        private static void AssignStaticAsset(VoxelWorldData data, StaticVoxelAsset asset)
        {
            SerializedObject serializedData = new SerializedObject(data);
            serializedData.FindProperty("m_StaticAsset").objectReferenceValue = asset;
            serializedData.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
