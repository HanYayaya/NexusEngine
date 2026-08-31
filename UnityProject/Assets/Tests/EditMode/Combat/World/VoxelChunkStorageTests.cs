using NUnit.Framework;
using UnityEngine;
using VoxelWorld.Runtime;

namespace VoxelWorld.Runtime.Tests
{
    [TestFixture]
    public sealed class VoxelChunkStorageTests
    {
        private readonly VoxelWorldSettings m_Settings = new VoxelWorldSettings();

        [Test]
        public void NewChunkContainsExpectedVolumeAndIsEmpty()
        {
            VoxelChunk chunk = new VoxelChunk(new VoxelChunkCoordinate(0, 0, 0), m_Settings);

            Assert.That(chunk.Volume, Is.EqualTo(16 * 32 * 16));
            for (int z = 0; z < m_Settings.ChunkSize.z; z++)
            {
                for (int y = 0; y < m_Settings.ChunkSize.y; y++)
                {
                    for (int x = 0; x < m_Settings.ChunkSize.x; x++)
                    {
                        Assert.That(chunk.GetVoxel(new VoxelLocalCoordinate(x, y, z)), Is.EqualTo(VoxelData.Empty));
                    }
                }
            }
        }

        [Test]
        public void ChunkStoresAllLocalPositionsIndependently()
        {
            VoxelChunk chunk = new VoxelChunk(new VoxelChunkCoordinate(2, -1, 0), m_Settings);
            VoxelLocalCoordinate first = new VoxelLocalCoordinate(0, 0, 0);
            VoxelLocalCoordinate last = new VoxelLocalCoordinate(15, 31, 15);

            chunk.SetVoxel(first, VoxelData.Solid);
            chunk.SetVoxel(last, VoxelData.Solid);

            Assert.That(chunk.GetVoxel(first), Is.EqualTo(VoxelData.Solid));
            Assert.That(chunk.GetVoxel(last), Is.EqualTo(VoxelData.Solid));
            Assert.That(chunk.GetVoxel(new VoxelLocalCoordinate(1, 0, 0)), Is.EqualTo(VoxelData.Empty));
        }

        [Test]
        public void ChunkRejectsOutOfRangeLocalCoordinates()
        {
            VoxelChunk chunk = new VoxelChunk(new VoxelChunkCoordinate(0, 0, 0), m_Settings);
            VoxelLocalCoordinate invalid = new VoxelLocalCoordinate(16, 0, 0);
            VoxelData ignored;

            Assert.That(chunk.TryGetVoxel(invalid, out ignored), Is.False);
            Assert.That(chunk.TrySetVoxel(invalid, VoxelData.Solid), Is.False);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => chunk.GetVoxel(invalid));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => chunk.SetVoxel(invalid, VoxelData.Solid));
        }

        [Test]
        public void ChunksDoNotShareStorage()
        {
            VoxelChunk first = new VoxelChunk(new VoxelChunkCoordinate(0, 0, 0), m_Settings);
            VoxelChunk second = new VoxelChunk(new VoxelChunkCoordinate(1, 0, 0), m_Settings);

            first.SetVoxel(new VoxelLocalCoordinate(0, 0, 0), VoxelData.Solid);

            Assert.That(second.GetVoxel(new VoxelLocalCoordinate(0, 0, 0)), Is.EqualTo(VoxelData.Empty));
        }

        [Test]
        public void UnsupportedVoxelStateIsRejected()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new VoxelData((VoxelState)255));
        }
    }
}
