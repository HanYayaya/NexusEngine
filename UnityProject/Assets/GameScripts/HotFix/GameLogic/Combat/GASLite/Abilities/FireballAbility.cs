using System;

namespace GameLogic.Combat.GAS
{
    /// <summary>
    /// 最小火球术：立即完成 Commit，并对固定目标施加一次 Health 伤害。
    /// 目标解析暂时由测试工厂直接注入，后续替换为 Targeting 模块。
    /// </summary>
    internal sealed class FireballAbilityExecutionFactory : IAbilityExecutionFactory
    {
        private readonly Func<AbilitySystemComponent> m_TargetResolver;
        private readonly GameplayEffectDefinition m_DamageEffect;
        private readonly float m_CastTime;

        internal FireballAbilityExecutionFactory(
            Func<AbilitySystemComponent> targetResolver,
            GameplayEffectDefinition damageEffect,
            float castTime)
        {
            m_TargetResolver = targetResolver ?? throw new ArgumentNullException(nameof(targetResolver));
            m_DamageEffect = damageEffect ?? throw new ArgumentNullException(nameof(damageEffect));
            if (castTime < 0f || float.IsNaN(castTime) || float.IsInfinity(castTime))
            {
                throw new ArgumentOutOfRangeException(nameof(castTime));
            }
            m_CastTime = castTime;
        }

        public bool TryCreate(
            in AbilityExecutionCreationContext context,
            out AbilityExecution execution)
        {
            execution = new FireballAbilityExecution(
                context,
                m_TargetResolver,
                m_DamageEffect,
                m_CastTime);
            return true;
        }
    }

    internal sealed class FireballAbilityExecution : AbilityExecution
    {
        private readonly Func<AbilitySystemComponent> m_TargetResolver;
        private readonly GameplayEffectDefinition m_DamageEffect;
        private readonly float m_CastTime;
        private AbilitySystemComponent m_Target;
        private float m_Elapsed;
        private bool m_HasResolvedTarget;

        internal FireballAbilityExecution(
            in AbilityExecutionCreationContext context,
            Func<AbilitySystemComponent> targetResolver,
            GameplayEffectDefinition damageEffect,
            float castTime)
            : base(context)
        {
            m_TargetResolver = targetResolver;
            m_DamageEffect = damageEffect;
            m_CastTime = castTime;
        }

        protected override void OnStart()
        {
            m_Target = m_TargetResolver();
            if (m_Target == null || !m_Target.IsActive)
            {
                TryEndAbility(AbilityEndReason.InvalidTarget);
                return;
            }

            m_HasResolvedTarget = true;
            m_Elapsed = 0f;
            if (m_CastTime <= 0f)
            {
                CompleteCast();
            }
        }

        protected override void OnTick(float deltaTime)
        {
            if (!m_HasResolvedTarget || State != AbilityExecutionState.Running)
            {
                return;
            }

            m_Elapsed += deltaTime;
            if (m_Elapsed >= m_CastTime)
            {
                CompleteCast();
            }
        }

        private void CompleteCast()
        {
            AbilityCommitError commitError = TryCommitAbility();
            if (commitError != AbilityCommitError.None)
            {
                TryEndAbility(AbilityEndReason.InternalError);
                return;
            }

            try
            {
                ApplyGameplayEffectToTarget(m_Target, m_DamageEffect);
                TryEndAbility(AbilityEndReason.Completed);
            }
            catch (Exception exception)
            {
                TEngine.Log.Error($"Fireball damage application failed: {exception}");
                TryEndAbility(AbilityEndReason.InternalError);
            }
        }
    }
}
