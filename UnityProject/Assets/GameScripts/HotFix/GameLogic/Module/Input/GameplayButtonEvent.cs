namespace GameLogic.Combat.Input
{
    internal enum GameplayButtonAction
    {
        None = 0,
        Jump = 1,
        Hotbar01 = 2,
        Hotbar02 = 3,
        Hotbar03 = 4,
        Hotbar04 = 5,
        Hotbar05 = 6,
        Hotbar06 = 7,
        Hotbar07 = 8,
        Hotbar08 = 9,
        Hotbar09 = 10,
        Hotbar10 = 11,
        Hotbar11 = 12,
        Hotbar12 = 13,
        Hotbar13 = 14,
        Hotbar14 = 15,
        Hotbar15 = 16,
        Hotbar16 = 17,
        Count = 18,
    }

    internal enum GameplayButtonPhase
    {
        None = 0,
        Pressed = 1,
        Released = 2,
        Canceled = 3,
    }

    internal readonly struct GameplayButtonEvent
    {
        internal GameplayButtonEvent(GameplayButtonAction action, GameplayButtonPhase phase)
        {
            Action = action;
            Phase = phase;
        }

        internal GameplayButtonAction Action { get; }

        internal GameplayButtonPhase Phase { get; }
    }
}
