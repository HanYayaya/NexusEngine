namespace GameLogic.Combat.GAS
{
    internal interface IAbilityTargetProvider
    {
        bool TryAcquireTarget(long sourceId, out long targetId);
    }
}
