using System;
using System.Collections.Generic;
using GameLogic.World;
using TEngine;

namespace GameLogic.Combat.GAS
{
	internal sealed partial class AbilitySystemComponent : Entity, IAwake<GameplayTagRegistry, IReadOnlyList<IAttributeDefinition>>, IUpdate, IDestroy
	{
		private readonly Dictionary<AbilitySpecHandle, AbilitySpec> m_AbilitySpecs = new Dictionary<AbilitySpecHandle, AbilitySpec>();

		private readonly List<AbilitySpecHandle> m_AbilitySpecOrder = new List<AbilitySpecHandle>();
		private ulong m_NextAbilitySpecLocalValue = 1uL;

		private ulong m_NextAbilityExecutionLocalValue = 1uL;

		private AbilityExecution m_CurrentExecution;
		private bool m_IsCommittingAbility;
		internal bool HasActiveAbility => IsActive && m_CurrentExecution != null && m_CurrentExecution.State != AbilityExecutionState.Ended;
		internal AbilitySpecHandle GrantAbility(AbilityDefinition definition, int level = 1)
		{
			if (!IsActive)
			{
				throw new InvalidOperationException("AbilitySystemComponent is not active.");
			}
			if (definition == null)
			{
				throw new ArgumentNullException(nameof(definition));
			}
			if (definition.Id == 0)
			{
				throw new ArgumentException("Ability id must not be zero.", nameof(definition));
			}
			if (string.IsNullOrWhiteSpace(definition.DebugName) || definition.MaxLevel < 1 || definition.ExecutionFactory == null)
			{
				throw new ArgumentException("Ability definition is invalid.", nameof(definition));
			}
			if (level < 1)
			{
				throw new ArgumentOutOfRangeException(nameof(level), "Ability level must be greater than zero.");
			}
			if (level > definition.MaxLevel)
			{
				throw new ArgumentOutOfRangeException(nameof(level), "Ability level exceeds the definition maximum.");
			}
			if (m_NextAbilitySpecLocalValue == 0)
			{
				throw new OverflowException("Ability spec handle overflowed.");
			}
			AbilitySpecHandle abilitySpecHandle = new AbilitySpecHandle(AbilitySystemId, m_NextAbilitySpecLocalValue);
			AbilitySpec value = new AbilitySpec(abilitySpecHandle, definition, level);
			m_AbilitySpecs.Add(abilitySpecHandle, value);
			m_AbilitySpecOrder.Add(abilitySpecHandle);
			AdvanceCounter(ref m_NextAbilitySpecLocalValue);
			return abilitySpecHandle;
		}

		internal AbilitySpecSnapshot GetAbilitySpec(AbilitySpecHandle handle)
		{
			if (!IsActive)
			{
				throw new InvalidOperationException("AbilitySystemComponent is not active.");
			}
			if (!handle.IsValid)
			{
				throw new ArgumentException("Ability spec handle is invalid.", nameof(handle));
			}
			if (handle.OwnerId != AbilitySystemId)
			{
				throw new ArgumentException("Ability spec belongs to another owner.", nameof(handle));
			}
			if (!m_AbilitySpecs.TryGetValue(handle, out var value))
			{
				throw new KeyNotFoundException("Ability spec was not found.");
			}
			return value.CreateSnapshot();
		}

		internal bool HasAbility(long abilityId)
		{
			if (!IsActive || abilityId == 0)
			{
				return false;
			}
			for (int i = 0; i < m_AbilitySpecOrder.Count; i++)
			{
				AbilitySpecHandle key = m_AbilitySpecOrder[i];
				if (m_AbilitySpecs.TryGetValue(key, out var value) && value.Definition.Id == abilityId)
				{
					return true;
				}
			}
			return false;
		}

		internal int GetAbilitySpecHandles(long abilityId, List<AbilitySpecHandle> results)
		{
			if (!IsActive || abilityId == 0L || results == null)
			{
				return 0;
			}
			int num = 0;
			for (int i = 0; i < m_AbilitySpecOrder.Count; i++)
			{
				AbilitySpecHandle abilitySpecHandle = m_AbilitySpecOrder[i];
				if (m_AbilitySpecs.TryGetValue(abilitySpecHandle, out var value) && value.Definition.Id == abilityId)
				{
					results.Add(abilitySpecHandle);
					num++;
				}
			}
			return num;
		}

		internal void SetAbilityLevel(AbilitySpecHandle handle, int newLevel)
		{
			if (!IsActive)
			{
				throw new InvalidOperationException("AbilitySystemComponent is not active.");
			}
			if (!handle.IsValid)
			{
				throw new ArgumentException("Ability spec handle is invalid.", nameof(handle));
			}
			if (handle.OwnerId != AbilitySystemId)
			{
				throw new ArgumentException("Ability spec belongs to another owner.", nameof(handle));
			}
			if (!m_AbilitySpecs.TryGetValue(handle, out var value))
			{
				throw new KeyNotFoundException("Ability spec was not found.");
			}
			if (newLevel < 1)
			{
				throw new ArgumentOutOfRangeException(nameof(newLevel), "Ability level must be greater than zero.");
			}
			if (newLevel > value.Definition.MaxLevel)
			{
				throw new ArgumentOutOfRangeException(nameof(newLevel), "Ability level exceeds the definition maximum.");
			}
			value.SetLevel(newLevel);
		}

		internal void SetAbilityEnabled(AbilitySpecHandle handle, bool enabled)
		{
			if (!IsActive)
			{
				throw new InvalidOperationException("AbilitySystemComponent is not active.");
			}
			if (!handle.IsValid)
			{
				throw new ArgumentException("Ability spec handle is invalid.", nameof(handle));
			}
			if (handle.OwnerId != AbilitySystemId)
			{
				throw new ArgumentException("Ability spec belongs to another owner.", nameof(handle));
			}
			if (!m_AbilitySpecs.TryGetValue(handle, out var value))
			{
				throw new KeyNotFoundException("Ability spec was not found.");
			}
			value.SetEnabled(enabled);
		}

		internal ExecuteAbilityError TryExecuteAbility(AbilitySpecHandle specHandle)
		{
			return TryExecuteAbility(specHandle, out _);
		}

		internal ExecuteAbilityError TryExecuteAbility(AbilitySpecHandle specHandle, out AbilityExecutionId executionId)
		{
			executionId = default;
			if (!IsActive)
			{
				return ExecuteAbilityError.ComponentShutdown;
			}
			if (!specHandle.IsValid)
			{
				return ExecuteAbilityError.InvalidSpecHandle;
			}
			if (specHandle.OwnerId != AbilitySystemId)
			{
				return ExecuteAbilityError.WrongOwner;
			}
			if (!m_AbilitySpecs.TryGetValue(specHandle, out var value))
			{
				return ExecuteAbilityError.SpecNotFound;
			}
			if (!value.IsEnabled)
			{
				return ExecuteAbilityError.AbilityDisabled;
			}
			if (m_CurrentExecution != null)
			{
				return ExecuteAbilityError.AnotherAbilityActive;
			}
			GameplayEffectSpec costSpec;
			GameplayEffectSpec cooldownSpec;
			AbilityCommitError abilityCommitError = CreateAndValidateCommitSpecs(value.Definition, value.Level, value.Handle, default(AbilityExecutionId), out costSpec, out cooldownSpec);
			if (abilityCommitError != 0)
			{
				return MapCommitPrecheckError(abilityCommitError);
			}
			if (m_NextAbilityExecutionLocalValue == 0)
			{
				return ExecuteAbilityError.ExecutionIdOverflow;
			}
			AbilityExecutionId abilityExecutionId = new AbilityExecutionId(AbilitySystemId, m_NextAbilityExecutionLocalValue);
			AbilityExecutionCreationContext context = new AbilityExecutionCreationContext(abilityExecutionId, value.Handle, value.Definition, value.Level);
			AbilityExecution execution;
			try
			{
				if (value.Definition.ExecutionFactory == null || !value.Definition.ExecutionFactory.TryCreate(in context, out execution) || execution == null)
				{
					return ExecuteAbilityError.ExecutionCreationFailed;
				}
			}
			catch (Exception ex)
			{
				Log.Error($"Ability execution factory failed for {value.Definition.Id}: {ex}");
				return ExecuteAbilityError.ExecutionCreationFailed;
			}
			if (!execution.MatchesCreationContext(in context) || !execution.AttachOwner(this))
			{
				return ExecuteAbilityError.ExecutionCreationFailed;
			}
			m_CurrentExecution = execution;
			AdvanceCounter(ref m_NextAbilityExecutionLocalValue);
			AbilityExecutionSnapshot endedExecution;
			try
			{
				if (!execution.Start())
				{
					TryEndCurrentAbility(AbilityEndReason.InternalError, out endedExecution);
					return ExecuteAbilityError.ExecutionStartFailed;
				}
			}
			catch (Exception arg)
			{
				Log.Error($"Ability execution {abilityExecutionId} failed to start: {arg}");
				if (m_CurrentExecution == execution && execution.State == AbilityExecutionState.Running)
				{
					TryEndCurrentAbility(AbilityEndReason.InternalError, out endedExecution);
				}
				return ExecuteAbilityError.ExecutionStartFailed;
			}
			executionId = abilityExecutionId;
			return ExecuteAbilityError.None;
		}

		internal bool TryEndAbilityFromExecution(AbilityExecution execution, AbilityEndReason reason)
		{
			if (!IsActive || m_IsCommittingAbility || execution == null || m_CurrentExecution != execution || execution.Id != m_CurrentExecution.Id || execution.State != AbilityExecutionState.Running || !IsValidEndReason(reason))
			{
				return false;
			}
			AbilityExecutionSnapshot endedExecution;
			return TryEndCurrentAbility(reason, out endedExecution);
		}

		internal AbilityCommitError TryCommitAbilityFromExecution(AbilityExecution execution)
		{
			if (!IsActive)
			{
				return AbilityCommitError.ComponentShutdown;
			}
			if (execution == null || execution.Id.OwnerId != AbilitySystemId || execution.SpecHandle.OwnerId != AbilitySystemId)
			{
				return AbilityCommitError.WrongOwner;
			}
			if (m_CurrentExecution != execution || execution.State != AbilityExecutionState.Running)
			{
				return AbilityCommitError.ExecutionNotRunning;
			}
			if (execution.HasCommitted)
			{
				return AbilityCommitError.AlreadyCommitted;
			}
			if (m_IsCommittingAbility || execution.IsCommitInProgress)
			{
				return AbilityCommitError.CommitInProgress;
			}
			if (!execution.BeginCommit())
			{
				return AbilityCommitError.ExecutionNotRunning;
			}
			m_IsCommittingAbility = true;
			AbilityCommitError error;
			try
			{
				GameplayEffectSpec costSpec;
				GameplayEffectSpec cooldownSpec;
				AbilityCommitError abilityCommitError = CreateAndValidateCommitSpecs(execution.Definition, execution.AbilityLevel, execution.SpecHandle, execution.Id, out costSpec, out cooldownSpec);
				error = abilityCommitError == AbilityCommitError.None
					? ApplyAbilityCommitTransaction(execution, costSpec, cooldownSpec)
					: abilityCommitError;
			}
			finally
			{
				execution.FinishCommit();
				m_IsCommittingAbility = false;
			}
			if (IsInternalCommitFailure(error) && m_CurrentExecution == execution && execution.State == AbilityExecutionState.Running)
			{
				TryEndCurrentAbility(AbilityEndReason.InternalError, out var _);
			}
			return error;
		}

		internal AbilityExecutionSnapshot GetAbilityExecution(AbilityExecutionId executionId)
		{
			if (!IsActive)
			{
				throw new InvalidOperationException("AbilitySystemComponent is not active.");
			}
			if (!executionId.IsValid)
			{
				throw new ArgumentException("Ability execution id is invalid.", nameof(executionId));
			}
			if (executionId.OwnerId != AbilitySystemId)
			{
				throw new ArgumentException("Ability execution belongs to another owner.", nameof(executionId));
			}
			if (m_CurrentExecution == null || m_CurrentExecution.Id != executionId)
			{
				throw new KeyNotFoundException("Ability execution was not found.");
			}
			return m_CurrentExecution.CreateSnapshot();
		}

		internal bool TryGetCurrentAbilityExecution(out AbilityExecutionSnapshot execution)
		{
			if (!IsActive || m_CurrentExecution == null)
			{
				execution = default;
				return false;
			}
			execution = m_CurrentExecution.CreateSnapshot();
			return true;
		}

		internal AbilityExecutionSnapshot EndAbility(AbilityExecutionId executionId, AbilityEndReason reason)
		{
			if (!IsActive)
			{
				throw new InvalidOperationException("AbilitySystemComponent is not active.");
			}
			if (!executionId.IsValid)
			{
				throw new ArgumentException("Ability execution id is invalid.", nameof(executionId));
			}
			if (executionId.OwnerId != AbilitySystemId)
			{
				throw new ArgumentException("Ability execution belongs to another owner.", nameof(executionId));
			}
			if (m_CurrentExecution == null || m_CurrentExecution.Id != executionId)
			{
				throw new KeyNotFoundException("Ability execution was not found.");
			}
			if (!IsValidEndReason(reason))
			{
				throw new ArgumentOutOfRangeException(nameof(reason), "Ability end reason is invalid.");
			}
			if (m_IsCommittingAbility)
			{
				throw new InvalidOperationException("Ability Commit is in progress.");
			}
			if (!TryEndCurrentAbility(reason, out var endedExecution))
			{
				throw new InvalidOperationException("Ability execution could not be ended.");
			}
			return endedExecution;
		}

		internal AbilitySpecSnapshot RemoveAbility(AbilitySpecHandle handle)
		{
			if (!IsActive)
			{
				throw new InvalidOperationException("AbilitySystemComponent is not active.");
			}
			if (!handle.IsValid)
			{
				throw new ArgumentException("Ability spec handle is invalid.", nameof(handle));
			}
			if (handle.OwnerId != AbilitySystemId)
			{
				throw new ArgumentException("Ability spec belongs to another owner.", nameof(handle));
			}
			if (!m_AbilitySpecs.TryGetValue(handle, out var value))
			{
				throw new KeyNotFoundException("Ability spec was not found.");
			}
			int num = m_AbilitySpecOrder.IndexOf(handle);
			if (num < 0)
			{
				throw new InvalidOperationException("AbilitySpec order is inconsistent with the record table.");
			}
			AbilitySpecSnapshot removedSpec = value.CreateSnapshot();
			if (m_CurrentExecution != null && m_CurrentExecution.SpecHandle == handle)
			{
				if (m_IsCommittingAbility)
				{
					throw new InvalidOperationException("Ability Commit is in progress.");
				}
				TryEndCurrentAbility(AbilityEndReason.AbilityRemoved, out var _);
			}
			m_AbilitySpecs.Remove(handle);
			m_AbilitySpecOrder.RemoveAt(num);
			return removedSpec;
		}

		private AbilityCommitError CreateAndValidateCommitSpecs(AbilityDefinition abilityDefinition, int abilityLevel, AbilitySpecHandle specHandle, AbilityExecutionId executionId, out GameplayEffectSpec costSpec, out GameplayEffectSpec cooldownSpec)
		{
			AbilityCommitError abilityCommitError = CreateAndValidateCostSpec(abilityDefinition.CostEffectDefinition, abilityLevel, specHandle, executionId, out costSpec);
			if (abilityCommitError != 0)
			{
				cooldownSpec = null;
				return abilityCommitError;
			}
			return CreateAndValidateCooldownSpec(abilityDefinition.CooldownEffectDefinition, abilityLevel, specHandle, executionId, out cooldownSpec);
		}

		private AbilityCommitError CreateAndValidateCostSpec(GameplayEffectDefinition definition, int abilityLevel, AbilitySpecHandle specHandle, AbilityExecutionId executionId, out GameplayEffectSpec spec)
		{
			if (definition == null)
			{
				spec = null;
				return AbilityCommitError.None;
			}
			if (definition.DurationPolicy != 0 || !AreDefinitionTagsRegistered(definition))
			{
				spec = null;
				return AbilityCommitError.InvalidCostSpec;
			}
			GameplayEffectSpecCreationContext creationContext = new GameplayEffectSpecCreationContext(definition, this, this, abilityLevel, specHandle, executionId);
			if (!TryCreateCommitSpec(definition, in creationContext, "Cost", out spec))
			{
				return AbilityCommitError.CostSpecCreationFailed;
			}
			ValidateGameplayEffectSpec(spec, in creationContext);
			GameplayTagRequirements requirements = definition.SourceRequirements;
			if (MeetsApplicationRequirements(in requirements, this))
			{
				GameplayTagRequirements requirements2 = definition.TargetRequirements;
				if (MeetsApplicationRequirements(in requirements2, this))
				{
					for (int i = 0; i < spec.Modifiers.Count; i++)
					{
						GameplayEffectModifier gameplayEffectModifier = spec.Modifiers[i];
						if (gameplayEffectModifier.Operation != 0 || gameplayEffectModifier.Magnitude > 0f)
						{
							return AbilityCommitError.InvalidCostSpec;
						}
					}
					return (!HasSufficientResources(spec)) ? AbilityCommitError.InsufficientResources : AbilityCommitError.None;
				}
			}
			return AbilityCommitError.CostRequirementsNotMet;
		}

		private AbilityCommitError CreateAndValidateCooldownSpec(GameplayEffectDefinition definition, int abilityLevel, AbilitySpecHandle specHandle, AbilityExecutionId executionId, out GameplayEffectSpec spec)
		{
			if (definition == null)
			{
				spec = null;
				return AbilityCommitError.None;
			}
			if (definition.DurationPolicy != GameplayEffectDurationPolicy.Duration || !AreDefinitionTagsRegistered(definition))
			{
				spec = null;
				return AbilityCommitError.InvalidCooldownSpec;
			}
			GameplayEffectSpecCreationContext creationContext = new GameplayEffectSpecCreationContext(definition, this, this, abilityLevel, specHandle, executionId);
			if (!TryCreateCommitSpec(definition, in creationContext, "Cooldown", out spec))
			{
				return AbilityCommitError.CooldownSpecCreationFailed;
			}
			ValidateGameplayEffectSpec(spec, in creationContext);
			if (spec.Modifiers.Count != 0 || spec.GrantedTags.Count == 0)
			{
				return AbilityCommitError.InvalidCooldownSpec;
			}
			GameplayTagRequirements requirements = definition.SourceRequirements;
			if (MeetsApplicationRequirements(in requirements, this))
			{
				GameplayTagRequirements requirements2 = definition.TargetRequirements;
				if (MeetsApplicationRequirements(in requirements2, this))
				{
					return m_TagContainer.HasAny(spec.GrantedTags) ? AbilityCommitError.CooldownActive : AbilityCommitError.None;
				}
			}
			return AbilityCommitError.CooldownRequirementsNotMet;
		}

		private bool TryCreateCommitSpec(GameplayEffectDefinition definition, in GameplayEffectSpecCreationContext creationContext, string purpose, out GameplayEffectSpec spec)
		{
			try
			{
				return s_EffectSpecResolver.TryCreate(in creationContext, out spec) && spec != null;
			}
			catch (Exception arg)
			{
				Log.Error($"{purpose} Effect Spec factory failed for {definition.Id}: {arg}");
				spec = null;
				return false;
			}
		}

		private bool HasSufficientResources(GameplayEffectSpec costSpec)
		{
			Dictionary<long, double> dictionary = new Dictionary<long, double>();
			for (int i = 0; i < costSpec.Modifiers.Count; i++)
			{
				GameplayEffectModifier gameplayEffectModifier = costSpec.Modifiers[i];
				dictionary.TryGetValue(gameplayEffectModifier.AttributeId, out var value);
				dictionary[gameplayEffectModifier.AttributeId] = AddFinite(value, gameplayEffectModifier.Magnitude);
			}
			foreach (KeyValuePair<long, double> item in dictionary)
			{
				if (!m_AttributeSet.TryGetBaseValue(item.Key, out var value2) || !m_AttributeSet.TryGetDefinition(item.Key, out var definition))
				{
					return false;
				}
				double num = AddFinite(value2, item.Value);
				if (num < (double)definition.MinValue)
				{
					return false;
				}
			}
			return true;
		}

		private AbilityCommitError ApplyAbilityCommitTransaction(AbilityExecution abilityExecution, GameplayEffectSpec costSpec, GameplayEffectSpec cooldownSpec)
		{
			ActiveGameplayEffectId activeGameplayEffectId = default(ActiveGameplayEffectId);
			if (cooldownSpec != null)
			{
				if (m_NextActiveGameplayEffectLocalValue == 0)
				{
					return AbilityCommitError.ExecutionIdOverflow;
				}
				activeGameplayEffectId = new ActiveGameplayEffectId(AbilitySystemId, m_NextActiveGameplayEffectLocalValue);
			}
			List<AttributeValueSnapshot> list = ((costSpec != null) ? CaptureAffectedAttributes(costSpec) : new List<AttributeValueSnapshot>());
			float[] array = CalculateCostBaseValues(costSpec, list);
			for (int i = 0; i < list.Count; i++)
			{
				m_AttributeSet.SetBaseValue(list[i].AttributeId, array[i]);
			}
			List<GameplayTagGrant> list2 = ((cooldownSpec != null) ? new List<GameplayTagGrant>(cooldownSpec.GrantedTags.Count) : new List<GameplayTagGrant>());
			if (cooldownSpec != null)
			{
				try
				{
					for (int j = 0; j < cooldownSpec.GrantedTags.Count; j++)
					{
						list2.Add(m_TagContainer.AddTag(cooldownSpec.GrantedTags[j]));
					}
				}
				catch
				{
					try
					{
						RollbackPersistentState(list2, new List<AttributeModifier>());
					}
					finally
					{
						RollbackBaseValues(list, list.Count);
					}
					throw;
				}
			}
			ActiveGameplayEffect activeGameplayEffect = null;
			if (cooldownSpec != null)
			{
				activeGameplayEffect = new ActiveGameplayEffect(activeGameplayEffectId, cooldownSpec, Array.Empty<AttributeModifier>(), list2.ToArray());
				activeGameplayEffect.Start();
				m_ActiveGameplayEffects.Add(activeGameplayEffectId, activeGameplayEffect);
				m_ActiveGameplayEffectOrder.Add(activeGameplayEffectId);
			}
			abilityExecution.CompleteCommit(activeGameplayEffectId);
			if (cooldownSpec != null)
			{
				AdvanceCounter(ref m_NextActiveGameplayEffectLocalValue);
			}
			if (costSpec != null)
			{
				EnqueueAttributeChanges(list, costSpec, default(ActiveGameplayEffectId), GameplayEffectAttributeChangeReason.InstantApplied);
			}
			if (activeGameplayEffect != null)
			{
				m_EffectLifecycleNotifications.Add(new GameplayEffectLifecycleChange(GameplayEffectLifecycleChangeType.Applied, activeGameplayEffect.CreateSnapshot(), hadCleanupError: false));
			}
			return AbilityCommitError.None;
		}

		private static float[] CalculateCostBaseValues(GameplayEffectSpec costSpec, List<AttributeValueSnapshot> snapshots)
		{
			float[] array = new float[snapshots.Count];
			for (int i = 0; i < snapshots.Count; i++)
			{
				AttributeValueSnapshot attributeValueSnapshot = snapshots[i];
				double num = attributeValueSnapshot.BaseValue;
				for (int j = 0; j < costSpec.Modifiers.Count; j++)
				{
					GameplayEffectModifier gameplayEffectModifier = costSpec.Modifiers[j];
					if (gameplayEffectModifier.AttributeId == attributeValueSnapshot.AttributeId)
					{
						num = AddFinite(num, gameplayEffectModifier.Magnitude);
					}
				}
				array[i] = ToFiniteFloat(num);
			}
			return array;
		}

		private static ExecuteAbilityError MapCommitPrecheckError(AbilityCommitError error)
		{
			return error switch
			{
				AbilityCommitError.CostSpecCreationFailed => ExecuteAbilityError.CostSpecCreationFailed, 
				AbilityCommitError.InvalidCostSpec => ExecuteAbilityError.InvalidCostSpec, 
				AbilityCommitError.CostRequirementsNotMet => ExecuteAbilityError.CostRequirementsNotMet, 
				AbilityCommitError.InsufficientResources => ExecuteAbilityError.InsufficientResources, 
				AbilityCommitError.CooldownSpecCreationFailed => ExecuteAbilityError.CooldownSpecCreationFailed, 
				AbilityCommitError.InvalidCooldownSpec => ExecuteAbilityError.InvalidCooldownSpec, 
				AbilityCommitError.CooldownRequirementsNotMet => ExecuteAbilityError.CooldownRequirementsNotMet, 
				AbilityCommitError.CooldownActive => ExecuteAbilityError.CooldownActive, 
				_ => ExecuteAbilityError.ExecutionCreationFailed, 
			};
		}

		private static bool IsInternalCommitFailure(AbilityCommitError error)
		{
			switch (error)
			{
			case AbilityCommitError.CostSpecCreationFailed:
			case AbilityCommitError.InvalidCostSpec:
			case AbilityCommitError.CooldownSpecCreationFailed:
			case AbilityCommitError.InvalidCooldownSpec:
			case AbilityCommitError.ExecutionIdOverflow:
			case AbilityCommitError.ApplyFailed:
			case AbilityCommitError.RollbackFailed:
				return true;
			default:
				return false;
			}
		}

		private bool TryEndCurrentAbility(AbilityEndReason reason, out AbilityExecutionSnapshot endedExecution)
		{
			if (m_IsCommittingAbility)
			{
				endedExecution = default(AbilityExecutionSnapshot);
				return false;
			}
			AbilityExecution currentExecution = m_CurrentExecution;
			if (currentExecution == null)
			{
				endedExecution = default(AbilityExecutionSnapshot);
				return false;
			}
			endedExecution = currentExecution.End(reason);
			currentExecution.DetachOwner();
			m_CurrentExecution = null;
			return true;
		}

		private void ClearAbilitySpecs()
		{
			for (int num = m_AbilitySpecOrder.Count - 1; num >= 0; num--)
			{
				m_AbilitySpecs.Remove(m_AbilitySpecOrder[num]);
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
