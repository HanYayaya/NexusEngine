using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
    internal sealed class TestGameplayEffectDefinitionData
    {
        internal bool ShouldSucceed { get; set; } = true;

        internal float Duration { get; set; }

        internal IReadOnlyList<GameplayEffectModifier> Modifiers { get; set; } =
            Array.Empty<GameplayEffectModifier>();

        internal IReadOnlyList<long> GrantedTags { get; set; } =
            Array.Empty<long>();

    }

    internal static class GameplayEffectTestUtility
    {
        internal static GameplayTagRegistry CreateRegistry(
            params IGameplayTagDefinition[] definitions)
        {
            return GameplayTagRegistry.Create(definitions);
        }

        internal static AbilitySystemComponent CreateComponent(
            GameplayTagRegistry registry,
            params IAttributeDefinition[] attributes)
        {
            AbilitySystemComponent component = AbilitySystemComponent.Create(
                registry,
                attributes);
            Assert.That(component, Is.Not.Null);
            return component;
        }

        internal static GameplayEffectDefinition CreateDefinition(
            long id,
            GameplayEffectDurationPolicy durationPolicy,
            TestGameplayEffectDefinitionData factory,
            GameplayTagRequirements sourceRequirements = default,
            GameplayTagRequirements targetRequirements = default)
        {
            return new TestGameplayEffectDefinition(
                id,
                $"Effect.{id}",
                durationPolicy,
                factory,
                sourceRequirements,
                targetRequirements);
        }

        internal static ActiveGameplayEffectId Apply(
            AbilitySystemComponent target,
            GameplayEffectDefinition definition,
            AbilitySystemComponent source = null,
            int level = 1,
            AbilitySpecHandle abilitySpecHandle = default,
            AbilityExecutionId abilityExecutionId = default)
        {
            return target.ApplyGameplayEffect(
                definition,
                new GameplayEffectApplicationContext(
                    source,
                    level,
                    abilitySpecHandle,
                    abilityExecutionId));
        }
    }
}
