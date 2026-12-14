using System.IO;
using System.Linq;
using HybridCLR.Editor;
using HybridCLR.Editor.Commands;
using NexusEngine.Launch;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace NexusEngine.Editor
{
    internal static class HybridCLRBuild
    {
        private const string OutputDirectory = "Assets/AssetRaw/DLL";

        [MenuItem("NexusEngine/HybridCLR/生成主包程序集")]
        public static void GenerateAll()
        {
            var target = EditorUserBuildSettings.activeBuildTarget;
            var files = GetFiles(target, true);
            PrebuildCommand.GenerateAll();
            CopyAssemblies(files);
        }

        [MenuItem("NexusEngine/HybridCLR/仅更新热更程序集")]
        public static void CompileHotUpdate()
        {
            var target = EditorUserBuildSettings.activeBuildTarget;
            var files = GetFiles(target, false);
            CompileDllCommand.CompileDll(target);
            CopyAssemblies(files);
        }

        private static string[] GetFiles(BuildTarget target, bool includeAot)
        {
            var launch = Resources.Load<LaunchSettings>(LaunchSettings.ResourcePath);
            if (!SettingsUtil.HotUpdateAssemblyNamesExcludePreserved.SequenceEqual(launch.HotUpdateAssemblies)
                || !launch.HotUpdateAssemblies.Contains(launch.EntryAssembly))
            {
                throw new BuildFailedException("请核对 HybridCLR 与 NexusLaunchSettings 的热更程序集、加载顺序和入口程序集。");
            }

            var hotDir = SettingsUtil.GetHotUpdateDllsOutputDirByTarget(target);
            var files = launch.HotUpdateAssemblies.Select(name => Path.Combine(hotDir, name + ".dll"));
            if (!includeAot) return files.ToArray();

            if (!SettingsUtil.AOTAssemblyNames.Select(name => name + ".dll").SequenceEqual(launch.AotMetadataAssemblies))
            {
                throw new BuildFailedException("请核对 HybridCLR 与 NexusLaunchSettings 的 AOT 补充元数据清单。");
            }

            var aotDir = SettingsUtil.GetAssembliesPostIl2CppStripDir(target);
            return files.Concat(launch.AotMetadataAssemblies.Select(name => Path.Combine(aotDir, name))).ToArray();
        }

        private static void CopyAssemblies(string[] files)
        {
            foreach (var file in files)
            {
                if (!File.Exists(file)) throw new BuildFailedException($"缺少程序集 {file}");
            }

            Directory.CreateDirectory(OutputDirectory);
            foreach (var file in files)
            {
                File.Copy(file, Path.Combine(OutputDirectory, Path.GetFileName(file) + ".bytes"), true);
            }
            AssetDatabase.Refresh();
        }
    }
}
