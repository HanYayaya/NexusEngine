using GameLogic.World;
using TEngine;

namespace GameLogic
{
    [EventInterface(EEventGroup.GroupLogic)]
    public interface ICurrentSceneCreated
    {
        void OnCurrentSceneCreated(Scene currentScene);
    }
}
