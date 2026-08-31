using System;
using System.Collections.Generic;

namespace VoxelWorld.Runtime
{
    [Serializable]
    public sealed class StaticSpanRegion
    {
        [UnityEngine.SerializeField]
        private int m_RegionX;

        [UnityEngine.SerializeField]
        private int m_RegionZ;

        [UnityEngine.SerializeField]
        private List<StaticSpanArray> m_SpanArrays = new List<StaticSpanArray>();

        [UnityEngine.SerializeField]
        private List<StaticSpanColumn> m_Columns = new List<StaticSpanColumn>();

        public int RegionX => m_RegionX;
        public int RegionZ => m_RegionZ;
        public IReadOnlyList<StaticSpanArray> SpanArrays => m_SpanArrays;
        public IReadOnlyList<StaticSpanColumn> Columns => m_Columns;

        public StaticSpanRegion(
            int regionX,
            int regionZ,
            List<StaticSpanArray> spanArrays,
            List<StaticSpanColumn> columns)
        {
            m_RegionX = regionX;
            m_RegionZ = regionZ;
            m_SpanArrays = spanArrays ?? new List<StaticSpanArray>();
            m_Columns = columns ?? new List<StaticSpanColumn>();
        }

        private StaticSpanRegion()
        {
        }

        public IReadOnlyList<StaticSpan> GetSpans(StaticSpanColumn column)
        {
            if (column.SpanArrayIndex < 0 || column.SpanArrayIndex >= m_SpanArrays.Count)
            {
                return Array.Empty<StaticSpan>();
            }

            return m_SpanArrays[column.SpanArrayIndex].Spans;
        }
    }

    [Serializable]
    public sealed class StaticSpanArray
    {
        [UnityEngine.SerializeField]
        private List<StaticSpan> m_Spans = new List<StaticSpan>();

        public IReadOnlyList<StaticSpan> Spans => m_Spans;

        public StaticSpanArray(List<StaticSpan> spans)
        {
            m_Spans = spans ?? new List<StaticSpan>();
        }

        private StaticSpanArray()
        {
        }
    }

    [Serializable]
    public sealed class StaticSpanColumn
    {
        [UnityEngine.SerializeField]
        private int m_X;

        [UnityEngine.SerializeField]
        private int m_Z;

        [UnityEngine.SerializeField]
        private int m_SpanArrayIndex;

        public int X => m_X;
        public int Z => m_Z;
        public int SpanArrayIndex => m_SpanArrayIndex;

        public StaticSpanColumn(int x, int z, int spanArrayIndex)
        {
            m_X = x;
            m_Z = z;
            m_SpanArrayIndex = spanArrayIndex;
        }

        private StaticSpanColumn()
        {
        }
    }
}
