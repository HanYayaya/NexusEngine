namespace VoxelWorld.Runtime
{
    internal sealed class DynamicVoxelEntry
    {
        public readonly VoxelCoordinate Coordinate;
        public readonly DynamicVoxelChunk Chunk;
        public readonly int LocalIndex;
        public bool IsActive;

        public DynamicVoxelEntry(VoxelCoordinate coordinate, DynamicVoxelChunk chunk, int localIndex)
        {
            Coordinate = coordinate;
            Chunk = chunk;
            LocalIndex = localIndex;
            IsActive = true;
        }
    }
}
