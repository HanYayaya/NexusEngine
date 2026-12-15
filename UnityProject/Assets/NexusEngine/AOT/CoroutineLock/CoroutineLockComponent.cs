using Cysharp.Threading.Tasks;
using NexusEngine.World;

namespace NexusEngine
{
    public sealed class CoroutineLockComponent : Entity, IAwake, IDestroy
    {
        private CoroutineLockManager m_Manager;

        public void Awake()
        {
            m_Manager = new CoroutineLockManager();
        }

        public UniTask<CoroutineLock> Wait(int lockType, long key)
        {
            return m_Manager.Wait(lockType, key);
        }

        public void OnDestroy()
        {
            m_Manager.Dispose();
            m_Manager = null;
        }
    }
}
