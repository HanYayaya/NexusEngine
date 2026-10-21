using System;
using System.Collections.Generic;

namespace GameLogic.Combat.GAS
{
    internal sealed class GameplayTagContainer
    {
        private readonly GameplayTagRegistry m_Registry;

        private readonly HashSet<GameplayTagGrant> m_Grants = new HashSet<GameplayTagGrant>();

        private readonly Dictionary<GameplayTag, GameplayTagEntry> m_Tags = new Dictionary<GameplayTag, GameplayTagEntry>();

        internal GameplayTagContainer(GameplayTagRegistry registry)
        {
            m_Registry = registry ?? throw new ArgumentNullException(nameof(registry));
        }

        internal bool HasTagExact(GameplayTag tag)
        {
            return tag.IsValid && m_Tags.TryGetValue(tag, out GameplayTagEntry entry) && entry.DirectCount > 0;
        }

        internal bool HasTag(GameplayTag tag)
        {
            return tag.IsValid &&
                   m_Tags.TryGetValue(tag, out GameplayTagEntry entry) &&
                   entry.MatchCount > 0;
        }

        internal bool IsTagRegistered(GameplayTag tag)
        {
            return m_Registry.ContainsTag(tag);
        }

        internal bool HasAny(IReadOnlyList<GameplayTag> tags)
        {
            if (tags == null)
            {
                throw new ArgumentNullException(nameof(tags));
            }

            for (int i = 0; i < tags.Count; i++)
            {
                if (HasTag(tags[i]))
                {
                    return true;
                }
            }

            return false;
        }

        internal bool HasAll(IReadOnlyList<GameplayTag> tags)
        {
            if (tags == null)
            {
                throw new ArgumentNullException(nameof(tags));
            }

            for (int i = 0; i < tags.Count; i++)
            {
                if (!HasTag(tags[i]))
                {
                    return false;
                }
            }

            return true;
        }

        internal GameplayTagGrant AddTag(GameplayTag tag)
        {
            IReadOnlyList<GameplayTag> ancestors = m_Registry.GetAncestors(tag);
            var grant = new GameplayTagGrant(tag);

            GameplayTagEntry entry = GetOrCreateEntry(tag);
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

            GameplayTag tag = grant.Tag;
            IReadOnlyList<GameplayTag> ancestors = m_Registry.GetAncestors(tag);
            GameplayTagEntry entry = m_Tags[tag];

            --entry.DirectCount;
            --entry.MatchCount;
            RemoveEntryIfEmpty(tag, entry);

            for (int i = 0; i < ancestors.Count; i++)
            {
                GameplayTag ancestor = ancestors[i];
                GameplayTagEntry ancestorEntry = m_Tags[ancestor];
                --ancestorEntry.MatchCount;
                RemoveEntryIfEmpty(ancestor, ancestorEntry);
            }
        }

        internal void Clear()
        {
            m_Grants.Clear();
            m_Tags.Clear();
        }

        private GameplayTagEntry GetOrCreateEntry(GameplayTag tag)
        {
            if (!m_Tags.TryGetValue(tag, out GameplayTagEntry entry))
            {
                entry = new GameplayTagEntry();
                m_Tags.Add(tag, entry);
            }

            return entry;
        }

        private void RemoveEntryIfEmpty(GameplayTag tag, GameplayTagEntry entry)
        {
            if (entry.MatchCount == 0)
            {
                m_Tags.Remove(tag);
            }
        }
    }
}
