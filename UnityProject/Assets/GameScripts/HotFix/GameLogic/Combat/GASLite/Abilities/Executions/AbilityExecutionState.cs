namespace GameLogic.Combat.GAS
{
    internal enum AbilityExecutionState
    {
        Created = 0,
        Running = 1,
        Ending = 2,
        Ended = 3,
    }

    internal enum AbilityEndReason
    {
        None = 0,
        Completed = 1,
        Cancelled = 2,
        Interrupted = 3,
        AbilityRemoved = 4,
        OwnerShutdown = 5,
        InternalError = 6,
        InvalidTarget = 7,
    }
}
