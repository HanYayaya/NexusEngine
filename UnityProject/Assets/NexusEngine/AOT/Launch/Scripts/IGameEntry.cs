using System.Threading;
using Cysharp.Threading.Tasks;
using NexusEngine.World;

namespace NexusEngine.Launch
{
    /// <summary>热更入口在现有 Root 上组装业务；任务完成表示必要的业务初始化已结束。</summary>
    public interface IGameEntry
    {
        UniTask InitializeAsync(Scene root, CancellationToken cancellationToken);
    }
}
