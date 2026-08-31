using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using VoxelWorld.Runtime;

namespace VoxelWorld.Runtime.Tests
{
    [TestFixture]
    public sealed class VoxelWorldWriteTests
    {
        private readonly VoxelWorldSettings m_Settings = new VoxelWorldSettings();
        private GameObject m_DataObject;
        private StaticVoxelAsset m_Asset;

        [SetUp]
        public void SetUp()
        {
            m_DataObject = new GameObject("VoxelWorldWriteTestData");
            m_Asset = ScriptableObject.CreateInstance<StaticVoxelAsset>();
            VoxelWorldData data = m_DataObject.AddComponent<VoxelWorldData>();
            SerializedObject serializedData = new SerializedObject(data);
            serializedData.FindProperty("m_StaticAsset").objectReferenceValue = m_Asset;
            serializedData.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_DataObject);
            Object.DestroyImmediate(m_Asset);
        }

        private VoxelWorld CreateWorld()
        {
            return new VoxelWorld(m_DataObject.GetComponent<VoxelWorldData>());
        }

        [Test]
        public void ReadingUnloadedVoxelReturnsEmptyWithoutCreatingChunk()
        {
            VoxelWorld world = CreateWorld();

            Assert.That(world.GetVoxel(new VoxelCoordinate(-1, 0, 0).ToWorldCenter(m_Settings)), Is.EqualTo(VoxelData.Empty));
            Assert.That(world.IsSolid(new VoxelCoordinate(-1, 0, 0).ToWorldCenter(m_Settings)), Is.False);
        }

        [Test]
        public void SolidWriteCreatesChunkAndEmptyWriteDoesNot()
        {
            VoxelWorld world = CreateWorld();
            VoxelCoordinate coordinate = new VoxelCoordinate(-1, 0, 0);

            world.SetVoxel(coordinate, VoxelData.Empty);
            world.SetVoxel(coordinate, VoxelData.Solid);
            Assert.That(world.GetVoxel(coordinate.ToWorldCenter(m_Settings)), Is.EqualTo(VoxelData.Solid));

            world.SetVoxel(coordinate, VoxelData.Empty);
            Assert.That(world.GetVoxel(coordinate.ToWorldCenter(m_Settings)), Is.EqualTo(VoxelData.Empty));
        }

        [Test]
        public void FillBoxUsesExclusiveMaximumAndCrossesChunks()
        {
            VoxelWorld world = CreateWorld();
            VoxelWorldBounds bounds = new VoxelWorldBounds(
                new VoxelCoordinate(15, 0, 0),
                new VoxelCoordinate(17, 1, 1));

            world.FillBox(bounds, VoxelData.Solid);

            Assert.That(world.IsSolid(new VoxelCoordinate(15, 0, 0).ToWorldCenter(m_Settings)), Is.True);
            Assert.That(world.IsSolid(new VoxelCoordinate(16, 0, 0).ToWorldCenter(m_Settings)), Is.True);
            Assert.That(world.IsSolid(new VoxelCoordinate(17, 0, 0).ToWorldCenter(m_Settings)), Is.False);
            Assert.That(world.IsSolid(new VoxelCoordinate(15, 1, 0).ToWorldCenter(m_Settings)), Is.False);
        }

        [Test]
        public void ClearBoxDoesNotCreateMissingChunksOrTouchOutsideData()
        {
            VoxelWorld world = CreateWorld();
            world.SetVoxel(new VoxelCoordinate(0, 0, 0), VoxelData.Solid);
            world.SetVoxel(new VoxelCoordinate(16, 0, 0), VoxelData.Solid);

            world.ClearBox(new VoxelWorldBounds(
                new VoxelCoordinate(0, 0, 0),
                new VoxelCoordinate(1, 1, 1)));

            Assert.That(world.IsSolid(new VoxelCoordinate(0, 0, 0).ToWorldCenter(m_Settings)), Is.False);
            Assert.That(world.IsSolid(new VoxelCoordinate(16, 0, 0).ToWorldCenter(m_Settings)), Is.True);

            world.ClearBox(new VoxelWorldBounds(
                new VoxelCoordinate(32, 0, 0),
                new VoxelCoordinate(33, 1, 1)));
        }

        [Test]
        public void SetColumnUsesInclusiveExclusiveYRange()
        {
            VoxelWorld world = CreateWorld();

            world.SetColumn(-1, 2, -2, 2, VoxelData.Solid);

            Assert.That(world.IsSolid(new VoxelCoordinate(-1, -2, 2).ToWorldCenter(m_Settings)), Is.True);
            Assert.That(world.IsSolid(new VoxelCoordinate(-1, 1, 2).ToWorldCenter(m_Settings)), Is.True);
            Assert.That(world.IsSolid(new VoxelCoordinate(-1, 2, 2).ToWorldCenter(m_Settings)), Is.False);
            Assert.That(world.IsSolid(new VoxelCoordinate(-1, -3, 2).ToWorldCenter(m_Settings)), Is.False);
        }

        [Test]
        public void SetLayerUsesInclusiveExclusivePlaneRange()
        {
            VoxelWorld world = CreateWorld();

            world.SetLayer(3, -1, -1, 1, 1, VoxelData.Solid);

            Assert.That(world.IsSolid(new VoxelCoordinate(-1, 3, -1).ToWorldCenter(m_Settings)), Is.True);
            Assert.That(world.IsSolid(new VoxelCoordinate(0, 3, 0).ToWorldCenter(m_Settings)), Is.True);
            Assert.That(world.IsSolid(new VoxelCoordinate(1, 3, 0).ToWorldCenter(m_Settings)), Is.False);
            Assert.That(world.IsSolid(new VoxelCoordinate(0, 2, 0).ToWorldCenter(m_Settings)), Is.False);
        }

        [Test]
        public void InvalidColumnAndLayerRangesAreRejected()
        {
            VoxelWorld world = CreateWorld();

            Assert.Throws<System.ArgumentException>(() => world.SetColumn(0, 0, 1, 1, VoxelData.Solid));
            Assert.Throws<System.ArgumentException>(() => world.SetColumn(0, 0, 2, 1, VoxelData.Solid));
            Assert.Throws<System.ArgumentException>(() => world.SetLayer(0, 1, 0, 1, 1, VoxelData.Solid));
            Assert.Throws<System.ArgumentException>(() => world.SetLayer(0, 0, 1, 1, 1, VoxelData.Solid));
        }
    }
}
