using System;
using Cysharp.Threading.Tasks;
using NexusEngine.Resource;
using NexusEngine.UI;
using UnityEngine;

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

            var resources = ResourceSystem.Instance;
            launch.Package = resources.CreatePackage(settings.PackageName);
            resources.SetDefaultPackage(launch.Package);
            launch.Root.AddComponent<ResourceComponent>();
            launch.UI = launch.Root.AddComponent<UIComponent>();
            
            launch.Window = await launch.UI.OpenAsync<LaunchWindow>();

            m_Initialized = true;
        }
    }
}
