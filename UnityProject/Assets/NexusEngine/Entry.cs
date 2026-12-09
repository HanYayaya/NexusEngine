using Cysharp.Threading.Tasks;
using NexusEngine.Launch;
using NexusEngine.World;
using UnityEngine;

namespace NexusEngine
{
    public class Entry : MonoBehaviour
    {
        private static Entry s_Instance;
        private Scene m_Root { get; set; }
        private LaunchComponent m_Launch;
        
        public void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_Instance = this;
            DontDestroyOnLoad(gameObject);
            TimeInfo.SampleFrame();
            m_Root = Scene.CreateRoot("Root");

            m_Launch = m_Root.AddComponent<LaunchComponent>();
            m_Launch.LaunchAsync().Forget(Debug.LogException);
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

            m_Launch?.Cancel();
            try
            {
                m_Root?.Dispose();
            }
            finally
            {
                m_Root = null;
                m_Launch?.ShutdownResources();
                m_Launch = null;
                s_Instance = null;
            }
        }
    }
}
