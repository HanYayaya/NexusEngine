using System;
using Cysharp.Threading.Tasks;
using NexusEngine.Resource;
using NexusEngine.UI;
using UnityEngine;
using YooAsset;

namespace NexusEngine.Launch
{
    /// <summary>
    /// 读取启动配置，初始化 YooAsset，创建资源包对象、资源组件和 UI 组件，并显示 Loading。
    /// </summary>
    public sealed class InitializeComponentsState : FsmState<LaunchComponent>
    {
        private bool m_Initialized;

        protected internal override void OnEnter(Fsm<LaunchComponent> fsm)
        {
            m_Initialized = false;
            InitializeAsync(fsm.Owner).Forget(Log.Exception);
        }

        protected internal override void OnUpdate(Fsm<LaunchComponent> fsm, float elapseSeconds, float realElapseSeconds)
        {
            if (m_Initialized)
            {
                fsm.ChangeState<SplashState>();
            }
        }

        private async UniTask InitializeAsync(LaunchComponent launch)
        {
            var settings = Resources.Load<LaunchSettings>(LaunchSettings.ResourcePath);
            if (settings == null)
            {
                throw new InvalidOperationException("Resources/NexusLaunchSettings.asset 不存在。");
            }

            launch.Settings = settings;

            YooAssets.Initialize(new YooAssetLogger());

            launch.Package = YooAssets.CreatePackage(settings.PackageName);

            var manager = new ResourceManager(launch.Package);
            launch.Root.AddComponent<ResourceComponent, ResourceManager>(manager);
            launch.UI = launch.Root.AddComponent<UIComponent, IResourceManager>(manager);
            
            launch.Window = await launch.UI.OpenWindowAsync<LaunchWindow>();

            m_Initialized = true;
        }
    }
}
