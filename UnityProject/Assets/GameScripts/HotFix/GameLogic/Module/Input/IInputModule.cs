namespace GameLogic.Combat.Input
{
    internal interface IInputModule
    {
        void BindGameplaySink(IGameplayInputSink sink);

        void UnbindGameplaySink(IGameplayInputSink sink);

        void SuspendGameplayInput();

        void ResumeGameplayInput();
    }
}
