using NUnit.Framework;
using UnityEngine;
using VoxelWorld.Runtime;

namespace VoxelWorld.Runtime.Tests
{
    [TestFixture]
    public sealed class VoxelCoordinateTests
    {
        private readonly VoxelWorldSettings m_Settings = new VoxelWorldSettings();

        [Test]
        public void DefaultSettingsUseDocumentedValues()
        {
            Assert.That(m_Settings.VoxelSize, Is.EqualTo(new Vector3(0.5f, 0.1f, 0.5f)));
            Assert.That(m_Settings.ChunkSize, Is.EqualTo(new Vector3Int(16, 32, 16)));
            Assert.That(m_Settings.ChunkWorldSize, Is.EqualTo(new Vector3(8f, 3.2f, 8f)));
            Assert.That(m_Settings.WorldOrigin, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void WorldToVoxelUsesFloorForNegativeCoordinates()
        {
            Assert.That(m_Settings.WorldToVoxel(new Vector3(-0.01f, 0f, 0f)), Is.EqualTo(new VoxelCoordinate(-1, 0, 0)));
            Assert.That(m_Settings.WorldToVoxel(new Vector3(-8.01f, 0f, 0f)), Is.EqualTo(new VoxelCoordinate(-17, 0, 0)));
            Assert.That(m_Settings.WorldToVoxel(new Vector3(0.5f, 0f, 0f)), Is.EqualTo(new VoxelCoordinate(1, 0, 0)));
        }

        [Test]
        public void VoxelCoordinateSplitsAcrossChunkBoundary()
        {
            VoxelCoordinate positive = new VoxelCoordinate(16, 0, 0);
            VoxelCoordinate negative = new VoxelCoordinate(-1, 0, 0);

            Assert.That(positive.ToChunkCoordinate(m_Settings), Is.EqualTo(new VoxelChunkCoordinate(1, 0, 0)));
            Assert.That(positive.ToLocalCoordinate(m_Settings), Is.EqualTo(new VoxelLocalCoordinate(0, 0, 0)));
            Assert.That(negative.ToChunkCoordinate(m_Settings), Is.EqualTo(new VoxelChunkCoordinate(-1, 0, 0)));
            Assert.That(negative.ToLocalCoordinate(m_Settings), Is.EqualTo(new VoxelLocalCoordinate(15, 0, 0)));
        }

        [Test]
        public void AnisotropicChunkDimensionsUseIndependentAxisBoundaries()
        {
            VoxelCoordinate coordinate = new VoxelCoordinate(15, 32, -17);

            Assert.That(coordinate.ToChunkCoordinate(m_Settings), Is.EqualTo(new VoxelChunkCoordinate(0, 1, -2)));
            Assert.That(coordinate.ToLocalCoordinate(m_Settings), Is.EqualTo(new VoxelLocalCoordinate(15, 0, 15)));
        }

        [Test]
        public void VoxelCenterRoundTripPreservesCoordinate()
        {
            VoxelCoordinate coordinate = new VoxelCoordinate(-17, 3, 21);

            Vector3 center = coordinate.ToWorldCenter(m_Settings);
            Assert.That(m_Settings.WorldToVoxel(center), Is.EqualTo(coordinate));
        }

        [Test]
        public void LocalCoordinateValidityChecksAllAxes()
        {
            Assert.That(new VoxelLocalCoordinate(0, 0, 0).IsValid(new Vector3Int(16, 32, 16)), Is.True);
            Assert.That(new VoxelLocalCoordinate(15, 31, 15).IsValid(new Vector3Int(16, 32, 16)), Is.True);
            Assert.That(new VoxelLocalCoordinate(16, 0, 0).IsValid(new Vector3Int(16, 32, 16)), Is.False);
            Assert.That(new VoxelLocalCoordinate(-1, 0, 0).IsValid(new Vector3Int(16, 32, 16)), Is.False);
        }

        [Test]
        public void ChunkBoundsMatchConfiguredWorldSize()
        {
            Bounds bounds = new VoxelChunkCoordinate(-1, 0, 2).ToWorldBounds(m_Settings);

            Assert.That(bounds.min, Is.EqualTo(new Vector3(-8f, 0f, 16f)));
            Assert.That(bounds.max, Is.EqualTo(new Vector3(0f, 3.2f, 24f)));
        }

        [Test]
        public void WorldBoundsUseInclusiveExclusiveCoordinates()
        {
            VoxelWorldBounds bounds = new VoxelWorldBounds(
                new VoxelCoordinate(-2, 0, -2),
                new VoxelCoordinate(2, 4, 3));

            Assert.That(bounds.Contains(new VoxelCoordinate(-2, 0, -2)), Is.True);
            Assert.That(bounds.Contains(new VoxelCoordinate(1, 3, 2)), Is.True);
            Assert.That(bounds.Contains(new VoxelCoordinate(2, 0, 0)), Is.False);
            Assert.That(bounds.Contains(new VoxelCoordinate(0, 4, 0)), Is.False);
        }

        [Test]
        public void InvalidSettingsAreRejected()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new VoxelWorldSettings(new Vector3(0f, 0.1f, 0.5f), new Vector3Int(16, 32, 16)));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new VoxelWorldSettings(new Vector3(-1f, 0.1f, 0.5f), new Vector3Int(16, 32, 16)));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new VoxelWorldSettings(new Vector3(0.5f, 0.1f, 0.5f), new Vector3Int(16, 0, 16)));
        }
    }
}
