namespace GameLogic.Combat.GAS
{
    internal enum AbilityActivationResult
    {
        Success = 0,
        AbilityDisabled = 1,
        InsufficientResources = 2,
        CooldownActive = 3,
        NoValidTarget = 4,
        AbilityAlreadyActive = 5,
    }
}
