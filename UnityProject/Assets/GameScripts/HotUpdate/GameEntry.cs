using Cysharp.Threading.Tasks;
using NexusEngine.World;
using UnityEngine.Scripting;

namespace GameLogic
{
    [Preserve]
    public static class GameEntry
    {
        public static async UniTask OnEnterGame(Scene root)
        {
            var scenes = root.AddComponent<CurrentSceneComponent>();
            await scenes.ChangeSceneAsync("World_01");
        }
    }
}
