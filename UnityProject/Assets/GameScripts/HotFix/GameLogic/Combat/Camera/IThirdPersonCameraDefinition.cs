using UnityEngine;

namespace GameLogic
{
    internal interface IThirdPersonCameraDefinition
    {
        Vector3 CameraTargetOffset { get; }

        float HorizontalSensitivity { get; }

        float VerticalSensitivity { get; }

        float InitialDistance { get; }

        float MinimumDistance { get; }

        float MaximumDistance { get; }

        float ZoomStep { get; }

        float InitialVerticalAxis { get; }

        float FollowDamping { get; }
    }
}
