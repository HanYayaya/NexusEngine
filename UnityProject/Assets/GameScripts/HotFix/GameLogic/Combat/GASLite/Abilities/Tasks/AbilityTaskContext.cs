namespace GameLogic.Combat.GAS
{
    internal readonly struct AbilityTaskEndContext
    {
        internal AbilityTaskEndContext(
            AbilityTaskEndReason endReason,
            AbilityEndReason ownerEndReason = AbilityEndReason.None)
        {
            EndReason = endReason;
            OwnerEndReason = ownerEndReason;
        }

        internal AbilityTaskEndReason EndReason { get; }

        internal AbilityEndReason OwnerEndReason { get; }

        internal bool IsValid
        {
            get
            {
                if (EndReason == AbilityTaskEndReason.OwnerEnded)
                {
                    return IsValidAbilityEndReason(OwnerEndReason);
                }

                return IsValidStandaloneTaskEndReason(EndReason) &&
                       OwnerEndReason == AbilityEndReason.None;
            }
        }

        private static bool IsValidStandaloneTaskEndReason(
            AbilityTaskEndReason reason)
        {
            return reason == AbilityTaskEndReason.Completed ||
                   reason == AbilityTaskEndReason.Cancelled ||
                   reason == AbilityTaskEndReason.Failed;
        }

        private static bool IsValidAbilityEndReason(AbilityEndReason reason)
        {
            switch (reason)
            {
                case AbilityEndReason.Completed:
                case AbilityEndReason.Cancelled:
                case AbilityEndReason.Interrupted:
                case AbilityEndReason.AbilityRemoved:
                case AbilityEndReason.OwnerShutdown:
                case AbilityEndReason.InternalError:
                    return true;
                default:
                    return false;
            }
        }
    }

    internal readonly struct AbilityTaskEndedContext
    {
        internal AbilityTaskEndedContext(
            AbilityTaskId taskId,
            in AbilityTaskEndContext endContext,
            bool hadCleanupError)
        {
            TaskId = taskId;
            EndReason = endContext.EndReason;
            OwnerEndReason = endContext.OwnerEndReason;
            HadCleanupError = hadCleanupError;
        }

        internal AbilityTaskId TaskId { get; }

        internal AbilityTaskEndReason EndReason { get; }

        internal AbilityEndReason OwnerEndReason { get; }

        internal bool HadCleanupError { get; }

        internal bool IsValid =>
            TaskId.IsValid &&
            new AbilityTaskEndContext(EndReason, OwnerEndReason).IsValid;
    }
}
