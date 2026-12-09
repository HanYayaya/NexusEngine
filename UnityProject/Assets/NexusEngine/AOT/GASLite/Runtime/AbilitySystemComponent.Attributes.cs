using System.Collections.Generic;

namespace GameLogic.Combat.GAS
{
	internal sealed partial class AbilitySystemComponent
	{
		private AttributeSet m_AttributeSet;

		internal float GetBaseValue(string attributeName)
		{
			if (!m_AttributeSet.TryGetBaseValue(attributeName, out float value))
			{
				throw new KeyNotFoundException($"Attribute {attributeName} is not registered.");
			}
			return value;
		}

		internal float GetCurrentValue(string attributeName)
		{
			if (!m_AttributeSet.TryGetCurrentValue(attributeName, out float value))
			{
				throw new KeyNotFoundException($"Attribute {attributeName} is not registered.");
			}
			return value;
		}

		internal bool TryGetBaseValue(string attributeName, out float value)
		{
			return m_AttributeSet.TryGetBaseValue(attributeName, out value);
		}

		internal bool TryGetCurrentValue(string attributeName, out float value)
		{
			return m_AttributeSet.TryGetCurrentValue(attributeName, out value);
		}

		internal void SetBaseValue(string attributeName, float value)
		{
			m_AttributeSet.SetBaseValue(attributeName, value);
		}
	}
}
