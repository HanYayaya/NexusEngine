using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using NexusEngine.World;

namespace NexusEngine
{
    /// <summary>在同一实体内按类型等待下一次通知。仅在主线程使用，不缓存历史通知。</summary>
    public sealed class ObjectWaitComponent : Entity, IAwake, IDestroy
    {
        private Dictionary<Type, ICancelPromise> m_Waiters;

        public void Awake()
        {
            m_Waiters ??= new();
        }

        /// <summary>同一轮等待同一类型的调用共享一个完成源。</summary>
        public UniTask<T> Wait<T>() where T : struct
        {
            if (IsDisposed) return UniTask.FromCanceled<T>();

            if (!m_Waiters.TryGetValue(typeof(T), out var source))
            {
                source = new UniTaskCompletionSource<T>();
                m_Waiters.Add(typeof(T), source);
            }

            return ((UniTaskCompletionSource<T>)source).Task;
        }

        /// <summary>通知当前所有等待者。没有等待者时忽略本次通知。</summary>
        public void Notify<T>(T result = default) where T : struct
        {
            // 先移除再唤醒，确保回调中再次 Wait 会等待下一轮通知。
            if (IsDisposed || !m_Waiters.Remove(typeof(T), out var source)) return;

            ((UniTaskCompletionSource<T>)source).TrySetResult(result);
        }

        public void OnDestroy()
        {
            foreach (var source in m_Waiters.Values)
            {
                source.TrySetCanceled();
            }
            m_Waiters.Clear();
        }
    }
}
