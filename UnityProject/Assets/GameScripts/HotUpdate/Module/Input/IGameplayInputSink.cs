namespace GameLogic.Combat.Input
{
    internal interface IGameplayInputSink
    {
        void Consume(in GameplayInputSnapshot snapshot);
    }
}
