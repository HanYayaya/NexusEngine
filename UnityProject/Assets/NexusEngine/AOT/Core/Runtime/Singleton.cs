namespace NexusEngine.Core
{
    public abstract class Singleton
    {
        internal abstract void Unregister();
    }

    public abstract class Singleton<T> : Singleton where T : Singleton<T>
    {
        public static T Instance { get; private set; }

        internal static void Register(T value)
        {
            Instance = value;
        }

        internal sealed override void Unregister()
        {
            Instance = null;
        }
    }
}
