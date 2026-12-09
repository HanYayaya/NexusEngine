using System;
using System.Collections.Generic;

namespace GameLogic.Combat.GAS
{
	internal sealed partial class AbilitySystemComponent
	{
		private readonly Dictionary<ActiveGameplayEffectHandle, ActiveGameplayEffect> m_ActiveGameplayEffects = new Dictionary<ActiveGameplayEffectHandle, ActiveGameplayEffect>();

		private readonly List<ActiveGameplayEffectHandle> m_ActiveGameplayEffectOrder = new List<ActiveGameplayEffectHandle>();

		private ulong m_NextActiveGameplayEffectLocalValue = 1uL;

		internal bool TryApplyGameplayEffect(GameplayEffectConfig config, AbilitySystemComponent source, int level, out ActiveGameplayEffectHandle activeEffectHandle)
		{
			GameplayTagRequirements sourceRequirements = config.SourceRequirements;
			if (source == null)
			{
				if (sourceRequirements.RequiredTags.Count > 0)
				{
					activeEffectHandle = default;
					return false;
				}
			}
			else if (!source.HasAll(sourceRequirements.RequiredTags) || source.HasAny(sourceRequirements.BlockedTags))
			{
				activeEffectHandle = default;
				return false;
			}

			GameplayTagRequirements targetRequirements = config.TargetRequirements;
			if (!HasAll(targetRequirements.RequiredTags) || HasAny(targetRequirements.BlockedTags))
			{
				activeEffectHandle = default;
				return false;
			}

			activeEffectHandle = ApplyGameplayEffect_Internal(config, source, level);
			return true;
		}

		internal ActiveGameplayEffectHandle ApplyGameplayEffect(GameplayEffectConfig config, AbilitySystemComponent source, int level)
		{
			return ApplyGameplayEffect_Internal(config, source, level);
		}

		internal bool CanAfford(GameplayEffectConfig costEffect, int level)
		{
			IReadOnlyList<AttributeModifierConfig> modifierConfigs = costEffect.Modifiers;
			var modifiers = new AttributeModifier[modifierConfigs.Count];
			var context = new ModifierMagnitudeContext(this, this, level);
			for (int i = 0; i < modifierConfigs.Count; i++)
			{
				modifiers[i] = modifierConfigs[i].Resolve(in context);
			}
			return m_AttributeSet.CanApplyInstantModifiers(modifiers);
		}

		internal bool HasActiveGameplayEffect(GameplayEffectConfig config)
		{
			foreach (ActiveGameplayEffect activeEffect in m_ActiveGameplayEffects.Values)
			{
				if (ReferenceEquals(activeEffect.Config, config))
				{
					return true;
				}
			}
			return false;
		}

		private ActiveGameplayEffectHandle ApplyGameplayEffect_Internal(GameplayEffectConfig config, AbilitySystemComponent source, int level)
		{
			IReadOnlyList<AttributeModifierConfig> modifierConfigs = config.Modifiers;
			var modifiers = new AttributeModifier[modifierConfigs.Count];
			var context = new ModifierMagnitudeContext(source, this, level);
			for (int i = 0; i < modifierConfigs.Count; i++)
			{
				modifiers[i] = modifierConfigs[i].Resolve(in context);
			}
			if (config.DurationPolicy == GameplayEffectDurationPolicy.Instant)
			{
				m_AttributeSet.ApplyInstantModifiers(modifiers);
				return default;
			}

			return ApplyPersistentGameplayEffect(config, modifiers, new ActiveGameplayEffectHandle(AbilitySystemId, m_NextActiveGameplayEffectLocalValue));
		}

		internal void RemoveGameplayEffect(ActiveGameplayEffectHandle handle)
		{
			EndGameplayEffect(handle);
		}

		private ActiveGameplayEffectHandle ApplyPersistentGameplayEffect(GameplayEffectConfig config, AttributeModifier[] modifiers, ActiveGameplayEffectHandle handle)
		{
			IReadOnlyList<GameplayTag> grantedTags = config.GrantedTags;
			List<GameplayTagGrant> tagGrants = new List<GameplayTagGrant>(grantedTags.Count);
			for (int i = 0; i < grantedTags.Count; i++)
			{
				tagGrants.Add(m_TagContainer.AddTag(grantedTags[i]));
			}

			for (int i = 0; i < modifiers.Length; i++)
			{
				m_AttributeSet.AddModifier(modifiers[i]);
			}

			ActiveGameplayEffect activeGameplayEffect = new ActiveGameplayEffect(config, modifiers, tagGrants.ToArray());
			m_ActiveGameplayEffects.Add(handle, activeGameplayEffect);
			m_ActiveGameplayEffectOrder.Add(handle);
			m_NextActiveGameplayEffectLocalValue++;
			return handle;
		}

		private void TickGameplayEffects(float deltaTime)
		{
			for (int i = m_ActiveGameplayEffectOrder.Count - 1; i >= 0; i--)
			{
				ActiveGameplayEffectHandle handle = m_ActiveGameplayEffectOrder[i];
				if (m_ActiveGameplayEffects[handle].Tick(deltaTime))
				{
					EndGameplayEffect(handle);
				}
			}
		}

		private void EndGameplayEffect(ActiveGameplayEffectHandle handle)
		{
			ActiveGameplayEffect activeEffect = m_ActiveGameplayEffects[handle];
			for (int i = activeEffect.ModifierCount - 1; i >= 0; i--)
			{
				m_AttributeSet.RemoveModifier(activeEffect.GetModifier(i));
			}
			for (int i = activeEffect.TagGrantCount - 1; i >= 0; i--)
			{
				m_TagContainer.RemoveTag(activeEffect.GetTagGrant(i));
			}
			m_ActiveGameplayEffects.Remove(handle);
			m_ActiveGameplayEffectOrder.Remove(handle);
		}

		private void ClearGameplayEffects()
		{
			for (int i = m_ActiveGameplayEffectOrder.Count - 1; i >= 0; i--)
			{
				EndGameplayEffect(m_ActiveGameplayEffectOrder[i]);
			}
		}

	}
}
