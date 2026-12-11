using NexusEngine.World;
using YooAsset;

namespace NexusEngine.Resource
{
    public class ResourceComponent : Entity, IAwake<ResourcePackage>, IDestroy
    {
        private IResourceManager m_ResourceManager;

        public void Awake(ResourcePackage package)
        {
            m_ResourceManager = new ResourceManager(package);
        }

        public void OnDestroy()
        {
            m_ResourceManager = null;
        }
    }
}
