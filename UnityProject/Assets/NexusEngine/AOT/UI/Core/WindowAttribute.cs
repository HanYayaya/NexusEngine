using System;

namespace NexusEngine.UI
{
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class WindowAttribute : Attribute
    {
        public string Location { get; }

        public UILayer Layer { get; set; }

        public UIResources Source { get; set; } = UIResources.Packages;

        public WindowAttribute(string location, UILayer layer = UILayer.Middle)
        {
            Layer = layer;
            Location = location;
        }
    }
}