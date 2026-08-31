using System;

namespace VoxelWorld.Runtime
{
    [Serializable]
    public struct StaticSpan
    {
        public int MinY;
        public int MaxY;
        public long CustomData;

        public StaticSpan(int minY, int maxY, long customData = 0L)
        {
            if (maxY <= minY)
            {
                throw new ArgumentException("Span must satisfy minY < maxY.", nameof(maxY));
            }

            MinY = minY;
            MaxY = maxY;
            CustomData = customData;
        }

        public bool Contains(int y)
        {
            return y >= MinY && y < MaxY;
        }
    }
}
