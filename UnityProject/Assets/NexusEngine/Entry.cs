using NexusEngine.Launch;
using NexusEngine.World;
using UnityEngine;

namespace NexusEngine
{
    public class Entry : MonoBehaviour
    {
        private static Entry s_Instance;
        private Scene m_Root { get; set; }
        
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
                m_Root = null;
                s_Instance = null;
            }
        }
    }
}
