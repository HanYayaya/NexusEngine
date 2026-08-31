using System;
using System.Collections.Generic;

namespace GameLogic.Combat.GAS
{
    internal sealed class GameplayTagRegistry
    {
        private readonly Dictionary<long, long[]> m_AncestorChains;

        private GameplayTagRegistry(Dictionary<long, long[]> ancestorChains)
        {
            m_AncestorChains = ancestorChains;
        }

        internal int Count => m_AncestorChains.Count;

        internal static GameplayTagRegistry Create(IReadOnlyList<IGameplayTagDefinition> definitions)
        {
            var definitionsById = new Dictionary<long, IGameplayTagDefinition>(definitions.Count);
            var definitionOrder = new long[definitions.Count];

            for (int i = 0; i < definitions.Count; i++)
            {
                IGameplayTagDefinition definition = definitions[i];
                if (definition.Id == 0)
                {
                    throw new ArgumentException("Gameplay tag id cannot be zero.", nameof(definitions));
                }

                if (definition.ParentId == definition.Id)
                {
                    throw new ArgumentException("Gameplay tag cannot be its own parent.", nameof(definitions));
                }

                definitionsById.Add(definition.Id, definition);
                definitionOrder[i] = definition.Id;
            }

            var ancestorChains = new Dictionary<long, long[]>(definitionsById.Count);

            for (int i = 0; i < definitionOrder.Length; i++)
            {
                long tagId = definitionOrder[i];
                ancestorChains.Add(tagId, BuildAncestorChain(definitionsById, tagId));
            }

            return new GameplayTagRegistry(ancestorChains);
        }

        internal bool ContainsTag(long tagId)
        {
            return tagId != 0 && m_AncestorChains.ContainsKey(tagId);
        }

        internal IReadOnlyList<long> GetAncestors(long tagId)
        {
            if (tagId == 0)
            {
                throw new ArgumentException("Gameplay tag id cannot be zero.", nameof(tagId));
            }

            if (m_AncestorChains.TryGetValue(tagId, out long[] ancestors))
            {
                return ancestors;
            }

            throw new KeyNotFoundException($"Gameplay tag {tagId} is not registered.");
        }

        private static long[] BuildAncestorChain(Dictionary<long, IGameplayTagDefinition> definitions, long tagId)
        {
            var chain = new List<long>();
            var visited = new HashSet<long> { tagId };
            long currentId = definitions[tagId].ParentId;

            while (currentId != 0)
            {
                if (!definitions.TryGetValue(currentId, out IGameplayTagDefinition definition))
                {
                    throw new InvalidOperationException($"Parent gameplay tag {currentId} for tag {tagId} is not registered.");
                }

                if (!visited.Add(currentId))
                {
                    throw new InvalidOperationException($"Gameplay tag hierarchy contains a cycle at tag {currentId}.");
                }

                chain.Add(currentId);
                currentId = definition.ParentId;
            }

            return chain.ToArray();
        }
    }
}
