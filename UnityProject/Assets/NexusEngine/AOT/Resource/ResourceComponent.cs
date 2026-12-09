using NexusEngine.World;
using YooAsset;

namespace NexusEngine.Resource
{
    public class ResourceComponent : Entity, IAwake, IDestroy
    {
        private IResourceManager m_ResourceManager;

        public bool IsReady => m_ResourceManager != null;

        public IResourceManager Resources => m_ResourceManager ??
            throw new System.InvalidOperationException("资源包尚未初始化完成。");

        public void Awake()
        {
            m_ResourceManager = null;
        }

        public void Initialize(ResourcePackage package)
        {
            if (IsReady)
                throw new System.InvalidOperationException("ResourceComponent 不可重复初始化。");
            if (package == null)
                throw new System.ArgumentNullException(nameof(package));

            m_ResourceManager = new ResourceManager(package);
        }

        public void OnDestroy()
        {
            (m_ResourceManager as System.IDisposable)?.Dispose();
            m_ResourceManager = null;
        }
    }
}
