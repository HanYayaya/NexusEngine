using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace NexusEngine.UI
{
    public sealed class UIManager
    {
        private sealed class WindowEntry
        {
            public UIWindow Window;
            public bool Visible = true;
            public readonly UniTaskCompletionSource<UIWindow> Completion = new UniTaskCompletionSource<UIWindow>();
        }

        private readonly Transform m_Root;
        private readonly UIObjectPool m_Pool;
        private readonly Dictionary<Type, WindowEntry> m_Windows = new Dictionary<Type, WindowEntry>();
        private readonly List<WindowEntry> m_Order = new List<WindowEntry>();
        private readonly List<UIWindow> m_UpdateWindows = new List<UIWindow>();

        public UIManager(Transform root, UIObjectPool pool)
        {
            m_Root = root;
            m_Pool = pool;
        }

        public async UniTask<T> OpenAsync<T>() where T : UIWindow, new()
        {
            var type = typeof(T);
            if (m_Windows.TryGetValue(type, out var entry))
            {
                entry.Visible = true;
                m_Order.Remove(entry);
                m_Order.Add(entry);
                if (entry.Window != null)
                {
                    entry.Window.Refresh();
                    entry.Window.Visible = true;
                }

                SortWindows();
                return (T)await entry.Completion.Task;
            }

            entry = new WindowEntry();
            m_Windows.Add(type, entry);
            m_Order.Add(entry);
            LoadWindowAsync<T>(type, entry).Forget();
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
            foreach (var entry in m_Order)
            {
                if (entry.Window != null)
                {
                    m_UpdateWindows.Add(entry.Window);
                }
            }

            foreach (var window in m_UpdateWindows)
            {
                window.Update(deltaSeconds, unscaledDeltaSeconds);
            }

            m_Pool.Update(unscaledDeltaSeconds);
        }

        private async UniTask LoadWindowAsync<T>(Type type, WindowEntry entry) where T : UIWindow, new()
        {
            var window = await m_Pool.GetWindowAsync<T>(m_Root);
            if (!IsCurrentEntry(type, entry))
            {
                window.Close();
                return;
            }

            entry.Window = window;
            window.Visible = entry.Visible;
            SortWindows();
            entry.Completion.TrySetResult(window);
        }

        private bool IsCurrentEntry(Type type, WindowEntry entry)
        {
            return m_Windows.TryGetValue(type, out var current) && current == entry;
        }

        private void RemoveEntry(Type type, WindowEntry entry)
        {
            if (!IsCurrentEntry(type, entry)) return;

            m_Windows.Remove(type);
            m_Order.Remove(entry);
            SortWindows();
        }

        private void SortWindows()
        {
            for (int i = 0; i < m_Order.Count; i++)
            {
                if (m_Order[i].Window != null)
                {
                    m_Order[i].Window.SortingOrder = i;
                }
            }
        }
    }
}