using Cysharp.Threading.Tasks;
using UnityEngine.Scripting;

namespace NexusEngine
{
    /// <summary>每个标记的处理器只创建一次，场景和实体上下文通过事件参数传入。</summary>
    [Preserve]
    public abstract class AEvent<T> : IEvent where T : struct
    {
        void IEvent.Register() => EventSystem.Instance.Subscribe<T>(Run);

        public abstract UniTask Run(T args);
    }
}
