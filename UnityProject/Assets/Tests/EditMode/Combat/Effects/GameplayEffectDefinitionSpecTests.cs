using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace GameLogic.Combat.GAS.Tests
{
	[TestFixture]
	internal sealed class GameplayEffectDefinitionSpecTests
	{
		private const long Health = 1L;

		private const long Cooldown = 1L;

		[Test]
		public void Definition_ExposesConfiguration()
		{
			TestGameplayEffectDefinitionData factory = new TestGameplayEffectDefinitionData();
			GameplayEffectDefinition gameplayEffectDefinition = GameplayEffectTestUtility.CreateDefinition(1L, GameplayEffectDurationPolicy.Instant, factory);
			Assert.That(gameplayEffectDefinition.Id, Is.EqualTo(1));
			Assert.That(gameplayEffectDefinition.DebugName, Is.EqualTo("Effect.1"));
			Assert.That(gameplayEffectDefinition.DurationPolicy, Is.EqualTo(GameplayEffectDurationPolicy.Instant));
		}

		[Test]
		public void Requirements_CopyCallerLists()
		{
			List<long> list = new List<long> { 1L };
			GameplayTagRequirements gameplayTagRequirements = new GameplayTagRequirements(list, null);
			list[0] = 99L;
			Assert.That(gameplayTagRequirements.RequiredTags[0], Is.EqualTo(1L));
			Assert.That(gameplayTagRequirements.RequiredTags, Is.Not.InstanceOf<long[]>());
		}

		[Test]
		public void Spec_CopiesModifierAndTagLists()
		{
			TestGameplayEffectDefinitionData factory = new TestGameplayEffectDefinitionData();
			GameplayEffectDefinition definition = GameplayEffectTestUtility.CreateDefinition(1L, GameplayEffectDurationPolicy.Duration, factory);
			List<GameplayEffectModifier> list = new List<GameplayEffectModifier>
			{
				new GameplayEffectModifier(1L, ModifierOperation.Add, 5f)
			};
			List<long> list2 = new List<long> { 1L };
			GameplayEffectSpec gameplayEffectSpec = new GameplayEffectSpec(definition, 0L, 1L, 1, 2f, list, list2);
			list[0] = new GameplayEffectModifier(1L, ModifierOperation.Add, 99f);
			list2[0] = 99L;
			Assert.That(gameplayEffectSpec.Modifiers[0].Magnitude, Is.EqualTo(5f));
			Assert.That(gameplayEffectSpec.GrantedTags[0], Is.EqualTo(1L));
			Assert.That(gameplayEffectSpec.Modifiers, Is.Not.InstanceOf<GameplayEffectModifier[]>());
			Assert.That(gameplayEffectSpec.GrantedTags, Is.Not.InstanceOf<long[]>());
		}

		[Test]
		public void Apply_StaticDefinition_UsesMagnitudeCalculator()
		{
			GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
			AbilitySystemComponent abilitySystemComponent = GameplayEffectTestUtility.CreateComponent(registry, new TestAttributeDefinition(1L, "Health", 100f, 0f, 100f));
			long id = 1L;
			IReadOnlyList<GameplayEffectModifierDefinition> modifiers = new TestGameplayEffectModifierDefinition[1]
			{
				new TestGameplayEffectModifierDefinition(1L, ModifierOperation.Add, new ConstantMagnitudeDefinition(-25f))
			};
			TestGameplayEffectDefinition definition = new TestGameplayEffectDefinition(id, "Effect.1", GameplayEffectDurationPolicy.Instant, null, default(GameplayTagRequirements), default(GameplayTagRequirements), modifiers);
			GameplayEffectTestUtility.Apply(abilitySystemComponent, definition);
			Assert.That(abilitySystemComponent.TryGetBaseValue(1L, out var value), Is.True);
			Assert.That(value, Is.EqualTo(75f));
		}

		[Test]
		public void Apply_FactoryReturnsFalse_ReturnsSpecCreationFailed()
		{
			GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
			AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(registry, new TestAttributeDefinition(1L, "Health", 100f, 0f, 100f));
			TestGameplayEffectDefinitionData factory = new TestGameplayEffectDefinitionData
			{
				ShouldSucceed = false
			};
			GameplayEffectDefinition definition = GameplayEffectTestUtility.CreateDefinition(1L, GameplayEffectDurationPolicy.Instant, factory);
			Assert.Throws<InvalidOperationException>(delegate
			{
				GameplayEffectTestUtility.Apply(target, definition);
			});
		}

		[Test]
		public void Apply_MismatchedTargetSnapshot_ReturnsInvalidSpec()
		{
			GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
			AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(registry, new TestAttributeDefinition(1L, "Health", 100f, 0f, 100f));
			TestGameplayEffectDefinitionData testGameplayEffectDefinitionData = new TestGameplayEffectDefinitionData();
			testGameplayEffectDefinitionData.Modifiers = new GameplayEffectModifier[1]
			{
				new GameplayEffectModifier(0L, ModifierOperation.Add, -10f)
			};
			TestGameplayEffectDefinitionData factory = testGameplayEffectDefinitionData;
			GameplayEffectDefinition definition = GameplayEffectTestUtility.CreateDefinition(1L, GameplayEffectDurationPolicy.Instant, factory);
			Assert.Throws<ArgumentException>(delegate
			{
				GameplayEffectTestUtility.Apply(target, definition);
			});
			Assert.That(target.TryGetBaseValue(1L, out var value), Is.True);
			Assert.That(value, Is.EqualTo(100f));
		}

		[Test]
		public void Apply_EnvironmentSource_AllowsInvalidSourceId()
		{
			GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
			AbilitySystemComponent abilitySystemComponent = GameplayEffectTestUtility.CreateComponent(registry, new TestAttributeDefinition(1L, "Health", 100f, 0f, 100f));
			TestGameplayEffectDefinitionData testGameplayEffectDefinitionData = new TestGameplayEffectDefinitionData();
			testGameplayEffectDefinitionData.Modifiers = new GameplayEffectModifier[1]
			{
				new GameplayEffectModifier(1L, ModifierOperation.Add, -10f)
			};
			TestGameplayEffectDefinitionData factory = testGameplayEffectDefinitionData;
			GameplayEffectDefinition definition = GameplayEffectTestUtility.CreateDefinition(1L, GameplayEffectDurationPolicy.Instant, factory);
			Assert.That(GameplayEffectTestUtility.Apply(abilitySystemComponent, definition).IsValid, Is.False);
			Assert.That(abilitySystemComponent.TryGetBaseValue(1L, out var value), Is.True);
			Assert.That(value, Is.EqualTo(90f));
		}

		[Test]
		public void Apply_AbilityExecutionWithoutSpec_ReturnsInvalidSpec()
		{
			GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
			AbilitySystemComponent source = GameplayEffectTestUtility.CreateComponent(registry);
			AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(registry, new TestAttributeDefinition(1L, "Health", 100f, 0f, 100f));
			TestGameplayEffectDefinitionData testGameplayEffectDefinitionData = new TestGameplayEffectDefinitionData();
			testGameplayEffectDefinitionData.Modifiers = new GameplayEffectModifier[1]
			{
				new GameplayEffectModifier(1L, ModifierOperation.Add, -10f)
			};
			TestGameplayEffectDefinitionData factory = testGameplayEffectDefinitionData;
			GameplayEffectDefinition definition = GameplayEffectTestUtility.CreateDefinition(1L, GameplayEffectDurationPolicy.Instant, factory);
			Assert.Throws<ArgumentException>(delegate
			{
				AbilitySystemComponent target2 = target;
				GameplayEffectDefinition definition2 = definition;
				AbilitySystemComponent source2 = source;
				AbilityExecutionId abilityExecutionId = new AbilityExecutionId(source.AbilitySystemId, 1uL);
				GameplayEffectTestUtility.Apply(target2, definition2, source2, 1, default(AbilitySpecHandle), abilityExecutionId);
			});
		}

		[TestCase(0f)]
		[TestCase(-1f)]
		[TestCase(float.NaN)]
		[TestCase(float.PositiveInfinity)]
		public void Apply_DurationRequiresPositiveFiniteDuration(float duration)
		{
			GameplayTagRegistry registry = GameplayEffectTestUtility.CreateRegistry();
			AbilitySystemComponent target = GameplayEffectTestUtility.CreateComponent(registry, new TestAttributeDefinition(1L, "Health", 100f, 0f, 100f));
			TestGameplayEffectDefinitionData testGameplayEffectDefinitionData = new TestGameplayEffectDefinitionData();
			testGameplayEffectDefinitionData.Duration = duration;
			testGameplayEffectDefinitionData.Modifiers = new GameplayEffectModifier[1]
			{
				new GameplayEffectModifier(1L, ModifierOperation.Add, 10f)
			};
			TestGameplayEffectDefinitionData factory = testGameplayEffectDefinitionData;
			GameplayEffectDefinition definition = GameplayEffectTestUtility.CreateDefinition(1L, GameplayEffectDurationPolicy.Duration, factory);
			Assert.Throws<ArgumentException>(delegate
			{
				GameplayEffectTestUtility.Apply(target, definition);
			});
		}
	}
}
