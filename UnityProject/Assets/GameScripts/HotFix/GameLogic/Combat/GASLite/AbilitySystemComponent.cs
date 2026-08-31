using System;
using System.Collections.Generic;
using GameLogic.World;
using TEngine;

namespace GameLogic.Combat.GAS
{
	internal sealed partial class AbilitySystemComponent : Entity, IAwake<GameplayTagRegistry, IReadOnlyList<IAttributeDefinition>>, IUpdate, IDestroy
	{
		private enum AbilitySystemComponentState
		{
			Active = 0,
			ShuttingDown = 1,
			Shutdown = 2,
		}

		private readonly struct AttributeValueSnapshot
		{
			internal long AttributeId { get; }

			internal float BaseValue { get; }

			internal float CurrentValue { get; }

			internal AttributeValueSnapshot(long attributeId, float baseValue, float currentValue)
			{
				AttributeId = attributeId;
				BaseValue = baseValue;
				CurrentValue = currentValue;
			}
		}

		private AttributeSet m_AttributeSet;

		private GameplayTagContainer m_TagContainer;
		private bool m_IsTicking;
		internal long AbilitySystemId { get; private set; }

		private AbilitySystemComponentState m_State;

		internal bool IsActive => m_State == AbilitySystemComponentState.Active;

		internal float CurrentTimeScale
		{
			get
			{
				if (!IsActive)
				{
					throw new InvalidOperationException("A shutdown AbilitySystemComponent has no active TimeScale.");
				}
				if (!m_AttributeSet.TryGetCurrentValue(-1L, out var value))
				{
					throw new InvalidOperationException("An active AbilitySystemComponent is missing Core TimeScale.");
				}
				return value;
			}
		}

		public void Awake(GameplayTagRegistry tagRegistry, IReadOnlyList<IAttributeDefinition> attributeDefinitions)
		{
			AttributeSet attributeSet;
			GameplayTagContainer tagContainer;
			CreateState(tagRegistry, attributeDefinitions, out attributeSet, out tagContainer);
			Initialize(attributeSet, tagContainer);
		}

		internal static AbilitySystemComponent Create(GameplayTagRegistry tagRegistry, IReadOnlyList<IAttributeDefinition> attributeDefinitions)
		{
			AttributeSet attributeSet;
			GameplayTagContainer tagContainer;
			CreateState(tagRegistry, attributeDefinitions, out attributeSet, out tagContainer);
			AbilitySystemComponent abilitySystemComponent = Entity.CreateEntity<AbilitySystemComponent>();
			abilitySystemComponent.Initialize(attributeSet, tagContainer);
			return abilitySystemComponent;
		}

		private static void CreateState(GameplayTagRegistry tagRegistry, IReadOnlyList<IAttributeDefinition> attributeDefinitions, out AttributeSet attributeSet, out GameplayTagContainer tagContainer)
		{
			attributeSet = null;
			tagContainer = null;
			if (tagRegistry == null)
			{
				throw new ArgumentNullException(nameof(tagRegistry));
			}
			if (attributeDefinitions == null)
			{
				throw new ArgumentNullException(nameof(attributeDefinitions));
			}
			tagContainer = new GameplayTagContainer(tagRegistry);
			attributeSet = new AttributeSet();
			attributeSet.Register(CoreGameplayAttributes.TimeScaleDefinition);
			for (int i = 0; i < attributeDefinitions.Count; i++)
			{
				attributeSet.Register(attributeDefinitions[i]);
			}
		}

		private void Initialize(AttributeSet attributeSet, GameplayTagContainer tagContainer)
		{
			AbilitySystemId = base.InstanceId;
			m_AttributeSet = attributeSet;
			m_TagContainer = tagContainer;
			m_State = AbilitySystemComponentState.Active;
		}

		internal bool TryGetBaseValue(long attributeId, out float value)
		{
			if (!IsActive)
			{
				value = 0f;
				return false;
			}
			return m_AttributeSet.TryGetBaseValue(attributeId, out value);
		}

		internal bool TryGetCurrentValue(long attributeId, out float value)
		{
			if (!IsActive)
			{
				value = 0f;
				return false;
			}
			return m_AttributeSet.TryGetCurrentValue(attributeId, out value);
		}

		internal bool HasTagExact(long tagId)
		{
			return IsActive && m_TagContainer.HasTagExact(tagId);
		}

		internal bool HasTag(long tagId)
		{
			return IsActive && m_TagContainer.HasTag(tagId);
		}

		internal bool HasAny(IReadOnlyList<long> tagIds)
		{
			return IsActive && m_TagContainer.HasAny(tagIds);
		}

		internal bool HasAll(IReadOnlyList<long> tagIds)
		{
			return IsActive && m_TagContainer.HasAll(tagIds);
		}

		internal void Tick(float deltaTime)
		{
			if (!IsActive)
			{
				return;
			}
			if (!IsValidDeltaTime(deltaTime))
			{
				Log.Warning("AbilitySystemComponent received an invalid deltaTime.");
				return;
			}
			if (m_IsTicking)
			{
				Log.Warning("AbilitySystemComponent.Tick cannot be re-entered.");
				return;
			}
			if (m_IsCommittingAbility)
			{
				Log.Warning("AbilitySystemComponent.Tick cannot run during Ability Commit.");
				return;
			}
			m_IsTicking = true;
			try
			{
				TickGameplayEffects(deltaTime);
				AbilityExecution currentExecution = m_CurrentExecution;
				if (currentExecution == null || currentExecution.State != AbilityExecutionState.Running)
				{
					return;
				}
				try
				{
					currentExecution.Tick(deltaTime);
				}
				catch (Exception arg)
				{
					Log.Error($"Ability execution {currentExecution.Id} tick failed: {arg}");
					if (m_CurrentExecution == currentExecution && currentExecution.State == AbilityExecutionState.Running)
					{
						TryEndCurrentAbility(AbilityEndReason.InternalError, out var _);
					}
				}
			}
			finally
			{
				m_IsTicking = false;
			}
		}

		public void Update(float elapseSeconds, float realElapseSeconds)
		{
			if (IsActive)
			{
				Tick(elapseSeconds * CurrentTimeScale);
			}
		}

		internal void Shutdown()
		{
			if (m_State != AbilitySystemComponentState.Active)
			{
				return;
			}
			if (m_IsCommittingAbility)
			{
				Log.Warning("AbilitySystemComponent.Shutdown cannot run during Ability Commit.");
				return;
			}
			m_State = AbilitySystemComponentState.ShuttingDown;
			try
			{
				if (m_CurrentExecution != null)
				{
					TryEndCurrentAbility(AbilityEndReason.OwnerShutdown, out var _);
				}
				ClearGameplayEffects();
				ClearAbilitySpecs();
				m_TagContainer.Clear();
				m_AttributeSet.Clear();
				m_AttributeChangeNotifications.Clear();
				m_EffectLifecycleNotifications.Clear();
			}
			finally
			{
				m_State = AbilitySystemComponentState.Shutdown;
			}
		}

		public void OnDestroy()
		{
			Shutdown();
		}

		private static bool IsValidDeltaTime(float deltaTime)
		{
			return deltaTime >= 0f && IsFinite(deltaTime);
		}

		private static bool IsFinite(float value)
		{
			return !float.IsNaN(value) && !float.IsInfinity(value);
		}

		private static bool IsValidModifierOperation(ModifierOperation operation)
		{
			return operation == ModifierOperation.Add || operation == ModifierOperation.Multiply || operation == ModifierOperation.Override;
		}

		private static double AddFinite(double left, double right)
		{
			double num = left + right;
			if (!double.IsInfinity(num))
			{
				return num;
			}
			return (num > 0.0) ? double.MaxValue : double.MinValue;
		}

		private static double MultiplyFinite(double left, double right)
		{
			if (left == 0.0 || right == 0.0)
			{
				return 0.0;
			}
			double num = left * right;
			if (!double.IsInfinity(num))
			{
				return num;
			}
			return (left > 0.0 == right > 0.0) ? double.MaxValue : double.MinValue;
		}

		private static float ToFiniteFloat(double value)
		{
			if (value > 3.4028234663852886E+38)
			{
				return float.MaxValue;
			}
			if (value < -3.4028234663852886E+38)
			{
				return float.MinValue;
			}
			return (float)value;
		}

		private static bool IsValidEndReason(AbilityEndReason reason)
		{
			if ((uint)(reason - 1) <= 6u)
			{
				return true;
			}
			return false;
		}

		private static void AdvanceCounter(ref ulong counter)
		{
			counter = ((counter == ulong.MaxValue) ? 0 : (counter + 1));
		}
	}
}
