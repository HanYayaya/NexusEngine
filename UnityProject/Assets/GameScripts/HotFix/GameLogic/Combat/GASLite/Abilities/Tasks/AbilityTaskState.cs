namespace GameLogic.Combat.GAS
{
    internal enum AbilityTaskState
    {
        Created = 0,
        Running = 1,
        Ending = 2,
        Ended = 3,
    }

    internal enum AbilityTaskEndReason
    {
        None = 0,
        Completed = 1,
        Cancelled = 2,
        Failed = 3,
        OwnerEnded = 4,
    }
}
