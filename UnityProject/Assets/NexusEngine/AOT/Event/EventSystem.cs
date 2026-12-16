using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Cysharp.Threading.Tasks;
using NexusEngine.Core;

namespace NexusEngine
{
    /// <summary>主线程全局事件中心，按事件类型管理订阅，按注册顺序调用监听者。</summary>
    public sealed class EventSystem : Singleton<EventSystem>, IDestroy
    {
        private sealed class Listeners
        {
            public readonly List<Delegate> Handlers = new();
            public int DispatchDepth;
            public bool NeedsCleanup;
        }

        private readonly Dictionary<Type, Listeners> m_Listeners = new();
        private readonly HashSet<Assembly> m_RegisteredAssemblies = new();

        /// <summary>每个程序集只扫描一次，静态处理器与动态订阅共用同一张监听表。</summary>
        public void Register(params Assembly[] assemblies)
        {
            foreach (var assembly in assemblies)
            {
                if (!m_RegisteredAssemblies.Add(assembly)) continue;

                foreach (var type in assembly.GetTypes())
                {
                    if (!type.IsDefined(typeof(EventAttribute), false)) continue;
                    if (type.IsAbstract || type.ContainsGenericParameters || !typeof(IEvent).IsAssignableFrom(type))
                    {
                        throw new InvalidOperationException($"[Event] 处理器 {type.FullName} 必须是可实例化的 IEvent 类型。");
                    }

                    var handler = (IEvent)Activator.CreateInstance(type);
                    handler.Register();
                }
            }
        }

        public bool Subscribe<T>(Action<T> handler) where T : struct => Add(typeof(T), handler);
        public bool Subscribe<T>(Func<T, UniTask> handler) where T : struct => Add(typeof(T), handler);

        public void Unsubscribe<T>(Action<T> handler) where T : struct => Remove(typeof(T), handler);
        public void Unsubscribe<T>(Func<T, UniTask> handler) where T : struct => Remove(typeof(T), handler);

        private bool Add(Type type, Delegate handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));

            if (!m_Listeners.TryGetValue(type, out var listeners))
            {
                listeners = new Listeners();
                m_Listeners.Add(type, listeners);
            }

            if (listeners.Handlers.Contains(handler)) return false;
            listeners.Handlers.Add(handler);
            return true;
        }

        internal void Remove(Type type, Delegate handler)
        {
            if (!m_Listeners.TryGetValue(type, out var listeners)) return;
            var handlers = listeners.Handlers;
            if (listeners.DispatchDepth == 0)
            {
                handlers.Remove(handler);
                if (handlers.Count == 0) m_Listeners.Remove(type);
                return;
            }

            // 派发中立即停用，等最外层派发完成后再移动列表元素。
            int index = handlers.IndexOf(handler);
            if (index < 0) return;
            handlers[index] = null;
            listeners.NeedsCleanup = true;
        }

        /// <summary>调用同步监听者并启动异步监听者，不等待异步操作完成。</summary>
        public void Publish<T>(T args) where T : struct => Dispatch(args, false);

        /// <summary>先启动所有监听者，待本轮全部结束后再向调用方传递异常。</summary>
        public async UniTask PublishAsync<T>(T args) where T : struct
        {
            var tasks = Dispatch(args, true);
            if (tasks == null) return;

            Exception firstError = null;
            foreach (var task in tasks)
            {
                try { await task; }
                catch (Exception error)
                {
                    if (firstError == null) firstError = error;
                    else Log.Exception(error);
                }
            }
            if (firstError != null) ExceptionDispatchInfo.Capture(firstError).Throw();
        }

        private List<UniTask> Dispatch<T>(T args, bool wait) where T : struct
        {
            if (!m_Listeners.TryGetValue(typeof(T), out var listeners)) return null;

            List<UniTask> tasks = null;
            var handlers = listeners.Handlers;
            listeners.DispatchDepth++;
            // 固定本轮上限，回调中新注册的监听者从下次派发开始生效。
            int count = handlers.Count;
            for (int i = 0; i < count && i < handlers.Count; i++)
            {
                UniTask task;
                try
                {
                    if (handlers[i] is Action<T> sync)
                    {
                        sync(args);
                        continue;
                    }
                    if (handlers[i] is not Func<T, UniTask> asyncHandler) continue;
                    task = asyncHandler(args);
                }
                catch (Exception error)
                {
                    task = UniTask.FromException(error);
                }

                if (wait) (tasks ??= new List<UniTask>()).Add(task);
                else task.Forget();
            }

            if (--listeners.DispatchDepth == 0 && listeners.NeedsCleanup)
            {
                handlers.RemoveAll(handler => handler == null);
                listeners.NeedsCleanup = false;
                if (handlers.Count == 0) m_Listeners.Remove(typeof(T));
            }
            return tasks;
        }

        /// <summary>清空全部订阅，已启动的异步处理器继续执行。</summary>
        void IDestroy.OnDestroy()
        {
            // 正在派发的旧列表停止遍历，也不能在收尾时移除重新注册的同类型监听。
            foreach (var listeners in m_Listeners.Values)
            {
                listeners.Handlers.Clear();
                listeners.NeedsCleanup = false;
            }
            m_Listeners.Clear();
            m_RegisteredAssemblies.Clear();
        }
    }
}
