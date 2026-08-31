using System;
using System.Collections.Generic;

namespace GameLogic.Combat.GAS
{
    internal readonly struct GameplayTagRequirements
    {
        private static readonly IReadOnlyList<long> EmptyTags = Array.AsReadOnly(Array.Empty<long>());

        private readonly IReadOnlyList<long> m_RequiredTags;
        private readonly IReadOnlyList<long> m_BlockedTags;

        internal GameplayTagRequirements(
            IReadOnlyList<long> requiredTags,
            IReadOnlyList<long> blockedTags)
        {
            m_RequiredTags = CopyTags(requiredTags);
            m_BlockedTags = CopyTags(blockedTags);
        }

        internal IReadOnlyList<long> RequiredTags =>
            m_RequiredTags ?? EmptyTags;

        internal IReadOnlyList<long> BlockedTags =>
            m_BlockedTags ?? EmptyTags;

        internal bool IsStructurallyValid =>
            AreValidUniqueTags(RequiredTags) &&
            AreValidUniqueTags(BlockedTags);

        private static IReadOnlyList<long> CopyTags(
            IReadOnlyList<long> tags)
        {
            if (tags == null || tags.Count == 0)
            {
                return EmptyTags;
            }

            var result = new long[tags.Count];
            for (int i = 0; i < tags.Count; i++)
            {
                result[i] = tags[i];
            }

            return Array.AsReadOnly(result);
        }

        private static bool AreValidUniqueTags(IReadOnlyList<long> tags)
        {
            for (int i = 0; i < tags.Count; i++)
            {
                if (tags[i] == 0)
                {
                    return false;
                }

                for (int j = 0; j < i; j++)
                {
                    if (tags[j] == tags[i])
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
