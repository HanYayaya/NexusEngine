using Cysharp.Threading.Tasks;
using NexusEngine;
using NexusEngine.Core;
using UnityEngine.Scripting;

namespace GameLogic
{
    [Preserve]
    public static class GameEntry
    {
        public static async UniTask OnEnterGame(Scene root)
        {
            EventSystem.Instance.Register(typeof(GameEntry).Assembly);

            var scenes = root.AddComponent<CurrentSceneComponent>();
            await scenes.ChangeSceneAsync("World_01");
        }
    }
}
