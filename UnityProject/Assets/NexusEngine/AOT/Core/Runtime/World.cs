using System;
using System.Collections.Generic;
using NexusEngine.Pooling;

namespace NexusEngine.Core
{
    public sealed class World : IDisposable
    {
        private readonly List<Singleton> m_Singletons = new();
        private readonly List<IUpdate> m_SingletonUpdates = new();
        private readonly List<Scene> m_Scenes = new();
        private readonly Queue<ObjectRef<Entity>> m_Updates = new();
        private bool m_Disposed;

        public static World Instance { get; private set; }

        private World() { }

        public static World Create()
        {
            if (Instance != null)
            {
                throw new InvalidOperationException("World already exists.");
            }

            Instance = new World();
            return Instance;
        }

        public T AddSingleton<T>() where T : Singleton<T>, new()
        {
            return Register<T>(value => (value as IAwake)?.Awake());
        }

        public T AddSingleton<T, A>(A arg) where T : Singleton<T>, IAwake<A>, new()
        {
            return Register<T>(value => value.Awake(arg));
        }

        private T Register<T>(Action<T> awake) where T : Singleton<T>, new()
        {
            if (m_Disposed) throw new ObjectDisposedException(nameof(World));
            if (Singleton<T>.Instance != null)
            {
                throw new InvalidOperationException($"Singleton {typeof(T).FullName} already exists.");
            }

            var singleton = new T();
            Singleton<T>.Register(singleton);
            m_Singletons.Add(singleton);
            if (singleton is IUpdate update)
            {
                m_SingletonUpdates.Add(update);
            }

            try
            {
                awake(singleton);
                return singleton;
            }
            catch
            {
                if (singleton is IUpdate failed) m_SingletonUpdates.Remove(failed);
                m_Singletons.Remove(singleton);
                singleton.Unregister();
                throw;
            }
        }

        public Scene CreateScene(string name)
        {
            if (m_Disposed) throw new ObjectDisposedException(nameof(World));
            var scene = ObjectPool.Instance.Fetch<Scene>();
            scene.AttachRoot();
            scene.Awake(name);
            m_Scenes.Add(scene);
            return scene;
        }

        internal void RemoveScene(Scene scene) => m_Scenes.Remove(scene);
        internal void RegisterUpdate(Entity entity) => m_Updates.Enqueue(entity);

        public void Update(float elapseSeconds, float realElapseSeconds)
        {
            for (int i = 0; i < m_SingletonUpdates.Count; ++i)
            {
                m_SingletonUpdates[i].Update(elapseSeconds, realElapseSeconds);
            }

            int remaining = m_Updates.Count;
            while (remaining-- > 0 && !m_Disposed)
            {
                var reference = m_Updates.Dequeue();
                if (reference.Value is not IUpdate update) continue;
                m_Updates.Enqueue(reference);
                update.Update(elapseSeconds, realElapseSeconds);
            }
        }

        public void Dispose()
        {
            if (m_Disposed) return;
            m_Disposed = true;
            m_SingletonUpdates.Clear();

            List<Exception> errors = null;
            while (m_Scenes.Count > 0)
            {
                try { m_Scenes[^1].Dispose(); }
                catch (Exception exception) { (errors ??= new()).Add(exception); }
            }
            m_Updates.Clear();

            for (int i = m_Singletons.Count - 1; i >= 0; --i)
            {
                var singleton = m_Singletons[i];
                try
                {
                    if (singleton is IDestroy destroy) destroy.OnDestroy();
                }
                catch (Exception exception)
                {
                    (errors ??= new List<Exception>()).Add(exception);
                }
                finally
                {
                    singleton.Unregister();
                }
            }

            m_Singletons.Clear();
            Instance = null;
            if (errors != null) throw new AggregateException(errors);
        }
    }
}
