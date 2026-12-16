using Cysharp.Threading.Tasks;
using NexusEngine.Core;
using NexusEngine.Launch;
using NexusEngine.Pooling;
using NexusEngine.Resource;
using UnityEngine;

namespace NexusEngine
{
    public class Entry : MonoBehaviour
    {
        private World m_World;

#if UNITY_EDITOR
        // 编辑模式下 Inspector 也需要输出日志。进入 Play Mode 时沿用同一份注册。
        [UnityEditor.InitializeOnLoadMethod]
#endif
        private static void RegisterConsoleWriter()
        {
            Log.AddWriter(new UnityLogWriter());
        }
        
        public void Awake()
        {
            m_World = World.Create();
            DontDestroyOnLoad(gameObject);
#if !UNITY_EDITOR
            RegisterConsoleWriter();
#endif
            UniTaskScheduler.UnobservedTaskException += Log.Exception;

            TimeInfo.SampleFrame();
            m_World.AddSingleton<EventSystem>();
            m_World.AddSingleton<ResourceSystem>();
            m_World.AddSingleton<ObjectPool>();

            var root = m_World.CreateScene("Root");

            root.AddComponent<CoroutineLockComponent>();
            root.AddComponent<LaunchComponent>();
        }
    
        public void Update()
        {
            if (m_World == null) return;

            TimeInfo.SampleFrame();
            m_World.Update(TimeInfo.DeltaTime, TimeInfo.UnscaledDeltaTime);
        }
    
        public void OnDestroy()
        {
            if (m_World == null) return;

            try
            {
                m_World.Dispose();
            }
            finally
            {
                UniTaskScheduler.UnobservedTaskException -= Log.Exception;
                Log.Clear();
#if UNITY_EDITOR
                RegisterConsoleWriter();
#endif
                m_World = null;
            }
        }
    }
}
