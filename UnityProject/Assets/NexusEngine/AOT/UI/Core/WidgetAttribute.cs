using System;

namespace NexusEngine.UI
{
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class WidgetAttribute : Attribute
    {
        public string Location { get; }

        public WidgetAttribute(string location)
        {
            Location = location;
        }
    }
}