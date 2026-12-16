using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

namespace NexusEngine
{
    /// <summary>记录本组成功注册的监听，随宿主生命周期统一退订。</summary>
    public sealed class EventGroup
    {
        private readonly List<(Type Type, Delegate Handler)> m_Handlers = new();

        public void Subscribe<T>(Action<T> handler) where T : struct
        {
            if (EventSystem.Instance.Subscribe(handler)) m_Handlers.Add((typeof(T), handler));
        }

        public void Subscribe<T>(Func<T, UniTask> handler) where T : struct
        {
            if (EventSystem.Instance.Subscribe(handler)) m_Handlers.Add((typeof(T), handler));
        }

        public void Clear()
        {
            foreach (var (type, handler) in m_Handlers)
            {
                EventSystem.Instance.Remove(type, handler);
            }
            m_Handlers.Clear();
        }
    }
}
