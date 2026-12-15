using Cysharp.Threading.Tasks;
using NexusEngine.Resource;
using NexusEngine.World;

namespace GameLogic
{
    public class CurrentSceneComponent : Entity, IAwake, IDestroy
    {
        public Scene CurrentScene { get; private set; }

        public void Awake()
        {
        }

        public UniTask ChangeSceneAsync(string location)
        {
            CurrentScene?.Dispose();
            CurrentScene = Scene.CreateScene(this, location);
            var resource = CurrentScene.AddComponent<ResourceComponent>();
            return resource.LoadSceneAsync(location);
        }

        public void OnDestroy()
        {
            CurrentScene = null;
        }
    }
}
