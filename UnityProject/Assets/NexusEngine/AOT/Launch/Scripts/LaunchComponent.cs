using NexusEngine.Resource;
using NexusEngine.UI;
using NexusEngine.World;
using YooAsset;

namespace NexusEngine.Launch
{
    public class LaunchComponent : Entity, IAwake, IUpdate, IDestroy
    {
        private Fsm<LaunchComponent> m_Fsm;

        public LaunchSettings Settings { get; internal set; }

        public AssetPackage Package { get; internal set; }

        public ResourceDownloaderOperation Downloader { get; internal set; }

        public UIComponent UI { get; internal set; }

        public LaunchWindow Window { get; internal set; }

        public void Awake()
        {
            m_Fsm = new Fsm<LaunchComponent>(this);
            m_Fsm.AddState(new InitializeComponentsState());
            m_Fsm.AddState(new SplashState());
            m_Fsm.AddState(new InitializePackageState());
            m_Fsm.AddState(new UpdateManifestState());
            m_Fsm.AddState(new CreateDownloaderState());
            m_Fsm.AddState(new DownloadResourcesState());
            m_Fsm.AddState(new DownloadCompleteState());
            m_Fsm.AddState(new ClearCacheState());
            m_Fsm.AddState(new PreloadResourcesState());
            m_Fsm.AddState(new LoadAssemblyState());
            m_Fsm.AddState(new StartGameState());
            m_Fsm.Start<InitializeComponentsState>();
        }

        public void Update(float elapseSeconds, float realElapseSeconds)
        {
            m_Fsm.Update(elapseSeconds, realElapseSeconds);
        }

        public void OnDestroy()
        {
            m_Fsm?.Dispose();
            m_Fsm = null;
            Settings = null;
            Package = null;
            Downloader = null;
            UI = null;
            Window = null;
        }
    }
}
