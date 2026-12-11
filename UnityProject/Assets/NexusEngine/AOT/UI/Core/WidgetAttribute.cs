using System;

namespace NexusEngine.UI
{
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class WidgetAttribute : Attribute
    {
        public string Location { get; }

        public UIResources Source { get; set; } = UIResources.Packages;

        public WidgetAttribute(string location)
        {
            Location = location;
        }
    }
}