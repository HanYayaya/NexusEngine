using System;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using YooAsset;
#if !UNITY_EDITOR && ENABLE_IL2CPP
using HybridCLR;
#endif

namespace NexusEngine.Launch
{
    internal static class HotUpdateLoader
    {
        internal static async UniTask<Assembly> LoadAsync(ResourcePackage package, LaunchSettings settings,
            CancellationToken token)
        {
#if !UNITY_EDITOR && ENABLE_IL2CPP
            foreach (string name in settings.AotMetadataAssemblies)
            {
                byte[] bytes = await LoadBytesAsync(package, name, token);
                var result = RuntimeApi.LoadMetadataForAOTAssembly(bytes, HomologousImageMode.SuperSet);
                if (result != LoadImageErrorCode.OK && result != LoadImageErrorCode.HOMOLOGOUS_ASSEMBLY_HAS_LOADED)
                    throw new InvalidOperationException($"AOT 元数据加载失败：{name}，{result}");
            }
#endif
            Assembly main = null;
            foreach (string name in settings.HotUpdateAssemblies)
            {
                token.ThrowIfCancellationRequested();
                Assembly assembly;
#if UNITY_EDITOR || !ENABLE_IL2CPP
                assembly = FindLoaded(name) ?? throw new InvalidOperationException(
                    $"未找到程序集 {name}。请检查 asmdef 和启动配置。");
#else
                assembly = FindLoaded(name);
                if (assembly == null)
                {
                    byte[] bytes = await LoadBytesAsync(package, name + ".dll", token);
                    assembly = Assembly.Load(bytes);
                }
#endif
                if (assembly.GetName().Name != name)
                    throw new InvalidOperationException($"程序集内容与配置名称不匹配：{name}");
                if (name == settings.EntryAssembly)
                    main = assembly;
            }
            await UniTask.CompletedTask;
            return main ?? throw new InvalidOperationException("未加载到业务入口程序集。");
        }

        private static Assembly FindLoaded(string name)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
                if (assembly.GetName().Name == name)
                    return assembly;
            return null;
        }

        private static async UniTask<byte[]> LoadBytesAsync(ResourcePackage package, string location,
            CancellationToken token)
        {
            var handle = package.LoadAssetAsync<TextAsset>(location);
            try
            {
                while (!handle.IsDone)
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                token.ThrowIfCancellationRequested();
                if (handle.Status != EOperationStatus.Succeeded)
                    throw new InvalidOperationException($"加载代码资源失败：{location}，{handle.Error}");
                return handle.GetAssetObject<TextAsset>().bytes;
            }
            finally
            {
                if (handle.IsValid)
                    handle.Release();
            }
        }
    }
}
