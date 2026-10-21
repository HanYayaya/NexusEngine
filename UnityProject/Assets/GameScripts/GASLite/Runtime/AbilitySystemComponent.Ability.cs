using System;
using System.Collections.Generic;
using TEngine;

namespace GameLogic.Combat.GAS
{
	internal sealed partial class AbilitySystemComponent
	{
		private readonly Dictionary<AbilitySpecHandle, AbilitySpec> m_AbilitySpecs = new Dictionary<AbilitySpecHandle, AbilitySpec>();

		private readonly List<AbilitySpecHandle> m_AbilitySpecOrder = new List<AbilitySpecHandle>();
		private ulong m_NextAbilitySpecLocalValue = 1uL;

		internal AbilitySpecHandle GrantAbility(AbilityConfig config, int level = 1)
		{
			if (!IsActive)
			{
				throw new InvalidOperationException("AbilitySystemComponent is not active.");
			}
			if (config == null)
			{
				throw new ArgumentNullException(nameof(config));
			}
			if (m_NextAbilitySpecLocalValue == 0)
			{
				throw new OverflowException("Ability spec handle overflowed.");
			}

			AbilitySpec spec = config.CreateSpec(this, level);
			AbilitySpecHandle abilitySpecHandle = new AbilitySpecHandle(AbilitySystemId, m_NextAbilitySpecLocalValue);
			m_AbilitySpecs.Add(abilitySpecHandle, spec);
			m_AbilitySpecOrder.Add(abilitySpecHandle);
			m_NextAbilitySpecLocalValue++;
			return abilitySpecHandle;
		}

		internal bool HasAbility(long abilityId)
		{
			for (int i = 0; i < m_AbilitySpecOrder.Count; i++)
			{
				AbilitySpec spec = m_AbilitySpecs[m_AbilitySpecOrder[i]];
				if (spec.Config.Id == abilityId)
				{
					return true;
				}
			}
			return false;
		}

		internal void SetAbilityLevel(AbilitySpecHandle handle, int newLevel)
		{
			m_AbilitySpecs[handle].SetLevel(newLevel);
		}

		internal void SetAbilityEnabled(AbilitySpecHandle handle, bool enabled)
		{
			m_AbilitySpecs[handle].SetEnabled(enabled);
		}

		internal AbilityActivationResult TryActivateAbility(AbilitySpecHandle specHandle)
		{
			return TryActivateAbility(specHandle, AbilityActivationTarget.None);
		}

		internal AbilityActivationResult TryActivateAbility(AbilitySpecHandle specHandle, in AbilityActivationTarget selectedTarget)
		{
			return m_AbilitySpecs[specHandle].TryActivate(in selectedTarget);
		}

		internal void RemoveAbility(AbilitySpecHandle handle)
		{
			AbilitySpec spec = m_AbilitySpecs[handle];
			if (spec.IsActive)
			{
				spec.End();
			}
			m_AbilitySpecs.Remove(handle);
			m_AbilitySpecOrder.Remove(handle);
		}

		private void ClearAbilitySpecs()
		{
			for (int num = m_AbilitySpecOrder.Count - 1; num >= 0; num--)
			{
				AbilitySpecHandle handle = m_AbilitySpecOrder[num];
				if (m_AbilitySpecs.TryGetValue(handle, out AbilitySpec spec))
				{
					if (spec.IsActive)
					{
						spec.End();
					}
					m_AbilitySpecs.Remove(handle);
				}
			}
			m_AbilitySpecOrder.Clear();
			if (m_AbilitySpecs.Count != 0)
			{
				Log.Error("AbilitySpec order is inconsistent with the record table during shutdown.");
				m_AbilitySpecs.Clear();
			}
		}
	}
}
