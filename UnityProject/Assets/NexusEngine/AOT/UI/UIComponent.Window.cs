using System;
using System.Collections.Generic;
using System.Reflection;
using NexusEngine.Pooling;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace NexusEngine.UI
{
    public sealed partial class UIComponent
    {
        private static class WindowSettings<T> where T : UIWindow
        {
            internal static readonly WindowAttribute Value = typeof(T).GetCustomAttribute<WindowAttribute>(false);
        }

        private sealed class WindowEntry
        {
            public UILayer Layer;
            public int SortingOrder;
            public UIWindow Window;
            public bool Visible = true;
            public readonly UniTaskCompletionSource<UIWindow> Completion = new UniTaskCompletionSource<UIWindow>();
        }

        private readonly Dictionary<Type, WindowEntry> m_Windows = new();
        private readonly List<ObjectRef<UIWindow>> m_UpdateWindows = new();

        public async UniTask<T> OpenAsync<T>() where T : UIWindow, new()
        {
            if (IsDisposed) throw new ObjectDisposedException(nameof(UIComponent));
            var type = typeof(T);
            if (m_Windows.TryGetValue(type, out var entry))
            {
                entry.Visible = true;
                MoveToTop(entry);
                if (entry.Window != null)
                {
                    entry.Window.Refresh();
                    entry.Window.Visible = true;
                }

                return (T)await entry.Completion.Task;
            }

            var settings = WindowSettings<T>.Value;
            if (settings == null)
            {
                throw new InvalidOperationException($"窗口 {type.Name} 需要通过 Window 特性声明资源地址。");
            }

            if (settings.Layer == UILayer.Pool)
            {
                throw new InvalidOperationException($"窗口 {type.Name} 不能使用保留层 UILayer.Pool。");
            }

            entry = new WindowEntry { Layer = settings.Layer };

            MoveToTop(entry);

            m_Windows.Add(type, entry);

            LoadWindowAsync<T>(entry, settings).Forget();

            return (T)await entry.Completion.Task;
        }

        public void Hide<T>() where T : UIWindow
        {
            if (m_Windows.TryGetValue(typeof(T), out var entry))
            {
                entry.Visible = false;
                if (entry.Window != null)
                {
                    entry.Window.Visible = false;
                }
            }
        }

        public void Close<T>() where T : UIWindow
        {
            var type = typeof(T);
            if (!m_Windows.TryGetValue(type, out var entry)) return;

            RemoveEntry(type, entry);
            entry.Completion.TrySetCanceled();
            entry.Window?.Close();
        }

        public void Update(float deltaSeconds, float unscaledDeltaSeconds)
        {
            m_UpdateWindows.Clear();
            foreach (var entries in m_LayerWindows)
            {
                foreach (var entry in entries)
                {
                    if (entry.Window != null)
                    {
                        m_UpdateWindows.Add(entry.Window);
                    }
                }
            }

            for (int i = 0; i < m_UpdateWindows.Count; i++)
            {
                m_UpdateWindows[i].Value?.Update(deltaSeconds, unscaledDeltaSeconds);
            }
        }

        private async UniTask LoadWindowAsync<T>(WindowEntry entry, WindowAttribute settings) where T : UIWindow, new()
        {
            var type = typeof(T);
            try
            {
                var parent = m_Layers[(int)settings.Layer];

                var window = await CreateAsync<T>(settings.Location, settings.Source);

                if (!IsCurrentEntry(type, entry))
                {
                    window.Close();
                    return;
                }

                entry.Window = window;
                window.SortingOrder = entry.SortingOrder;

                window.Open(parent, null);
                if (!IsCurrentEntry(type, entry)) return;
                window.Visible = entry.Visible;

                entry.Completion.TrySetResult(window);
            }
            catch (OperationCanceledException exception)
            {
                RemoveEntry(type, entry);
                entry.Completion.TrySetCanceled(exception.CancellationToken);
            }
            catch (Exception exception)
            {
                RemoveEntry(type, entry);
                entry.Completion.TrySetException(exception);
            }
        }

        private bool IsCurrentEntry(Type type, WindowEntry entry)
        {
            return m_Windows.TryGetValue(type, out var current) && current == entry;
        }

        private void RemoveEntry(Type type, WindowEntry entry)
        {
            if (!IsCurrentEntry(type, entry)) return;

            m_Windows.Remove(type);
            m_LayerWindows[(int)entry.Layer].Remove(entry);
        }

        private void CloseWindows()
        {
            if (m_LayerWindows == null) return;
            var entries = new List<WindowEntry>(m_Windows.Values);
            m_Windows.Clear();
            foreach (var layer in m_LayerWindows)
            {
                layer.Clear();
            }

            m_UpdateWindows.Clear();

            foreach (var entry in entries)
            {
                entry.Completion.TrySetCanceled();
                entry.Window?.Close();
            }

            m_LayerWindows = null;
        }
    }
}
