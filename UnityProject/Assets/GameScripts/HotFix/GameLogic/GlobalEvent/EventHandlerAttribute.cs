using System;

namespace GameLogic
{
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
    public sealed class EventHandlerAttribute : Attribute
    {
        public Type EventInterfaceType { get; }

        public EventHandlerAttribute(Type eventInterfaceType)
        {
            EventInterfaceType = eventInterfaceType;
        }
    }
}
