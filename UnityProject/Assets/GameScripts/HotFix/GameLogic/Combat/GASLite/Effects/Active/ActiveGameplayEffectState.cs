namespace GameLogic.Combat.GAS
{
    internal enum GameplayEffectDurationPolicy
    {
        Instant = 0,
        Duration = 1,
        Infinite = 2,
    }

    internal enum ActiveGameplayEffectState
    {
        Created = 0,
        Running = 1,
        Ending = 2,
        Ended = 3,
    }

    internal enum GameplayEffectEndReason
    {
        None = 0,
        Expired = 1,
        Removed = 2,
        OwnerShutdown = 3,
    }
}
