using TEngine;

namespace GameLogic.World
{
    public sealed class WorldModule : Module, IWorldModule, IUpdateModule
    {
        public Scene Root { get; private set; }

        public override void OnInit()
        {
            Root = Scene.CreateRoot("Root");
        }

        public void Update(float elapseSeconds, float realElapseSeconds)
        {
            Root.Update(elapseSeconds, realElapseSeconds);
        }

        public override void Shutdown()
        {
            Root?.Dispose();
            Root = null;
        }
    }
}
