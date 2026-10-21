using System;
using System.Threading;

namespace GameLogic.Combat.GAS
{
	internal sealed partial class AbilitySystemComponent
	{
		private static long s_NextAbilitySystemId;
		private bool m_IsActive;
		internal long AbilitySystemId { get; private set; }

		internal bool IsActive => m_IsActive;

		internal static AbilitySystemComponent Create(AbilitySystemConfig config)
		{
			if (config == null)
			{
				throw new ArgumentNullException(nameof(config));
			}

			var attributeSet = new AttributeSet();
			for (int i = 0; i < config.Attributes.Count; i++)
			{
				attributeSet.Register(config.Attributes[i]);
			}
			
			var tagContainer = new GameplayTagContainer(GameplayTagRegistry.Shared);
			for (int i = 0; i < config.InitialTags.Count; i++)
			{
				tagContainer.AddTag(config.InitialTags[i]);
			}

			long abilitySystemId = Interlocked.Increment(ref s_NextAbilitySystemId);
			if (abilitySystemId <= 0)
			{
				throw new OverflowException("Ability system id overflowed.");
			}

			var abilitySystemComponent = new AbilitySystemComponent
			{
				AbilitySystemId = abilitySystemId,
				m_AttributeSet = attributeSet,
				m_TagContainer = tagContainer,
				m_IsActive = true
			};
			return abilitySystemComponent;
		}

		internal void Tick(float deltaTime)
		{
			if (!IsActive)
			{
				return;
			}
			TickGameplayEffects(deltaTime);
			for (int i = 0; i < m_AbilitySpecOrder.Count; i++)
			{
				if (m_AbilitySpecs.TryGetValue(m_AbilitySpecOrder[i], out AbilitySpec spec))
				{
					spec.Tick(deltaTime);
				}
			}
		}

		internal void Shutdown()
		{
			if (!m_IsActive)
			{
				return;
			}
			m_IsActive = false;
			ClearGameplayEffects();
			ClearAbilitySpecs();
			m_TagContainer.Clear();
			m_AttributeSet.Clear();
		}
	}
}
