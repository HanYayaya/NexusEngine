using System;
using System.Reflection;
using Cysharp.Threading.Tasks;
using NexusEngine.Resource;
using NexusEngine.World;
using UnityEngine;
#if !UNITY_EDITOR && ENABLE_IL2CPP
using HybridCLR;
#endif

namespace NexusEngine.Launch
{
    /// <summary>
    /// 加载 AOT 补充元数据和热更程序集，并调用业务入口等待必要初始化完成。
    /// </summary>
    public sealed class LoadAssemblyState : FsmState<LaunchComponent>
    {
        private bool m_Initialized;

        protected internal override void OnEnter(Fsm<LaunchComponent> fsm)
        {
            m_Initialized = false;
            LoadCodeAsync(fsm).Forget(Debug.LogException);
        }

        protected internal override void OnUpdate(Fsm<LaunchComponent> fsm, float elapseSeconds, float realElapseSeconds)
        {
            if (m_Initialized)
            {
                fsm.ChangeState<StartGameState>();
            }
        }

        private async UniTask LoadCodeAsync(Fsm<LaunchComponent> fsm)
        {
            var launch = fsm.Owner;
            var settings = launch.Settings;
            var window = launch.Window;
            var resource = launch.Root.GetComponent<ResourceComponent>();
            window.SetProgress(0f);

            var totalCount = settings.HotUpdateAssemblies.Length;
#if !UNITY_EDITOR && ENABLE_IL2CPP
            totalCount += settings.AotMetadataAssemblies.Length;
#endif
            var loadedCount = 0;

#if !UNITY_EDITOR && ENABLE_IL2CPP
            foreach (var name in settings.AotMetadataAssemblies)
            {
                window.SetStatus($"正在补充 AOT 元数据：{name}");
                using var handle = await resource.LoadAssetHandleAsync<TextAsset>(name);
                var bytes = handle.GetAssetObject<TextAsset>().bytes;
                var result = RuntimeApi.LoadMetadataForAOTAssembly(bytes, HomologousImageMode.SuperSet);
                if (result != LoadImageErrorCode.OK && result != LoadImageErrorCode.HOMOLOGOUS_ASSEMBLY_HAS_LOADED)
                {
                    throw new InvalidOperationException($"AOT 元数据加载失败：{name}，{result}");
                }

                loadedCount++;
                window.SetProgress((float)loadedCount / totalCount);
            }
#endif

            Assembly entryAssembly = null;
            foreach (var name in settings.HotUpdateAssemblies)
            {
                window.SetStatus($"正在加载热更程序集：{name}");
#if UNITY_EDITOR
                var assembly = GetEditorAssembly(name);
#else
                using var handle = await resource.LoadAssetHandleAsync<TextAsset>(name + ".dll");
                var bytes = handle.GetAssetObject<TextAsset>().bytes;
                var assembly = Assembly.Load(bytes);
#endif
                if (assembly.GetName().Name == settings.EntryAssembly)
                {
                    entryAssembly = assembly;
                }

                Debug.Log($"热更程序集加载完成：{assembly.GetName().Name}");
                loadedCount++;
                window.SetProgress((float)loadedCount / totalCount);
            }

            if (entryAssembly == null)
            {
                throw new InvalidOperationException($"未加载到业务入口程序集：{settings.EntryAssembly}");
            }

            window.SetStatus("正在初始化游戏...");
            var entryType = entryAssembly.GetType(settings.EntryType, true);
            var entryMethod = entryType.GetMethod("OnEnterGame", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Scene) }, null);
            if (entryMethod == null || entryMethod.ReturnType != typeof(UniTask))
            {
                throw new InvalidOperationException($"业务入口 {settings.EntryType} 需要提供 public static UniTask OnEnterGame(Scene root) 方法。");
            }
            await (UniTask)entryMethod.Invoke(null, new object[] { launch.Root });
            
            window.SetProgress(1f);
            window.SetStatus("游戏初始化完成");
            
            m_Initialized = true;
        }

#if UNITY_EDITOR
        private static Assembly GetEditorAssembly(string name)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.GetName().Name == name)
                {
                    return assembly;
                }
            }

            throw new InvalidOperationException($"未找到 Unity 已加载的业务程序集：{name}");
        }
#endif

    }
}
