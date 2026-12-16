using System;
using System.Collections.Generic;
using UnityEngine;

namespace NexusEngine.UI
{
    public sealed partial class UIComponent
    {
        private const int LayerOrderSpan = 200;
        private const int WindowOrderSpan = 20;
        private const int MaxWindowsPerLayer = LayerOrderSpan / WindowOrderSpan;

        private Transform[] m_Layers;
        private List<WindowEntry>[] m_LayerWindows;

        private void InitializeLayers(Transform[] layers)
        {
            m_Layers = layers;
            m_LayerWindows = new List<WindowEntry>[layers.Length];
            for (int i = 0; i < m_LayerWindows.Length; i++)
            {
                m_LayerWindows[i] = new List<WindowEntry>();
            }
        }

        private void MoveToTop(WindowEntry entry)
        {
            var entries = m_LayerWindows[(int)entry.Layer];
            int index = entries.IndexOf(entry);
            if (index >= 0 && index == entries.Count - 1) return;

            if (index < 0 && entries.Count >= MaxWindowsPerLayer)
            {
                throw new InvalidOperationException($"UI 层 {entry.Layer} 最多容纳 {MaxWindowsPerLayer} 个窗口。");
            }

            if (index >= 0)
            {
                entries.RemoveAt(index);
            }

            int baseOrder = (int)entry.Layer * LayerOrderSpan;
            int nextOrder = entries.Count == 0 ? baseOrder : entries[^1].SortingOrder + WindowOrderSpan;

            if (nextOrder >= baseOrder + LayerOrderSpan)
            {
                CompactLayer(entry.Layer);
                nextOrder = baseOrder + entries.Count * WindowOrderSpan;
            }

            entries.Add(entry);
            
            SetSortingOrder(entry, nextOrder);
        }

        private void CompactLayer(UILayer layer)
        {
            var entries = m_LayerWindows[(int)layer];
            int baseOrder = (int)layer * LayerOrderSpan;
            for (int i = 0; i < entries.Count; i++)
            {
                SetSortingOrder(entries[i], baseOrder + i * WindowOrderSpan);
            }
        }

        private static void SetSortingOrder(WindowEntry entry, int order)
        {
            entry.SortingOrder = order;
            if (entry.Window != null)
            {
                entry.Window.SortingOrder = order;
            }
        }
    }
}
