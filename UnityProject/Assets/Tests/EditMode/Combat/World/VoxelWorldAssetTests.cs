using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VoxelWorld.Runtime;

namespace VoxelWorld.Runtime.Tests
{
    [TestFixture]
    public sealed class StaticVoxelAssetTests
    {
        [Test]
        public void CaptureAndReloadPreservesSolidVoxelsAndOmitsEmptyColumns()
        {
            VoxelWorldSettings settings = new VoxelWorldSettings();
            GameObject sourceObject = new GameObject("VoxelWorldSource");
            StaticVoxelAsset sourceAsset = ScriptableObject.CreateInstance<StaticVoxelAsset>();
            VoxelWorldData sourceData = sourceObject.AddComponent<VoxelWorldData>();
            AssignStaticAsset(sourceData, sourceAsset);
            VoxelWorld world = new VoxelWorld(sourceData);
            world.SetVoxel(new VoxelCoordinate(0, 0, 0), VoxelData.Solid);
            world.SetVoxel(new VoxelCoordinate(1, 0, 0), VoxelData.Solid);
            StaticVoxelAsset asset = ScriptableObject.CreateInstance<StaticVoxelAsset>();

            try
            {
                asset.CaptureFromWorld(world);

                Assert.That(asset.StaticRegions.Count, Is.EqualTo(1));
                Assert.That(asset.StaticRegions[0].SpanArrays.Count, Is.EqualTo(1));
                GameObject reloadObject = new GameObject("VoxelWorldReload");
                VoxelWorldData reloadData = reloadObject.AddComponent<VoxelWorldData>();
                AssignStaticAsset(reloadData, asset);
                VoxelWorld reloaded = new VoxelWorld(reloadData);
                Assert.That(reloaded.IsSolid(new VoxelCoordinate(0, 0, 0).ToWorldCenter(settings)), Is.True);
                Assert.That(reloaded.IsSolid(new VoxelCoordinate(1, 0, 0).ToWorldCenter(settings)), Is.True);
                Object.DestroyImmediate(reloadObject);
            }
            finally
            {
                Object.DestroyImmediate(asset);
                Object.DestroyImmediate(sourceObject);
                Object.DestroyImmediate(sourceAsset);
            }
        }

        [Test]
        public void MapUsesTransformToPlaceAssetInWorldSpace()
        {
            StaticVoxelAsset asset = ScriptableObject.CreateInstance<StaticVoxelAsset>();
            GameObject gameObject = new GameObject("VoxelWorldDataTest");

            try
            {
                StaticVoxelAsset sourceAsset = ScriptableObject.CreateInstance<StaticVoxelAsset>();
                VoxelWorldData sourceData = new GameObject("VoxelWorldSource").AddComponent<VoxelWorldData>();
                AssignStaticAsset(sourceData, sourceAsset);
                VoxelWorld source = new VoxelWorld(sourceData);
                source.SetVoxel(new VoxelCoordinate(0, 0, 0), VoxelData.Solid);
                asset.CaptureFromWorld(source);

                gameObject.transform.position = new Vector3(10f, 2f, -3f);
                VoxelWorldData data = gameObject.AddComponent<VoxelWorldData>();
                AssignStaticAsset(data, asset);
                VoxelWorld world = new VoxelWorld(data);

                VoxelWorldSettings settings = world.StaticLayer.Settings;
                Vector3 worldCenter = gameObject.transform.TransformPoint(new VoxelCoordinate(0, 0, 0).ToWorldCenter(settings));
                Assert.That(worldCenter, Is.EqualTo(new Vector3(10.25f, 2.05f, -2.75f)));
                Assert.That(settings.WorldToVoxel(gameObject.transform.InverseTransformPoint(worldCenter)), Is.EqualTo(new VoxelCoordinate(0, 0, 0)));
                Assert.That(world.IsSolid(worldCenter), Is.True);
                Object.DestroyImmediate(sourceData.gameObject);
                Object.DestroyImmediate(sourceAsset);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
                Object.DestroyImmediate(asset);
            }
        }

        private static void AssignStaticAsset(VoxelWorldData data, StaticVoxelAsset asset)
        {
            SerializedObject serializedData = new SerializedObject(data);
            serializedData.FindProperty("m_StaticAsset").objectReferenceValue = asset;
            serializedData.ApplyModifiedPropertiesWithoutUndo();
        }

        [Test]
        public void EmptyDataCreatesAnEmptyWorld()
        {
            GameObject gameObject = new GameObject("EmptyVoxelWorldDataTest");
            try
            {
                VoxelWorldData data = gameObject.AddComponent<VoxelWorldData>();
                VoxelWorld world = new VoxelWorld(data);

                Assert.That(world.IsSolid(Vector3.zero), Is.False);
                Assert.That(world.GetVoxel(Vector3.zero), Is.EqualTo(VoxelData.Empty));
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }
    }
}
