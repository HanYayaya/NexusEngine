using System;
using System.Collections.Generic;

namespace GameLogic.Combat.GAS.Tests
{
	internal sealed class TestGameplayEffectDefinition : GameplayEffectDefinition
	{
		internal TestGameplayEffectDefinition(long id, string debugName, GameplayEffectDurationPolicy durationPolicy, TestGameplayEffectDefinitionData specFactory = null, GameplayTagRequirements sourceRequirements = default(GameplayTagRequirements), GameplayTagRequirements targetRequirements = default(GameplayTagRequirements), IReadOnlyList<GameplayEffectModifierDefinition> modifiers = null, IReadOnlyList<long> grantedTags = null, float duration = 0f)
			: base(id, debugName, durationPolicy, ResolveDuration(duration, specFactory), ResolveModifiers(modifiers, specFactory), ResolveGrantedTags(grantedTags, specFactory), sourceRequirements, targetRequirements)
		{
		}

		private static float ResolveDuration(float duration, TestGameplayEffectDefinitionData specFactory)
		{
			return specFactory == null ? duration : specFactory.Duration;
		}

		private static IReadOnlyList<GameplayEffectModifierDefinition> ResolveModifiers(IReadOnlyList<GameplayEffectModifierDefinition> modifiers, TestGameplayEffectDefinitionData specFactory)
		{
			if (specFactory == null)
			{
				return modifiers ?? Array.Empty<GameplayEffectModifierDefinition>();
			}
			if (!specFactory.ShouldSucceed)
			{
				return new GameplayEffectModifierDefinition[]
				{
					new TestGameplayEffectModifierDefinition(1L, ModifierOperation.Add, new UnresolvableMagnitudeDefinition())
				};
			}
			return CreateModifierDefinitions(specFactory.Modifiers);
		}

		private static IReadOnlyList<long> ResolveGrantedTags(IReadOnlyList<long> grantedTags, TestGameplayEffectDefinitionData specFactory)
		{
			return specFactory == null ? grantedTags ?? Array.Empty<long>() : specFactory.GrantedTags;
		}

		private static IReadOnlyList<GameplayEffectModifierDefinition> CreateModifierDefinitions(IReadOnlyList<GameplayEffectModifier> modifiers)
		{
			GameplayEffectModifierDefinition[] array = new GameplayEffectModifierDefinition[modifiers.Count];
			for (int i = 0; i < modifiers.Count; i++)
			{
				GameplayEffectModifier gameplayEffectModifier = modifiers[i];
				array[i] = new TestGameplayEffectModifierDefinition(gameplayEffectModifier.AttributeId, gameplayEffectModifier.Operation, new ConstantMagnitudeDefinition(gameplayEffectModifier.Magnitude), gameplayEffectModifier.Priority);
			}
			return Array.AsReadOnly(array);
		}
	}
}

namespace GameLogic.Combat.GAS.Tests
{
	internal sealed class TestGameplayEffectModifierDefinition : GameplayEffectModifierDefinition
	{
		internal TestGameplayEffectModifierDefinition(long attributeId, ModifierOperation operation, IModifierMagnitudeDefinition magnitudeDefinition, int priority = 0)
			: base(attributeId, operation, magnitudeDefinition, priority)
		{
		}
	}
}

namespace GameLogic.Combat.GAS.Tests
{
	internal sealed class UnresolvableMagnitudeDefinition : IModifierMagnitudeDefinition
	{
	}
}
