namespace GameLogic.Combat.GAS
{
    internal enum AbilityCommitError
    {
        None = 0,
        ComponentShutdown = 1,
        ExecutionNotRunning = 2,
        WrongOwner = 3,
        AlreadyCommitted = 4,
        CommitInProgress = 5,
        CostSpecCreationFailed = 6,
        InvalidCostSpec = 7,
        CostRequirementsNotMet = 8,
        InsufficientResources = 9,
        CooldownSpecCreationFailed = 10,
        InvalidCooldownSpec = 11,
        CooldownRequirementsNotMet = 12,
        CooldownActive = 13,
        ExecutionIdOverflow = 14,
        ApplyFailed = 15,
        RollbackFailed = 16,
    }
}
