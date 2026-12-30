namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Opt-in options for upper-body and pelvis orientation coordination
/// (<see cref="BodyOrientationCoordinator"/>). Coordinates axial twist across the spine chain
/// (<c>Spine</c>, <c>Chest</c>, <c>UpperChest</c>), optionally aligns or caps pelvis-to-chest
/// yaw disagreement while preserving upper-body facing, and optionally bounds head-to-chest yaw.
/// </summary>
public sealed class BodyOrientationOptions
{
    /// <summary>
    /// Default enabled options: distributes axial spine twist smoothly across the present spine
    /// joints (<c>0.25 / 0.40 / 0.35</c> lumbar-to-thoracic weights) while preserving exact hips,
    /// upper-chest, and head world orientations.
    /// </summary>
    public static BodyOrientationOptions Default { get; } = new();

    /// <summary>
    /// Master switch for body-orientation coordination. When <see cref="BodyOrientationOptions"/>
    /// is <c>null</c> or <c>Enable</c> is <c>false</c>, poses are returned bit-identical. Defaults
    /// to <c>true</c> on constructed instances.
    /// </summary>
    public bool Enable { get; init; } = true;

    /// <summary>
    /// When <c>true</c> (default), redistributes the total pelvis-to-top-spine axial yaw twist
    /// across the present spine joints (<c>Spine</c>, <c>Chest</c>, <c>UpperChest</c>) using
    /// <see cref="SpineWeight"/>, <see cref="ChestWeight"/>, and <see cref="UpperChestWeight"/>
    /// (normalized over whichever joints exist on the skeleton) while preserving exact world
    /// orientation of the top spine joint and head.
    /// </summary>
    public bool DistributeSpineTwist { get; init; } = true;

    /// <summary>
    /// Relative share of axial torso twist assigned to <c>Spine</c> (lumbar region, <c>&gt;= 0</c>).
    /// Normalized with <see cref="ChestWeight"/> and <see cref="UpperChestWeight"/> over the
    /// spine joints present on the target skeleton. Defaults to <c>0.25</c>.
    /// </summary>
    public float SpineWeight { get; init; } = 0.25f;

    /// <summary>
    /// Relative share of axial torso twist assigned to <c>Chest</c> (lower thoracic region,
    /// <c>&gt;= 0</c>). Defaults to <c>0.40</c>.
    /// </summary>
    public float ChestWeight { get; init; } = 0.40f;

    /// <summary>
    /// Relative share of axial torso twist assigned to <c>UpperChest</c> (upper thoracic region,
    /// <c>&gt;= 0</c>). Ignored on rigs without <c>UpperChest</c> (remaining weights re-normalize).
    /// Defaults to <c>0.35</c>.
    /// </summary>
    public float UpperChestWeight { get; init; } = 0.35f;

    /// <summary>
    /// Fraction in <c>[0, 1]</c> of the pelvis-to-upper-body yaw difference that the pelvis turns
    /// to follow the upper body (<c>0</c> = keep original pelvis yaw, <c>1</c> = align pelvis yaw
    /// with upper-body yaw). When <see cref="PreserveUpperBodyFacing"/> is <c>true</c>, the chest
    /// and head keep their original world facing. Defaults to <c>0</c>.
    /// </summary>
    public float PelvisFollowUpperBodyWeight { get; init; }

    /// <summary>
    /// Optional maximum allowed axial yaw angle (in degrees, <c>[0, 180]</c>) between pelvis and
    /// top spine joint. When exceeded, the pelvis turns by the excess yaw toward the upper body
    /// so the spine never twists beyond this cap while preserving upper-body world facing.
    /// <c>null</c> (default) disables the cap.
    /// </summary>
    public float? MaxTorsoTwistDegrees { get; init; }

    /// <summary>
    /// Optional target pelvis facing yaw in degrees about canonical <c>+Y</c> (<c>0</c> = <c>+Z</c>
    /// forward, <c>+90</c> = <c>+X</c> left). Blended by <see cref="FacingBlendWeight"/>.
    /// <c>null</c> (default) keeps the clip's own pelvis facing.
    /// </summary>
    public float? DesiredPelvisYawDegrees { get; init; }

    /// <summary>
    /// Blend weight in <c>[0, 1]</c> applied when turning the pelvis toward
    /// <see cref="DesiredPelvisYawDegrees"/>. Defaults to <c>1.0</c>.
    /// </summary>
    public float FacingBlendWeight { get; init; } = 1.0f;

    /// <summary>
    /// When <c>true</c> (default), any pelvis yaw adjustment preserves the upper body's
    /// (top spine joint, neck, head, shoulders) original world facing by absorbing the yaw
    /// counter-rotation smoothly through the spine chain. When <c>false</c>, the upper body
    /// turns together with the pelvis.
    /// </summary>
    public bool PreserveUpperBodyFacing { get; init; } = true;

    /// <summary>
    /// When <c>true</c>, counter-rotates <c>LeftUpperLeg</c> and <c>RightUpperLeg</c> whenever
    /// pelvis yaw changes so the legs keep their original world orientation (useful when feet are
    /// planted on the ground). When <c>false</c> (default), the legs turn naturally with the pelvis.
    /// </summary>
    public bool PreserveLegWorldOrientation { get; init; }

    /// <summary>
    /// Optional maximum allowed axial yaw angle (in degrees, <c>[0, 180]</c>) of the head relative
    /// to the top spine joint. When exceeded, the excess yaw is clamped across the neck/head chain.
    /// <c>null</c> (default) leaves neck and head untouched.
    /// </summary>
    public float? MaxHeadYawFromChestDegrees { get; init; }

    internal void Validate()
    {
        ValidateNonNegative(SpineWeight, nameof(SpineWeight));
        ValidateNonNegative(ChestWeight, nameof(ChestWeight));
        ValidateNonNegative(UpperChestWeight, nameof(UpperChestWeight));
        if (DistributeSpineTwist && !(SpineWeight + ChestWeight + UpperChestWeight > 0f))
        {
            throw new ArgumentException("At least one spine twist weight must be positive when DistributeSpineTwist is true.");
        }

        ValidateUnit(PelvisFollowUpperBodyWeight, nameof(PelvisFollowUpperBodyWeight));
        ValidateUnit(FacingBlendWeight, nameof(FacingBlendWeight));

        if (MaxTorsoTwistDegrees is { } maxTwist && (!float.IsFinite(maxTwist) || maxTwist < 0f || maxTwist > 180f))
        {
            throw new ArgumentOutOfRangeException(nameof(MaxTorsoTwistDegrees), maxTwist, "MaxTorsoTwistDegrees must lie in [0, 180].");
        }

        if (DesiredPelvisYawDegrees is { } desiredYaw && !float.IsFinite(desiredYaw))
        {
            throw new ArgumentOutOfRangeException(nameof(DesiredPelvisYawDegrees), desiredYaw, "DesiredPelvisYawDegrees must be finite.");
        }

        if (MaxHeadYawFromChestDegrees is { } maxHead && (!float.IsFinite(maxHead) || maxHead < 0f || maxHead > 180f))
        {
            throw new ArgumentOutOfRangeException(nameof(MaxHeadYawFromChestDegrees), maxHead, "MaxHeadYawFromChestDegrees must lie in [0, 180].");
        }
    }

    private static void ValidateNonNegative(float value, string paramName)
    {
        if (!float.IsFinite(value) || value < 0f)
        {
            throw new ArgumentOutOfRangeException(paramName, value, $"{paramName} must be finite and non-negative.");
        }
    }

    private static void ValidateUnit(float value, string paramName)
    {
        if (!float.IsFinite(value) || value < 0f || value > 1f)
        {
            throw new ArgumentOutOfRangeException(paramName, value, $"{paramName} must be finite and in [0, 1].");
        }
    }
}
