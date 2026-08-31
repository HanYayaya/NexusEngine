namespace GameLogic.Combat.GAS
{
    internal sealed class FixedAbilityTargetProvider : IAbilityTargetProvider
    {
        internal FixedAbilityTargetProvider(long targetId)
        {
            TargetId = targetId;
        }

        internal long TargetId { get; }

        public bool TryAcquireTarget(long sourceId, out long targetId)
        {
            if (sourceId <= 0 || TargetId <= 0)
            {
                targetId = default;
                return false;
            }

            targetId = TargetId;
            return true;
        }
    }
}
