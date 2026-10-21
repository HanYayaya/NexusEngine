using System;
using UnityEngine;

namespace GameLogic.Combat.GAS
{
    internal enum AbilityDirectionMode
    {
        Spatial = 0,
        Planar = 1,
    }

    [Serializable]
    internal abstract class AbilityActivationTargetConfig
    {
        internal abstract bool TryResolve(AbilitySystemComponent owner, in AbilityActivationTarget selectedTarget, out AbilityActivationTarget activationTarget);
    }

    [Serializable]
    [AbilityConfigMenu("Basic/None", "Activates without selecting a target.")]
    internal sealed class NoneActivationTargetConfig : AbilityActivationTargetConfig
    {
        internal override bool TryResolve(AbilitySystemComponent owner, in AbilityActivationTarget selectedTarget, out AbilityActivationTarget activationTarget)
        {
            activationTarget = AbilityActivationTarget.None;
            return true;
        }
    }

    [Serializable]
    [AbilityConfigMenu("Basic/Self", "Uses the activating Ability System Component as the target.")]
    internal sealed class SelfActivationTargetConfig : AbilityActivationTargetConfig
    {
        internal override bool TryResolve(AbilitySystemComponent owner, in AbilityActivationTarget selectedTarget, out AbilityActivationTarget activationTarget)
        {
            activationTarget = AbilityActivationTarget.FromEntity(owner);
            return true;
        }
    }

    [Serializable]
    [AbilityConfigMenu("Selected/Entity", "Uses an entity selected before activation.")]
    internal sealed class SelectedEntityActivationTargetConfig : AbilityActivationTargetConfig
    {
        [SerializeField]
        [Min(0f)]
        [Tooltip("Maximum selection distance from the source. Zero means unlimited.")]
        private float m_MaxDistance;

        internal float MaxDistance => m_MaxDistance;

        internal override bool TryResolve(AbilitySystemComponent owner, in AbilityActivationTarget selectedTarget, out AbilityActivationTarget activationTarget)
        {
            if (selectedTarget.Type != AbilityActivationTargetType.Entity || selectedTarget.Entity == null || !selectedTarget.Entity.IsActive)
            {
                activationTarget = default;
                return false;
            }

            activationTarget = selectedTarget;
            return true;
        }
    }

    [Serializable]
    [AbilityConfigMenu("Selected/Position", "Uses a world position selected before activation.")]
    internal sealed class SelectedPositionActivationTargetConfig : AbilityActivationTargetConfig
    {
        [SerializeField]
        [Min(0f)]
        [Tooltip("Maximum selection distance from the source. Zero means unlimited.")]
        private float m_MaxDistance;

        internal float MaxDistance => m_MaxDistance;

        internal override bool TryResolve(AbilitySystemComponent owner, in AbilityActivationTarget selectedTarget, out AbilityActivationTarget activationTarget)
        {
            if (selectedTarget.Type != AbilityActivationTargetType.Position)
            {
                activationTarget = default;
                return false;
            }

            activationTarget = selectedTarget;
            return true;
        }
    }

    [Serializable]
    [AbilityConfigMenu("Selected/Direction", "Uses a direction selected before activation.")]
    internal sealed class SelectedDirectionActivationTargetConfig : AbilityActivationTargetConfig
    {
        [SerializeField]
        [Tooltip("Controls whether the selected direction may include a vertical component.")]
        private AbilityDirectionMode m_DirectionMode =
            AbilityDirectionMode.Spatial;

        internal AbilityDirectionMode DirectionMode => m_DirectionMode;

        internal override bool TryResolve(AbilitySystemComponent owner, in AbilityActivationTarget selectedTarget, out AbilityActivationTarget activationTarget)
        {
            if (selectedTarget.Type != AbilityActivationTargetType.Direction)
            {
                activationTarget = default;
                return false;
            }

            Vector3 direction = selectedTarget.Direction;
            if (m_DirectionMode == AbilityDirectionMode.Planar)
            {
                direction.y = 0f;
            }
            if (direction.sqrMagnitude <= 0f)
            {
                activationTarget = default;
                return false;
            }

            activationTarget = AbilityActivationTarget.FromDirection(direction);
            return true;
        }
    }
}
