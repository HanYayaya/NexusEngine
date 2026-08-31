using Cysharp.Threading.Tasks;
using GameLogic.World;
using TEngine;
using EntityScene = GameLogic.World.Scene;

namespace GameLogic
{
    internal sealed class CurrentSceneComponent : Entity, IAwake
    {
        private EntityRef<EntityScene> m_CurrentScene;

        internal EntityScene CurrentScene
        {
            get => m_CurrentScene;
            set => m_CurrentScene = value;
        }

        public void Awake()
        {
        }

        internal async UniTask<EntityScene> ChangeScene(string location)
        {
            EntityScene currentScene = m_CurrentScene;
            currentScene?.Dispose();
            m_CurrentScene = null;

            await GameModule.Scene.LoadSceneAsync(location);

            currentScene = EntityScene.CreateScene(this, location);
            m_CurrentScene = currentScene;

            GameEvent.Get<ICurrentSceneCreated>().OnCurrentSceneCreated(currentScene);

            return currentScene;
        }
    }
}
