using System;

namespace NexusEngine.UI
{
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class WindowAttribute : Attribute
    {
        public string Location { get; }

        public WindowAttribute(string location)
        {
            Location = location;
        }
    }
}