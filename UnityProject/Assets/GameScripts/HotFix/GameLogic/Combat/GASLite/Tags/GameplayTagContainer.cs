using System;
using System.Collections.Generic;

namespace GameLogic.Combat.GAS
{
    internal sealed class GameplayTagContainer
    {
        private readonly GameplayTagRegistry m_Registry;

        private readonly HashSet<GameplayTagGrant> m_Grants = new HashSet<GameplayTagGrant>();

        private readonly Dictionary<long, GameplayTagEntry> m_Tags =
            new Dictionary<long, GameplayTagEntry>();

        internal GameplayTagContainer(GameplayTagRegistry registry)
        {
            m_Registry = registry ?? throw new ArgumentNullException(nameof(registry));
        }

        internal bool HasTagExact(long tagId)
        {
            m_Registry.GetAncestors(tagId);
            return m_Tags.TryGetValue(tagId, out GameplayTagEntry entry) &&
                   entry.DirectCount > 0;
        }

        internal bool HasTag(long tagId)
        {
            m_Registry.GetAncestors(tagId);
            return m_Tags.TryGetValue(tagId, out GameplayTagEntry entry) &&
                   entry.MatchCount > 0;
        }

        internal bool IsTagRegistered(long tagId)
        {
            return m_Registry.ContainsTag(tagId);
        }

        internal bool HasAny(IReadOnlyList<long> tagIds)
        {
            if (tagIds == null)
            {
                throw new ArgumentNullException(nameof(tagIds));
            }

            for (int i = 0; i < tagIds.Count; i++)
            {
                if (HasTag(tagIds[i]))
                {
                    return true;
                }
            }

            return false;
        }

        internal bool HasAll(IReadOnlyList<long> tagIds)
        {
            if (tagIds == null)
            {
                throw new ArgumentNullException(nameof(tagIds));
            }

            for (int i = 0; i < tagIds.Count; i++)
            {
                if (!HasTag(tagIds[i]))
                {
                    return false;
                }
            }

            return true;
        }

        internal GameplayTagGrant AddTag(long tagId)
        {
            IReadOnlyList<long> ancestors = m_Registry.GetAncestors(tagId);
            var grant = new GameplayTagGrant(tagId);

            GameplayTagEntry entry = GetOrCreateEntry(tagId);
            ++entry.DirectCount;
            ++entry.MatchCount;

            for (int i = 0; i < ancestors.Count; i++)
            {
                ++GetOrCreateEntry(ancestors[i]).MatchCount;
            }

            m_Grants.Add(grant);

            return grant;
        }

        internal void RemoveTag(GameplayTagGrant grant)
        {
            if (!m_Grants.Remove(grant))
            {
                throw new KeyNotFoundException("Gameplay tag grant was not found.");
            }

            long tagId = grant.TagId;
            IReadOnlyList<long> ancestors = m_Registry.GetAncestors(tagId);
            GameplayTagEntry entry = m_Tags[tagId];

            --entry.DirectCount;
            --entry.MatchCount;
            RemoveEntryIfEmpty(tagId, entry);

            for (int i = 0; i < ancestors.Count; i++)
            {
                long ancestorId = ancestors[i];
                GameplayTagEntry ancestorEntry = m_Tags[ancestorId];
                --ancestorEntry.MatchCount;
                RemoveEntryIfEmpty(ancestorId, ancestorEntry);
            }
        }

        internal void Clear()
        {
            m_Grants.Clear();
            m_Tags.Clear();
        }

        private GameplayTagEntry GetOrCreateEntry(long tagId)
        {
            if (!m_Tags.TryGetValue(tagId, out GameplayTagEntry entry))
            {
                entry = new GameplayTagEntry();
                m_Tags.Add(tagId, entry);
            }

            return entry;
        }

        private void RemoveEntryIfEmpty(long tagId, GameplayTagEntry entry)
        {
            if (entry.MatchCount == 0)
            {
                m_Tags.Remove(tagId);
            }
        }
    }
}
