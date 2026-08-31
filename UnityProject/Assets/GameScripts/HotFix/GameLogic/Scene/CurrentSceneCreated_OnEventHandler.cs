namespace GameLogic
{
    [EventHandler(typeof(ICurrentSceneCreated))]
    public class CurrentSceneCreated_OnEventHandler : ICurrentSceneCreated
    {
        public void OnCurrentSceneCreated(GameLogic.World.Scene currentScene)
        {
            currentScene.AddComponent<UnitComponent>();
        }
    }
}
