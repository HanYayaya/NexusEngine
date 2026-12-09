using System;
using System.Collections.Generic;

namespace GameLogic.Combat.GAS
{
    internal abstract class AbilitySpec
    {
        private readonly AbilitySystemComponent m_Owner;

        protected AbilitySpec(AbilitySystemComponent owner, AbilityConfig config, int level)
        {
            m_Owner = owner;
            Config = config;
            Level = level;
            IsEnabled = true;
        }

        internal AbilityConfig Config { get; }

        internal IReadOnlyList<AbilityFeatureConfig> Features => Config.Features;

        internal int Level { get; private set; }

        internal bool IsEnabled { get; private set; }

        internal bool IsActive { get; private set; }

        protected AbilityContext Context { get; private set; }

        protected bool HasCommitted { get; private set; }

        internal AbilityActivationResult TryActivate(in AbilityActivationTarget selectedTarget)
        {
            if (!IsEnabled)
            {
                return AbilityActivationResult.AbilityDisabled;
            }
            if (IsActive)
            {
                return AbilityActivationResult.AbilityAlreadyActive;
            }
            if (!Config.ActivationTarget.TryResolve(m_Owner, in selectedTarget, out AbilityActivationTarget activationTarget))
            {
                return AbilityActivationResult.NoValidTarget;
            }

            AbilityActivationResult activationResult = CanActivate();
            if (activationResult != AbilityActivationResult.Success)
            {
                return activationResult;
            }

            Context = CreateContext(m_Owner, in activationTarget);
            
            IsActive = true;
            
            OnStart();
            
            return AbilityActivationResult.Success;
        }

        internal void Tick(float deltaTime)
        {
            if (IsActive)
            {
                OnTick(deltaTime);
            }
        }

        internal void SetLevel(int level)
        {
            Level = level;
        }

        internal void SetEnabled(bool isEnabled)
        {
            IsEnabled = isEnabled;
        }

        protected bool TryCommitAbility()
        {
            if (!IsActive)
            {
                throw new InvalidOperationException("Only an active Ability can Commit.");
            }
            if (HasCommitted)
            {
                throw new InvalidOperationException("Ability has already committed.");
            }

            if (CanActivate() != AbilityActivationResult.Success)
            {
                return false;
            }

            if (Config.CostEffect != null)
            {
                m_Owner.ApplyGameplayEffect(Config.CostEffect, m_Owner, Level);
            }
            if (Config.CooldownEffect != null)
            {
                m_Owner.ApplyGameplayEffect(Config.CooldownEffect, m_Owner, Level);
            }
            HasCommitted = true;
            return true;
        }

        private AbilityActivationResult CanActivate()
        {
            if (Config.CostEffect != null && !m_Owner.CanAfford(Config.CostEffect, Level))
            {
                return AbilityActivationResult.InsufficientResources;
            }
            if (Config.CooldownEffect != null && m_Owner.HasActiveGameplayEffect(Config.CooldownEffect))
            {
                return AbilityActivationResult.CooldownActive;
            }
            return AbilityActivationResult.Success;
        }

        protected bool TryEndAbility()
        {
            if (!IsActive)
            {
                return false;
            }
            End();
            return true;
        }

        protected virtual AbilityContext CreateContext(AbilitySystemComponent source, in AbilityActivationTarget activationTarget)
        {
            return new AbilityContext(Config, Level, source, in activationTarget);
        }

        protected abstract void OnStart();

        protected virtual void OnTick(float deltaTime)
        {
        }

        protected virtual void OnEnd()
        {
        }

        internal void End()
        {
            IsActive = false;
            try
            {
                OnEnd();
            }
            finally
            {
                Context = null;
                HasCommitted = false;
            }
        }

    }
}
