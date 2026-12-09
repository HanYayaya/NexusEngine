using System.Collections.Generic;

namespace GameLogic.Combat.GAS
{
	internal sealed partial class AbilitySystemComponent
	{
		private GameplayTagContainer m_TagContainer;

		internal bool HasTagExact(GameplayTag tag)
		{
			return IsActive && m_TagContainer.HasTagExact(tag);
		}

		internal bool HasTag(GameplayTag tag)
		{
			return IsActive && m_TagContainer.HasTag(tag);
		}

		internal bool HasAny(IReadOnlyList<GameplayTag> tags)
		{
			return IsActive && m_TagContainer.HasAny(tags);
		}

		internal bool HasAll(IReadOnlyList<GameplayTag> tags)
		{
			return IsActive && m_TagContainer.HasAll(tags);
		}
	}
}
