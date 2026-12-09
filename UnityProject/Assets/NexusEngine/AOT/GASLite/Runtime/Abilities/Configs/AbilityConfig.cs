using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameLogic.Combat.GAS
{
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    internal sealed class AbilityConfigMenuAttribute : Attribute
    {
        internal AbilityConfigMenuAttribute(string path, string description = null)
        {
            Path = path;
            Description = description;
        }

        internal string Path { get; }

        internal string Description { get; }
    }

    public abstract class AbilityConfig : ScriptableObject
    {
        [SerializeField]
        private long m_Id;

        [SerializeField]
        private string m_DebugName;

        [SerializeField]
        private int m_MaxLevel = 1;

        [SerializeReference]
        private AbilityActivationTargetConfig m_ActivationTarget = new NoneActivationTargetConfig();

        [SerializeReference]
        private AbilityFeatureConfig[] m_Features;

        [SerializeField]
        private GameplayEffectConfig m_CostEffect;

        [SerializeField]
        private GameplayEffectConfig m_CooldownEffect;

        internal long Id => m_Id;

        internal string DebugName => m_DebugName;

        internal int MaxLevel => m_MaxLevel;

        internal AbilityActivationTargetConfig ActivationTarget => m_ActivationTarget;

        internal IReadOnlyList<AbilityFeatureConfig> Features => m_Features;

        internal GameplayEffectConfig CostEffect => m_CostEffect;

        internal GameplayEffectConfig CooldownEffect => m_CooldownEffect;

        internal abstract AbilitySpec CreateSpec(AbilitySystemComponent owner, int level);
    }
}
