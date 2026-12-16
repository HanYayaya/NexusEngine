using System;

namespace NexusEngine
{
    /// <summary>标记由 EventSystem 扫描程序集时自动注册的事件处理器。</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class EventAttribute : Attribute
    {
    }
}
