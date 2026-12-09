using System;

namespace GameLogic.Combat.GAS
{
    internal sealed class ActiveGameplayEffect
    {
        private readonly AttributeModifier[] m_Modifiers;
        private readonly GameplayTagGrant[] m_TagGrants;

        internal ActiveGameplayEffect(GameplayEffectConfig config, AttributeModifier[] modifiers, GameplayTagGrant[] tagGrants)
        {
            Config = config;
            m_Modifiers = modifiers ?? Array.Empty<AttributeModifier>();
            m_TagGrants = tagGrants ?? Array.Empty<GameplayTagGrant>();
        }

        internal GameplayEffectConfig Config { get; }

        internal float ElapsedTime { get; private set; }

        internal int ModifierCount => m_Modifiers.Length;

        internal int TagGrantCount => m_TagGrants.Length;

        internal bool Tick(float deltaTime)
        {
            if (Config.DurationPolicy != GameplayEffectDurationPolicy.Duration || deltaTime <= 0f)
            {
                return false;
            }

            double elapsed = (double)ElapsedTime + deltaTime;
            ElapsedTime = elapsed >= Config.Duration ? Config.Duration : (float)elapsed;
            return ElapsedTime >= Config.Duration;
        }

        internal AttributeModifier GetModifier(int index)
        {
            return m_Modifiers[index];
        }

        internal GameplayTagGrant GetTagGrant(int index)
        {
            return m_TagGrants[index];
        }
    }
}
