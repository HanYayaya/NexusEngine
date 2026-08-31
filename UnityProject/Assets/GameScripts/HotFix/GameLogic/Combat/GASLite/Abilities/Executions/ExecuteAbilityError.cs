namespace GameLogic.Combat.GAS
{
    internal enum ExecuteAbilityError
    {
        None = 0,
        ComponentShutdown = 1,
        InvalidSpecHandle = 2,
        WrongOwner = 3,
        SpecNotFound = 4,
        AbilityDisabled = 5,
        AnotherAbilityActive = 6,
        ExecutionIdOverflow = 7,
        ExecutionCreationFailed = 8,
        ExecutionStartFailed = 9,
        CostSpecCreationFailed = 10,
        InvalidCostSpec = 11,
        CostRequirementsNotMet = 12,
        InsufficientResources = 13,
        CooldownSpecCreationFailed = 14,
        InvalidCooldownSpec = 15,
        CooldownRequirementsNotMet = 16,
        CooldownActive = 17,
    }
}
