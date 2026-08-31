using System;
using System.Collections.Generic;
using GameLogic.World;
using TEngine;

namespace GameLogic.Combat.GAS
{
	internal sealed partial class AbilitySystemComponent : Entity, IAwake<GameplayTagRegistry, IReadOnlyList<IAttributeDefinition>>, IUpdate, IDestroy
	{
		private sealed class InstantModifierAggregate
		{
			internal long AttributeId { get; }

			internal float BaseValue { get; }

			internal double AddSum { get; set; }

			internal double MultiplyProduct { get; set; }

			internal bool HasOverride { get; set; }

			internal float OverrideMagnitude { get; set; }

			internal int OverridePriority { get; set; }

			internal int OverrideIndex { get; set; }

			internal InstantModifierAggregate(long attributeId, float baseValue)
			{
				AttributeId = attributeId;
				BaseValue = baseValue;
				AddSum = 0.0;
				MultiplyProduct = 1.0;
			}
		}

		private static readonly GameplayEffectSpecResolver s_EffectSpecResolver = new GameplayEffectSpecResolver(CreateMagnitudeCalculatorRegistry());

		private static ModifierMagnitudeCalculatorRegistry CreateMagnitudeCalculatorRegistry()
		{
			ModifierMagnitudeCalculatorRegistry modifierMagnitudeCalculatorRegistry = new ModifierMagnitudeCalculatorRegistry();
			modifierMagnitudeCalculatorRegistry.Register(new ConstantMagnitudeCalculator());
			return modifierMagnitudeCalculatorRegistry;
		}

		private readonly Dictionary<ActiveGameplayEffectId, ActiveGameplayEffect> m_ActiveGameplayEffects = new Dictionary<ActiveGameplayEffectId, ActiveGameplayEffect>();

		private readonly List<ActiveGameplayEffectId> m_ActiveGameplayEffectOrder = new List<ActiveGameplayEffectId>();

		private readonly List<GameplayEffectAttributeChange> m_AttributeChangeNotifications = new List<GameplayEffectAttributeChange>();

		private readonly List<GameplayEffectLifecycleChange> m_EffectLifecycleNotifications = new List<GameplayEffectLifecycleChange>();
		private ulong m_NextActiveGameplayEffectLocalValue = 1uL;
		internal ActiveGameplayEffectId ApplyGameplayEffect(GameplayEffectDefinition definition, in GameplayEffectApplicationContext applicationContext)
		{
			if (!IsActive)
			{
				throw new InvalidOperationException("AbilitySystemComponent is not active.");
			}
			if (definition == null)
			{
				throw new ArgumentNullException("definition");
			}
			if (!AreDefinitionTagsRegistered(definition))
			{
				throw new ArgumentException("Gameplay effect definition contains an unregistered tag.", "definition");
			}
			if (applicationContext.EffectLevel < 1)
			{
				throw new ArgumentOutOfRangeException("applicationContext", "Gameplay effect level must be greater than zero.");
			}
			if (!IsValidApplicationContext(in applicationContext))
			{
				throw new ArgumentException("Gameplay effect application context is invalid.", "applicationContext");
			}
			GameplayEffectSpecCreationContext context = new GameplayEffectSpecCreationContext(definition, applicationContext.Source, this, applicationContext.EffectLevel, applicationContext.AbilitySpecHandle, applicationContext.AbilityExecutionId);
			if (!s_EffectSpecResolver.TryCreate(in context, out var spec) || spec == null)
			{
				throw new InvalidOperationException("Gameplay effect spec creation failed.");
			}
			ValidateGameplayEffectSpec(spec, in context);
			GameplayTagRequirements requirements = definition.SourceRequirements;
			if (MeetsApplicationRequirements(in requirements, applicationContext.Source))
			{
				GameplayTagRequirements requirements2 = definition.TargetRequirements;
				if (MeetsApplicationRequirements(in requirements2, this))
				{
					if (definition.DurationPolicy == GameplayEffectDurationPolicy.Instant)
					{
						ApplyInstantGameplayEffect(spec);
						return default(ActiveGameplayEffectId);
					}
					if (m_NextActiveGameplayEffectLocalValue == 0)
					{
						throw new OverflowException("Gameplay effect execution id overflowed.");
					}
					return ApplyPersistentGameplayEffect(executionId: new ActiveGameplayEffectId(AbilitySystemId, m_NextActiveGameplayEffectLocalValue), spec: spec);
				}
			}
			throw new InvalidOperationException("Gameplay effect application requirements are not met.");
		}

		internal ActiveGameplayEffectId ApplyGameplayEffectFromExecution(AbilityExecution execution, AbilitySystemComponent target, GameplayEffectDefinition definition)
		{
			if (!IsActive)
			{
				throw new InvalidOperationException("AbilitySystemComponent is not active.");
			}
			if (execution == null || m_CurrentExecution != execution || execution.State != AbilityExecutionState.Running || execution.Id.OwnerId != AbilitySystemId || execution.SpecHandle.OwnerId != AbilitySystemId)
			{
				throw new InvalidOperationException("Source ability execution is not running.");
			}
			if (target == null)
			{
				throw new ArgumentNullException("target");
			}
			if (!target.IsActive)
			{
				throw new InvalidOperationException("Target AbilitySystemComponent is not active.");
			}
			if (m_IsCommittingAbility)
			{
				throw new InvalidOperationException("Gameplay effects cannot be applied during Ability Commit.");
			}
			GameplayEffectApplicationContext applicationContext = new GameplayEffectApplicationContext(this, execution.AbilityLevel, execution.SpecHandle, execution.Id);
			return target.ApplyGameplayEffect(definition, in applicationContext);
		}

		internal ActiveGameplayEffectSnapshot GetActiveGameplayEffect(ActiveGameplayEffectId executionId)
		{
			if (!IsActive)
			{
				throw new InvalidOperationException("AbilitySystemComponent is not active.");
			}
			if (!executionId.IsValid)
			{
				throw new ArgumentException("Gameplay effect execution id is invalid.", "executionId");
			}
			if (executionId.OwnerId != AbilitySystemId)
			{
				throw new ArgumentException("Gameplay effect execution belongs to another owner.", "executionId");
			}
			if (!m_ActiveGameplayEffects.TryGetValue(executionId, out var value))
			{
				throw new KeyNotFoundException("Gameplay effect execution was not found.");
			}
			return value.CreateSnapshot();
		}

		internal ActiveGameplayEffectSnapshot RemoveGameplayEffect(ActiveGameplayEffectId executionId)
		{
			if (!IsActive)
			{
				throw new InvalidOperationException("AbilitySystemComponent is not active.");
			}
			if (!executionId.IsValid)
			{
				throw new ArgumentException("Gameplay effect execution id is invalid.", "executionId");
			}
			if (executionId.OwnerId != AbilitySystemId)
			{
				throw new ArgumentException("Gameplay effect execution belongs to another owner.", "executionId");
			}
			if (!m_ActiveGameplayEffects.ContainsKey(executionId))
			{
				throw new KeyNotFoundException("Gameplay effect execution was not found.");
			}
			if (!TryEndGameplayEffect(executionId, GameplayEffectEndReason.Removed, publishNotifications: true, preserveOrderSlot: false, out var endedExecution, out var hadCleanupError))
			{
				throw new InvalidOperationException("Gameplay effect execution could not be ended.");
			}
			if (hadCleanupError)
			{
				throw new InvalidOperationException("Gameplay effect cleanup failed.");
			}
			return endedExecution;
		}

		internal int DrainGameplayEffectAttributeChanges(List<GameplayEffectAttributeChange> results)
		{
			if (results == null || m_AttributeChangeNotifications.Count == 0)
			{
				return 0;
			}
			int count = m_AttributeChangeNotifications.Count;
			results.AddRange(m_AttributeChangeNotifications);
			m_AttributeChangeNotifications.Clear();
			return count;
		}

		internal int DrainGameplayEffectLifecycleChanges(List<GameplayEffectLifecycleChange> results)
		{
			if (results == null || m_EffectLifecycleNotifications.Count == 0)
			{
				return 0;
			}
			int count = m_EffectLifecycleNotifications.Count;
			results.AddRange(m_EffectLifecycleNotifications);
			m_EffectLifecycleNotifications.Clear();
			return count;
		}

		private bool IsValidApplicationContext(in GameplayEffectApplicationContext context)
		{
			AbilitySystemComponent source = context.Source;
            if (source != null && (!source.IsActive || source.AbilitySystemId <= 0))
			{
				return false;
			}
			if (context.AbilityExecutionId.IsValid && !context.AbilitySpecHandle.IsValid)
			{
				return false;
			}
			if (!context.AbilitySpecHandle.IsValid && !context.AbilityExecutionId.IsValid)
			{
				return true;
			}
            if (source == null || context.AbilitySpecHandle.OwnerId != source.AbilitySystemId)
			{
				return false;
			}
            return !context.AbilityExecutionId.IsValid || context.AbilityExecutionId.OwnerId == source.AbilitySystemId;
		}

		private bool AreDefinitionTagsRegistered(GameplayEffectDefinition definition)
		{
			return AreTagsRegistered(definition.SourceRequirements.RequiredTags) && AreTagsRegistered(definition.SourceRequirements.BlockedTags) && AreTagsRegistered(definition.TargetRequirements.RequiredTags) && AreTagsRegistered(definition.TargetRequirements.BlockedTags);
		}

		private bool AreTagsRegistered(IReadOnlyList<long> tagIds)
		{
			for (int i = 0; i < tagIds.Count; i++)
			{
				if (!m_TagContainer.IsTagRegistered(tagIds[i]))
				{
					return false;
				}
			}
			return true;
		}

		private void ValidateGameplayEffectSpec(GameplayEffectSpec spec, in GameplayEffectSpecCreationContext context)
		{
            long abilitySystemComponentId = ((context.Source != null) ? context.Source.AbilitySystemId : 0L);
			if (spec.Definition != context.Definition || spec.SourceId != abilitySystemComponentId || spec.TargetId != AbilitySystemId || spec.EffectLevel != context.EffectLevel || spec.AbilitySpecHandle != context.AbilitySpecHandle || spec.AbilityExecutionId != context.AbilityExecutionId)
			{
				throw new ArgumentException("Gameplay effect spec does not match its creation context.", "spec");
			}
			if (!IsFinite(spec.Duration))
			{
				throw new ArgumentException("Gameplay effect duration is not finite.", "spec");
			}
			GameplayEffectDurationPolicy durationPolicy = spec.Definition.DurationPolicy;
			if (durationPolicy == GameplayEffectDurationPolicy.Duration)
			{
				if (spec.Duration <= 0f)
				{
					throw new ArgumentException("Duration gameplay effects require a positive duration.", "spec");
				}
			}
			else if (spec.Duration != 0f)
			{
				throw new ArgumentException("Non-duration gameplay effects cannot define a duration.", "spec");
			}
			IReadOnlyList<GameplayEffectModifier> modifiers = spec.Modifiers;
			IReadOnlyList<long> grantedTags = spec.GrantedTags;
			if (durationPolicy == GameplayEffectDurationPolicy.Instant)
			{
				if (modifiers.Count == 0 || grantedTags.Count != 0)
				{
					throw new ArgumentException("Instant gameplay effect spec is invalid.", "spec");
				}
			}
			else if (modifiers.Count == 0 && grantedTags.Count == 0)
			{
				throw new ArgumentException("Persistent gameplay effect spec has no content.", "spec");
			}
			for (int i = 0; i < modifiers.Count; i++)
			{
				GameplayEffectModifier gameplayEffectModifier = modifiers[i];
				if (gameplayEffectModifier.AttributeId == 0L || !IsValidModifierOperation(gameplayEffectModifier.Operation) || !IsFinite(gameplayEffectModifier.Magnitude) || !m_AttributeSet.TryGetBaseValue(gameplayEffectModifier.AttributeId, out var _))
				{
					throw new ArgumentException("Gameplay effect modifier is invalid.", "spec");
				}
			}
			for (int j = 0; j < grantedTags.Count; j++)
			{
				long num = grantedTags[j];
				if (num == 0L || !m_TagContainer.IsTagRegistered(num))
				{
					throw new ArgumentException("Gameplay effect granted tag is invalid.", "spec");
				}
				for (int k = 0; k < j; k++)
				{
					if (grantedTags[k] == num)
					{
						throw new ArgumentException("Gameplay effect granted tags contain a duplicate.", "spec");
					}
				}
			}
		}

		private static bool MeetsApplicationRequirements(in GameplayTagRequirements requirements, AbilitySystemComponent component)
		{
			if (component == null)
			{
				return requirements.RequiredTags.Count == 0;
			}
			return component.HasAll(requirements.RequiredTags) && !component.HasAny(requirements.BlockedTags);
		}

		private void ApplyInstantGameplayEffect(GameplayEffectSpec spec)
		{
			IReadOnlyList<GameplayEffectModifier> modifiers = spec.Modifiers;
			Dictionary<long, InstantModifierAggregate> dictionary = new Dictionary<long, InstantModifierAggregate>();
			List<InstantModifierAggregate> list = new List<InstantModifierAggregate>();
			List<AttributeValueSnapshot> list2 = new List<AttributeValueSnapshot>();
			for (int i = 0; i < modifiers.Count; i++)
			{
				GameplayEffectModifier gameplayEffectModifier = modifiers[i];
				if (!dictionary.TryGetValue(gameplayEffectModifier.AttributeId, out var value))
				{
					m_AttributeSet.TryGetBaseValue(gameplayEffectModifier.AttributeId, out var value2);
					m_AttributeSet.TryGetCurrentValue(gameplayEffectModifier.AttributeId, out var value3);
					value = new InstantModifierAggregate(gameplayEffectModifier.AttributeId, value2);
					dictionary.Add(gameplayEffectModifier.AttributeId, value);
					list.Add(value);
					list2.Add(new AttributeValueSnapshot(gameplayEffectModifier.AttributeId, value2, value3));
				}
				switch (gameplayEffectModifier.Operation)
				{
				case ModifierOperation.Add:
					value.AddSum = AddFinite(value.AddSum, gameplayEffectModifier.Magnitude);
					break;
				case ModifierOperation.Multiply:
					value.MultiplyProduct = MultiplyFinite(value.MultiplyProduct, gameplayEffectModifier.Magnitude);
					break;
				case ModifierOperation.Override:
					if (!value.HasOverride || gameplayEffectModifier.Priority > value.OverridePriority || (gameplayEffectModifier.Priority == value.OverridePriority && i > value.OverrideIndex))
					{
						value.HasOverride = true;
						value.OverrideMagnitude = gameplayEffectModifier.Magnitude;
						value.OverridePriority = gameplayEffectModifier.Priority;
						value.OverrideIndex = i;
					}
					break;
				}
			}
			float[] array = new float[list.Count];
			for (int j = 0; j < list.Count; j++)
			{
				InstantModifierAggregate instantModifierAggregate = list[j];
				double value4 = (instantModifierAggregate.HasOverride ? ((double)instantModifierAggregate.OverrideMagnitude) : MultiplyFinite(AddFinite(instantModifierAggregate.BaseValue, instantModifierAggregate.AddSum), instantModifierAggregate.MultiplyProduct));
				array[j] = ToFiniteFloat(value4);
			}
			for (int k = 0; k < list.Count; k++)
			{
				m_AttributeSet.SetBaseValue(list[k].AttributeId, array[k]);
			}
			EnqueueAttributeChanges(list2, spec, default(ActiveGameplayEffectId), GameplayEffectAttributeChangeReason.InstantApplied);
		}

		private ActiveGameplayEffectId ApplyPersistentGameplayEffect(GameplayEffectSpec spec, ActiveGameplayEffectId executionId)
		{
			List<AttributeValueSnapshot> snapshots = CaptureAffectedAttributes(spec);
			List<AttributeModifier> list = new List<AttributeModifier>(spec.Modifiers.Count);
			List<GameplayTagGrant> list2 = new List<GameplayTagGrant>(spec.GrantedTags.Count);
			for (int i = 0; i < spec.Modifiers.Count; i++)
			{
				GameplayEffectModifier gameplayEffectModifier = spec.Modifiers[i];
				AttributeModifier item = m_AttributeSet.AddModifier(gameplayEffectModifier.AttributeId, gameplayEffectModifier.Operation, gameplayEffectModifier.Magnitude, gameplayEffectModifier.Priority);
				list.Add(item);
			}
			try
			{
				for (int j = 0; j < spec.GrantedTags.Count; j++)
				{
					list2.Add(m_TagContainer.AddTag(spec.GrantedTags[j]));
				}
			}
			catch
			{
				RollbackPersistentState(list2, list);
				throw;
			}
			ActiveGameplayEffect activeGameplayEffect = new ActiveGameplayEffect(executionId, spec, list.ToArray(), list2.ToArray());
			activeGameplayEffect.Start();
			m_ActiveGameplayEffects.Add(executionId, activeGameplayEffect);
			m_ActiveGameplayEffectOrder.Add(executionId);
			AdvanceCounter(ref m_NextActiveGameplayEffectLocalValue);
			EnqueueAttributeChanges(snapshots, activeGameplayEffect, GameplayEffectAttributeChangeReason.PersistentApplied);
			m_EffectLifecycleNotifications.Add(new GameplayEffectLifecycleChange(GameplayEffectLifecycleChangeType.Applied, activeGameplayEffect.CreateSnapshot(), hadCleanupError: false));
			return executionId;
		}

		private void RollbackBaseValues(List<AttributeValueSnapshot> snapshots, int appliedCount)
		{
			for (int num = appliedCount - 1; num >= 0; num--)
			{
				m_AttributeSet.SetBaseValue(snapshots[num].AttributeId, snapshots[num].BaseValue);
			}
		}

		private void RollbackPersistentState(List<GameplayTagGrant> tagGrants, List<AttributeModifier> modifiers)
		{
			try
			{
				for (int num = tagGrants.Count - 1; num >= 0; num--)
				{
					m_TagContainer.RemoveTag(tagGrants[num]);
				}
			}
			finally
			{
				for (int num2 = modifiers.Count - 1; num2 >= 0; num2--)
				{
					m_AttributeSet.RemoveModifier(modifiers[num2]);
				}
			}
		}

		private List<AttributeValueSnapshot> CaptureAffectedAttributes(GameplayEffectSpec spec)
		{
			List<AttributeValueSnapshot> list = new List<AttributeValueSnapshot>();
			for (int i = 0; i < spec.Modifiers.Count; i++)
			{
				long attributeId = spec.Modifiers[i].AttributeId;
				if (!ContainsAttributeSnapshot(list, attributeId))
				{
					m_AttributeSet.TryGetBaseValue(attributeId, out var value);
					m_AttributeSet.TryGetCurrentValue(attributeId, out var value2);
					list.Add(new AttributeValueSnapshot(attributeId, value, value2));
				}
			}
			return list;
		}

		private List<AttributeValueSnapshot> CaptureAffectedAttributes(ActiveGameplayEffect execution)
		{
			List<AttributeValueSnapshot> list = new List<AttributeValueSnapshot>();
			for (int i = 0; i < execution.ModifierCount; i++)
			{
				long attributeId = execution.GetModifier(i).AttributeId;
				if (!ContainsAttributeSnapshot(list, attributeId))
				{
					m_AttributeSet.TryGetBaseValue(attributeId, out var value);
					m_AttributeSet.TryGetCurrentValue(attributeId, out var value2);
					list.Add(new AttributeValueSnapshot(attributeId, value, value2));
				}
			}
			return list;
		}

		private static bool ContainsAttributeSnapshot(List<AttributeValueSnapshot> snapshots, long attributeId)
		{
			for (int i = 0; i < snapshots.Count; i++)
			{
				if (snapshots[i].AttributeId == attributeId)
				{
					return true;
				}
			}
			return false;
		}

		private void EnqueueAttributeChanges(List<AttributeValueSnapshot> snapshots, GameplayEffectSpec spec, ActiveGameplayEffectId executionId, GameplayEffectAttributeChangeReason reason)
		{
			EnqueueAttributeChangesCore(snapshots, spec.Definition.Id, executionId, spec.SourceId, spec.EffectLevel, spec.AbilitySpecHandle, spec.AbilityExecutionId, reason);
		}

		private void EnqueueAttributeChanges(List<AttributeValueSnapshot> snapshots, ActiveGameplayEffect execution, GameplayEffectAttributeChangeReason reason)
		{
			EnqueueAttributeChangesCore(snapshots, execution.GameplayEffectId, execution.Id, execution.SourceId, execution.EffectLevel, execution.AbilitySpecHandle, execution.AbilityExecutionId, reason);
		}

		private void EnqueueAttributeChangesCore(List<AttributeValueSnapshot> snapshots, long gameplayEffectId, ActiveGameplayEffectId executionId, long sourceId, int effectLevel, AbilitySpecHandle abilitySpecHandle, AbilityExecutionId abilityExecutionId, GameplayEffectAttributeChangeReason reason)
		{
			for (int i = 0; i < snapshots.Count; i++)
			{
				AttributeValueSnapshot attributeValueSnapshot = snapshots[i];
				if (m_AttributeSet.TryGetBaseValue(attributeValueSnapshot.AttributeId, out var value) && m_AttributeSet.TryGetCurrentValue(attributeValueSnapshot.AttributeId, out var value2) && (!attributeValueSnapshot.BaseValue.Equals(value) || !attributeValueSnapshot.CurrentValue.Equals(value2)))
				{
					m_AttributeChangeNotifications.Add(new GameplayEffectAttributeChange(attributeValueSnapshot.AttributeId, attributeValueSnapshot.BaseValue, value, attributeValueSnapshot.CurrentValue, value2, gameplayEffectId, executionId, sourceId, effectLevel, abilitySpecHandle, abilityExecutionId, reason));
				}
			}
		}

		private void TickGameplayEffects(float deltaTime)
		{
			int count = m_ActiveGameplayEffectOrder.Count;
			bool flag = false;
			for (int i = 0; i < count; i++)
			{
				ActiveGameplayEffectId activeGameplayEffectId = m_ActiveGameplayEffectOrder[i];
				if (!activeGameplayEffectId.IsValid || !m_ActiveGameplayEffects.TryGetValue(activeGameplayEffectId, out var value))
				{
					flag = true;
				}
				else if (value.Tick(deltaTime))
				{
					TryEndGameplayEffect(activeGameplayEffectId, GameplayEffectEndReason.Expired, publishNotifications: true, preserveOrderSlot: true, out var _, out var _);
					flag = true;
				}
			}
			if (!flag)
			{
				return;
			}
			for (int num = m_ActiveGameplayEffectOrder.Count - 1; num >= 0; num--)
			{
				if (!m_ActiveGameplayEffectOrder[num].IsValid)
				{
					m_ActiveGameplayEffectOrder.RemoveAt(num);
				}
			}
		}

		private bool TryEndGameplayEffect(ActiveGameplayEffectId executionId, GameplayEffectEndReason endReason, bool publishNotifications, bool preserveOrderSlot, out ActiveGameplayEffectSnapshot endedExecution, out bool hadCleanupError)
		{
			if (!m_ActiveGameplayEffects.TryGetValue(executionId, out var value) || !value.BeginEnding(endReason))
			{
				endedExecution = default(ActiveGameplayEffectSnapshot);
				hadCleanupError = false;
				return false;
			}
			List<AttributeValueSnapshot> snapshots = CaptureAffectedAttributes(value);
			hadCleanupError = false;
			for (int num = value.TagGrantCount - 1; num >= 0; num--)
			{
				m_TagContainer.RemoveTag(value.GetTagGrant(num));
			}
			for (int num2 = value.ModifierCount - 1; num2 >= 0; num2--)
			{
				m_AttributeSet.RemoveModifier(value.GetModifier(num2));
			}
			value.CompleteEnding();
			endedExecution = value.CreateSnapshot();
			m_ActiveGameplayEffects.Remove(executionId);
			int num3 = m_ActiveGameplayEffectOrder.IndexOf(executionId);
			if (num3 >= 0)
			{
				if (preserveOrderSlot)
				{
					m_ActiveGameplayEffectOrder[num3] = default(ActiveGameplayEffectId);
				}
				else
				{
					m_ActiveGameplayEffectOrder.RemoveAt(num3);
				}
			}
			else
			{
				hadCleanupError = true;
			}
			if (!publishNotifications)
			{
				return true;
			}
			GameplayEffectAttributeChangeReason reason = ((endReason == GameplayEffectEndReason.Expired) ? GameplayEffectAttributeChangeReason.Expired : GameplayEffectAttributeChangeReason.Removed);
			EnqueueAttributeChanges(snapshots, value, reason);
			m_EffectLifecycleNotifications.Add(new GameplayEffectLifecycleChange(GameplayEffectLifecycleChangeType.Ended, endedExecution, hadCleanupError));
			return true;
		}

		private void ClearGameplayEffects()
		{
			for (int num = m_ActiveGameplayEffectOrder.Count - 1; num >= 0; num--)
			{
				ActiveGameplayEffectId executionId = m_ActiveGameplayEffectOrder[num];
				if (executionId.IsValid)
				{
					TryEndGameplayEffect(executionId, GameplayEffectEndReason.OwnerShutdown, publishNotifications: false, preserveOrderSlot: true, out var _, out var _);
				}
			}
			m_ActiveGameplayEffectOrder.Clear();
			if (m_ActiveGameplayEffects.Count != 0)
			{
				Log.Error("GameplayEffect order is inconsistent with the record table during shutdown.");
				m_ActiveGameplayEffects.Clear();
			}
		}

	}
}
