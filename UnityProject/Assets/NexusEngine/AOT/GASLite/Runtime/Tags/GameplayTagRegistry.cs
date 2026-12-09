using System;
using System.Collections.Generic;

namespace GameLogic.Combat.GAS
{
    internal sealed class GameplayTagRegistry
    {
        private static GameplayTagRegistry s_Shared;

        private readonly Dictionary<GameplayTag, GameplayTag[]> m_AncestorChains;
        private readonly Dictionary<GameplayTag, string> m_Paths;
        private readonly Dictionary<string, GameplayTag> m_TagsByPath;

        private GameplayTagRegistry(Dictionary<GameplayTag, GameplayTag[]> ancestorChains, Dictionary<GameplayTag, string> paths, Dictionary<string, GameplayTag> tagsByPath)
        {
            m_AncestorChains = ancestorChains;
            m_Paths = paths;
            m_TagsByPath = tagsByPath;
        }

        internal int Count => m_AncestorChains.Count;

        internal static GameplayTagRegistry Shared => s_Shared ?? throw new InvalidOperationException("GameplayTagRegistry has not been initialized.");

        internal static void Initialize(GameplayTagConfig config)
        {
            s_Shared = Create(config);
        }

        private static GameplayTagRegistry Create(GameplayTagConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            IReadOnlyList<GameplayTagNode> nodes = config.Tags;
            var nodesByTag = new Dictionary<GameplayTag, GameplayTagNode>(nodes.Count);
            var tagOrder = new GameplayTag[nodes.Count];

            for (int i = 0; i < nodes.Count; i++)
            {
                GameplayTagNode node = nodes[i];
                if (!node.Tag.IsValid)
                {
                    throw new ArgumentException("Gameplay tag id cannot be zero.", nameof(config));
                }

                if (node.Parent == node.Tag)
                {
                    throw new ArgumentException("Gameplay tag cannot be its own parent.", nameof(config));
                }

                nodesByTag.Add(node.Tag, node);
                tagOrder[i] = node.Tag;
            }

            var ancestorChains = new Dictionary<GameplayTag, GameplayTag[]>(nodesByTag.Count);
            var paths = new Dictionary<GameplayTag, string>(nodesByTag.Count);
            var tagsByPath = new Dictionary<string, GameplayTag>(nodesByTag.Count, StringComparer.Ordinal);

            for (int i = 0; i < tagOrder.Length; i++)
            {
                GameplayTag tag = tagOrder[i];
                GameplayTag[] ancestors = BuildAncestorChain(nodesByTag, tag);
                string path = BuildPath(nodesByTag, tag, ancestors);
                ancestorChains.Add(tag, ancestors);
                paths.Add(tag, path);
                tagsByPath.Add(path, tag);
            }

            return new GameplayTagRegistry(ancestorChains, paths, tagsByPath);
        }

        internal bool ContainsTag(GameplayTag tag)
        {
            return tag.IsValid && m_AncestorChains.ContainsKey(tag);
        }

        internal IReadOnlyList<GameplayTag> GetAncestors(GameplayTag tag)
        {
            if (!tag.IsValid)
            {
                throw new ArgumentException("Gameplay tag is not set.", nameof(tag));
            }

            if (m_AncestorChains.TryGetValue(tag, out GameplayTag[] ancestors))
            {
                return ancestors;
            }

            throw new KeyNotFoundException($"Gameplay tag {tag.Id} is not registered.");
        }

        internal string GetPath(GameplayTag tag)
        {
            if (m_Paths.TryGetValue(tag, out string path))
            {
                return path;
            }

            throw new KeyNotFoundException($"Gameplay tag {tag.Id} is not registered.");
        }

        internal bool TryGetTag(string path, out GameplayTag tag)
        {
            if (string.IsNullOrEmpty(path))
            {
                tag = default;
                return false;
            }

            return m_TagsByPath.TryGetValue(path, out tag);
        }

        private static GameplayTag[] BuildAncestorChain(
            Dictionary<GameplayTag, GameplayTagNode> nodes,
            GameplayTag tag)
        {
            var chain = new List<GameplayTag>();
            var visited = new HashSet<GameplayTag> { tag };
            GameplayTag current = nodes[tag].Parent;

            while (current.IsValid)
            {
                if (!nodes.TryGetValue(current, out GameplayTagNode node))
                {
                    throw new InvalidOperationException(
                        $"Parent gameplay tag {current.Id} for tag {tag.Id} is not registered.");
                }

                if (!visited.Add(current))
                {
                    throw new InvalidOperationException(
                        $"Gameplay tag hierarchy contains a cycle at tag {current.Id}.");
                }

                chain.Add(current);
                current = node.Parent;
            }

            return chain.ToArray();
        }

        private static string BuildPath(
            Dictionary<GameplayTag, GameplayTagNode> nodes,
            GameplayTag tag,
            GameplayTag[] ancestors)
        {
            var segments = new string[ancestors.Length + 1];
            for (int i = 0; i < ancestors.Length; i++)
            {
                segments[ancestors.Length - i - 1] = nodes[ancestors[i]].Name;
            }
            segments[segments.Length - 1] = nodes[tag].Name;
            return string.Join(".", segments);
        }
    }
}
