namespace NexusEngine.Core
{
    public sealed class Scene : Entity, IAwake<string>
    {
        public string Name { get; private set; }

        public void Awake(string name) => Name = name;
    }
}
