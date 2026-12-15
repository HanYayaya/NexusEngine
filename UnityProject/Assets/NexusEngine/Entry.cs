using Cysharp.Threading.Tasks;
using NexusEngine.Launch;
using NexusEngine.Resource;
using NexusEngine.World;
using UnityEngine;

namespace NexusEngine
{
    public class Entry : MonoBehaviour
    {
        private static Entry s_Instance;
        private Scene m_Root { get; set; }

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
            if (s_Instance != null && s_Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_Instance = this;
            DontDestroyOnLoad(gameObject);
#if !UNITY_EDITOR
            RegisterConsoleWriter();
#endif
            UniTaskScheduler.UnobservedTaskException += Log.Exception;

            TimeInfo.SampleFrame();
            m_Root = Scene.CreateRoot("Root");

            m_Root.AddComponent<CoroutineLockComponent>();
            m_Root.AddComponent<LaunchComponent>();
        }
    
        public void Update()
        {
            if (m_Root == null)
                return;

            TimeInfo.SampleFrame();
            m_Root.Update(TimeInfo.DeltaTime, TimeInfo.UnscaledDeltaTime);
        }
    
        public void OnDestroy()
        {
            if (s_Instance != this)
                return;

            try
            {
                m_Root?.Dispose();
            }
            finally
            {
                AssetPackage.Shutdown();
                UniTaskScheduler.UnobservedTaskException -= Log.Exception;
                Log.Clear();
#if UNITY_EDITOR
                RegisterConsoleWriter();
#endif
                m_Root = null;
                s_Instance = null;
            }
        }
    }
}
