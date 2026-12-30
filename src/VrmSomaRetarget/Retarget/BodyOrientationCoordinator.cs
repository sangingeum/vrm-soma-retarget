using System.Numerics;
using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Retarget;

/// <summary>
/// Deterministic, opt-in upper-body and pelvis orientation coordinator operating in canonical
/// rest-normalised space (<c>Δ(b) = W_m(b) · O(b)^-1</c>). Smoothly distributes axial spine twist
/// across <c>Spine</c> / <c>Chest</c> / <c>UpperChest</c>, aligns or bounds pelvis-to-upper-body
/// yaw while preserving chest and head facing, and optionally caps head-to-chest yaw — with
/// zero heap allocations on the <see cref="ApplyBuffer"/> live path.
/// </summary>
public static class BodyOrientationCoordinator
{
    private const float DegToRad = MathF.PI / 180f;
    private const float RadToDeg = 180f / MathF.PI;
    private const float EpsilonRad = 1e-6f;

    /// <summary>
    /// Extracts the canonical horizontal facing yaw (in degrees, <c>(-180, 180]</c>) from a
    /// rest-normalised world delta <paramref name="worldDelta"/> (<c>Δ = W_m · O^-1</c>).
    /// Canonical <c>+Z</c> forward is <c>0°</c>, <c>+X</c> left is <c>+90°</c>, and <c>-X</c>
    /// right is <c>-90°</c>.
    /// </summary>
    public static float ExtractYawDegrees(Quaternion worldDelta)
        => ExtractYawRadians(worldDelta) * RadToDeg;

    /// <summary>
    /// Coordinates pelvis and upper-body orientation on a single <paramref name="pose"/>.
    /// When <paramref name="options"/> is <c>null</c> or disabled, returns <paramref name="pose"/>
    /// unchanged.
    /// </summary>
    public static Pose ApplyPose(Skeleton target, Pose pose, BodyOrientationOptions? options = null)
    {
        Guard.NotNull(target);
        Guard.NotNull(pose);

        var opts = options ?? BodyOrientationOptions.Default;
        opts.Validate();
        if (!opts.Enable)
        {
            return pose;
        }

        if (pose.LocalRotations.Length != target.Count)
        {
            throw new ArgumentException(
                $"Pose has {pose.LocalRotations.Length} joints, expected {target.Count} for skeleton '{target.Definition.Name}'.",
                nameof(pose));
        }

        var local = new Quaternion[target.Count];
        Array.Copy(pose.LocalRotations, local, local.Length);
        var world = target.WorldRotations(pose);
        if (!ApplyInPlace(target, local, world, opts))
        {
            return pose;
        }

        var coordinated = new Pose(local, pose.RootTranslation);
        return new Pose(local, pose.RootTranslation, target.JointPositions(coordinated));
    }

    /// <summary>
    /// Coordinates pelvis and upper-body orientation directly in place on a live
    /// <see cref="RuntimePoseBuffer"/> with zero heap allocations. Refreshes cached FK kinematics
    /// only when at least one joint was modified. Returns <c>true</c> if the buffer changed.
    /// </summary>
    public static bool ApplyBuffer(RuntimePoseBuffer buffer, BodyOrientationOptions? options = null)
    {
        Guard.NotNull(buffer);

        var opts = options ?? BodyOrientationOptions.Default;
        opts.Validate();
        if (!opts.Enable)
        {
            return false;
        }

        var modified = ApplyInPlace(buffer.Skeleton, buffer.LocalRotationsArray, buffer.WorldRotationsArray, opts);
        if (modified)
        {
            buffer.RefreshKinematicsInternal();
        }

        return modified;
    }

    /// <summary>
    /// Coordinates pelvis and upper-body orientation across every frame of <paramref name="poses"/>.
    /// When <paramref name="options"/> is <c>null</c> or disabled, returns <paramref name="poses"/>
    /// unchanged.
    /// </summary>
    public static IReadOnlyList<Pose> ApplyClip(
        Skeleton target,
        IReadOnlyList<Pose> poses,
        BodyOrientationOptions? options = null)
    {
        Guard.NotNull(target);
        Guard.NotNull(poses);

        if (options is null || !options.Enable)
        {
            return poses;
        }

        options.Validate();
        if (poses.Count == 0)
        {
            return Array.Empty<Pose>();
        }

        var result = new Pose[poses.Count];
        var anyChanged = false;
        for (var f = 0; f < poses.Count; f++)
        {
            var coordinated = ApplyPose(target, poses[f], options);
            if (!ReferenceEquals(coordinated, poses[f]))
            {
                anyChanged = true;
            }

            result[f] = coordinated;
        }

        return anyChanged ? QuaternionSignContinuity.Apply(result) : poses;
    }

    private static bool ApplyInPlace(
        Skeleton target,
        Quaternion[] local,
        Quaternion[] world,
        BodyOrientationOptions options)
    {
        var hipsIdx = target.RootIndex;
        if (hipsIdx < 0 || hipsIdx >= target.Count)
        {
            return false;
        }

        // Collect present spine joints in anatomical bottom-to-top order (max 3; zero heap alloc).
        Span<int> spineIndices = stackalloc int[3];
        Span<float> spineWeights = stackalloc float[3];
        var spineCount = 0;

        var spineIdx = target.IndexOf(HumanoidJoint.Spine);
        if (spineIdx >= 0)
        {
            spineIndices[spineCount] = spineIdx;
            spineWeights[spineCount] = options.SpineWeight;
            spineCount++;
        }

        var chestIdx = target.IndexOf(HumanoidJoint.Chest);
        if (chestIdx >= 0)
        {
            spineIndices[spineCount] = chestIdx;
            spineWeights[spineCount] = options.ChestWeight;
            spineCount++;
        }

        var upperChestIdx = target.IndexOf(HumanoidJoint.UpperChest);
        if (upperChestIdx >= 0)
        {
            spineIndices[spineCount] = upperChestIdx;
            spineWeights[spineCount] = options.UpperChestWeight;
            spineCount++;
        }

        var hipsWorldOld = world[hipsIdx];
        var hipsRestInv = QuaternionMath.Conjugate(target.RestWorldRotation(hipsIdx));
        var deltaHipsOld = QuaternionMath.Normalize(QuaternionMath.Multiply(hipsWorldOld, hipsRestInv));
        var hipsYawOld = ExtractYawRadians(deltaHipsOld);

        var topIdx = spineCount > 0 ? spineIndices[spineCount - 1] : hipsIdx;
        var topRest = target.RestWorldRotation(topIdx);
        var topRestInv = QuaternionMath.Conjugate(topRest);
        var deltaTopOld = QuaternionMath.Normalize(QuaternionMath.Multiply(world[topIdx], topRestInv));
        var topYawOld = ExtractYawRadians(deltaTopOld);

        var yawGap = WrapRadians(topYawOld - hipsYawOld);

        // 1. Determine pelvis yaw adjustment (in canonical +Y radians).
        var pelvisShiftRad = 0f;
        if (options.DesiredPelvisYawDegrees is { } desiredYawDeg && options.FacingBlendWeight > 0f)
        {
            var desiredRad = WrapRadians(desiredYawDeg * DegToRad);
            pelvisShiftRad = WrapRadians(desiredRad - hipsYawOld) * options.FacingBlendWeight;
        }
        else
        {
            if (options.PelvisFollowUpperBodyWeight > 0f)
            {
                pelvisShiftRad += yawGap * options.PelvisFollowUpperBodyWeight;
            }

            if (options.MaxTorsoTwistDegrees is { } maxTwistDeg)
            {
                var remainingGap = WrapRadians(yawGap - pelvisShiftRad);
                var maxTwistRad = maxTwistDeg * DegToRad;
                var absGap = MathF.Abs(remainingGap);
                if (absGap > maxTwistRad)
                {
                    pelvisShiftRad += MathF.Sign(remainingGap) * (absGap - maxTwistRad);
                }
            }
        }

        var modified = false;
        var hasPelvisShift = MathF.Abs(pelvisShiftRad) > EpsilonRad;
        var pelvisShiftRot = hasPelvisShift
            ? Quaternion.CreateFromAxisAngle(Vector3.UnitY, pelvisShiftRad)
            : Quaternion.Identity;

        // 2. Apply pelvis yaw rotation (and optionally preserve leg world orientation).
        var hipsWorldNew = hipsWorldOld;
        var deltaHipsNew = deltaHipsOld;
        if (hasPelvisShift)
        {
            var leftLegIdx = target.IndexOf(HumanoidJoint.LeftUpperLeg);
            var rightLegIdx = target.IndexOf(HumanoidJoint.RightUpperLeg);
            var leftLegWorldOld = leftLegIdx >= 0 ? world[leftLegIdx] : Quaternion.Identity;
            var rightLegWorldOld = rightLegIdx >= 0 ? world[rightLegIdx] : Quaternion.Identity;

            hipsWorldNew = QuaternionMath.Normalize(QuaternionMath.Multiply(pelvisShiftRot, hipsWorldOld));
            local[hipsIdx] = hipsWorldNew;
            deltaHipsNew = QuaternionMath.Normalize(QuaternionMath.Multiply(pelvisShiftRot, deltaHipsOld));
            modified = true;

            if (options.PreserveLegWorldOrientation)
            {
                var hipsWorldNewInv = QuaternionMath.Conjugate(hipsWorldNew);
                if (leftLegIdx >= 0 && target.ParentOf(leftLegIdx) == hipsIdx)
                {
                    local[leftLegIdx] = QuaternionMath.Normalize(QuaternionMath.Multiply(hipsWorldNewInv, leftLegWorldOld));
                }

                if (rightLegIdx >= 0 && target.ParentOf(rightLegIdx) == hipsIdx)
                {
                    local[rightLegIdx] = QuaternionMath.Normalize(QuaternionMath.Multiply(hipsWorldNewInv, rightLegWorldOld));
                }
            }
        }

        // 3. Coordinate spine chain (twist distribution and/or upper-body facing preservation).
        var deltaTopNew = options.PreserveUpperBodyFacing
            ? deltaTopOld
            : QuaternionMath.Normalize(QuaternionMath.Multiply(pelvisShiftRot, deltaTopOld));

        if (spineCount > 0 && (options.DistributeSpineTwist || (hasPelvisShift && options.PreserveUpperBodyFacing)))
        {
            Span<Quaternion> swings = stackalloc Quaternion[3];
            Span<float> origTwists = stackalloc float[3];
            var totalWeight = 0f;
            var twistSum = 0f;

            for (var k = 0; k < spineCount; k++)
            {
                var idx = spineIndices[k];
                var parentIdx = target.ParentOf(idx);
                var oParent = parentIdx >= 0 ? target.RestWorldRotation(parentIdx) : Quaternion.Identity;
                var oJoint = target.RestWorldRotation(idx);
                var nOld = QuaternionMath.Normalize(
                    QuaternionMath.Multiply(
                        QuaternionMath.Multiply(oParent, local[idx]),
                        QuaternionMath.Conjugate(oJoint)));
                DecomposeTwistY(nOld, out var swing, out var twistRad);
                swings[k] = swing;
                origTwists[k] = twistRad;
                twistSum += twistRad;
                totalWeight += spineWeights[k];
            }

            if (options.DistributeSpineTwist && totalWeight > 0f)
            {
                var targetTotalTwist = WrapRadians(twistSum - (options.PreserveUpperBodyFacing ? pelvisShiftRad : 0f));

                // Check whether any spine joint actually needs redistribution or counter-rotation.
                var needsSpineUpdate = hasPelvisShift;
                if (!needsSpineUpdate)
                {
                    for (var k = 0; k < spineCount; k++)
                    {
                        var desiredShare = targetTotalTwist * (spineWeights[k] / totalWeight);
                        if (MathF.Abs(WrapRadians(origTwists[k] - desiredShare)) > EpsilonRad)
                        {
                            needsSpineUpdate = true;
                            break;
                        }
                    }
                }

                if (needsSpineUpdate)
                {
                    var runningDelta = deltaHipsNew;
                    for (var k = 0; k < spineCount; k++)
                    {
                        var idx = spineIndices[k];
                        var parentIdx = target.ParentOf(idx);
                        var oParent = parentIdx >= 0 ? target.RestWorldRotation(parentIdx) : Quaternion.Identity;
                        var oJoint = target.RestWorldRotation(idx);

                        Quaternion nNew;
                        if (k < spineCount - 1)
                        {
                            var shareRad = targetTotalTwist * (spineWeights[k] / totalWeight);
                            var twistQ = Quaternion.CreateFromAxisAngle(Vector3.UnitY, shareRad);
                            nNew = QuaternionMath.Normalize(QuaternionMath.Multiply(swings[k], twistQ));
                            runningDelta = QuaternionMath.Normalize(QuaternionMath.Multiply(runningDelta, nNew));
                        }
                        else
                        {
                            // Top spine joint closes the exact deltaTopNew, guaranteeing 0 deg
                            // world-orientation drift on UpperChest, Neck, Head, and shoulders even
                            // when swing + twist do not commute.
                            nNew = QuaternionMath.Normalize(QuaternionMath.Multiply(QuaternionMath.Conjugate(runningDelta), deltaTopNew));
                            runningDelta = deltaTopNew;
                        }

                        var newLocal = QuaternionMath.Normalize(
                            QuaternionMath.Multiply(
                                QuaternionMath.Multiply(QuaternionMath.Conjugate(oParent), nNew),
                                oJoint));
                        local[idx] = newLocal;
                    }

                    modified = true;
                }
            }
            else if (hasPelvisShift && options.PreserveUpperBodyFacing)
            {
                // Keep original per-joint spine twist proportions while counter-rotating the first
                // spine joint so upper-body world orientation stays exact.
                var idx0 = spineIndices[0];
                var parentIdx = target.ParentOf(idx0);
                var oParent = parentIdx >= 0 ? target.RestWorldRotation(parentIdx) : Quaternion.Identity;
                var oJoint = target.RestWorldRotation(idx0);
                var n0Old = QuaternionMath.Normalize(
                    QuaternionMath.Multiply(
                        QuaternionMath.Multiply(oParent, local[idx0]),
                        QuaternionMath.Conjugate(oJoint)));
                var n0New = QuaternionMath.Normalize(QuaternionMath.Multiply(QuaternionMath.Conjugate(pelvisShiftRot), n0Old));
                local[idx0] = QuaternionMath.Normalize(
                    QuaternionMath.Multiply(
                        QuaternionMath.Multiply(QuaternionMath.Conjugate(oParent), n0New),
                        oJoint));
                modified = true;
            }
        }

        // 4. Optional head-to-chest axial yaw cap (splits clamping cleanly across Neck + Head).
        if (options.MaxHeadYawFromChestDegrees is { } maxHeadDeg)
        {
            var headIdx = target.IndexOf(HumanoidJoint.Head);
            if (headIdx >= 0)
            {
                var neckIdx = target.IndexOf(HumanoidJoint.Neck);
                var topWorldNew = QuaternionMath.Normalize(QuaternionMath.Multiply(deltaTopNew, topRest));

                // Reconstruct current head world orientation under topWorldNew without allocating.
                var headWorldCur = ComputeWorldFromAncestor(target, local, topIdx, topWorldNew, headIdx);
                var deltaHeadCur = QuaternionMath.Normalize(
                    QuaternionMath.Multiply(headWorldCur, QuaternionMath.Conjugate(target.RestWorldRotation(headIdx))));
                var relHead = QuaternionMath.Normalize(
                    QuaternionMath.Multiply(QuaternionMath.Conjugate(deltaTopNew), deltaHeadCur));
                DecomposeTwistY(relHead, out _, out var headYawRad);
                var maxHeadRad = maxHeadDeg * DegToRad;
                var absHeadYaw = MathF.Abs(headYawRad);
                if (absHeadYaw > maxHeadRad + EpsilonRad)
                {
                    var clampedYaw = MathF.Sign(headYawRad) * maxHeadRad;
                    var correctionRad = clampedYaw - headYawRad;
                    var hasNeck = neckIdx >= 0 && IsDescendantOf(target, neckIdx, topIdx) && IsDescendantOf(target, headIdx, neckIdx);
                    if (hasNeck)
                    {
                        var halfRot = Quaternion.CreateFromAxisAngle(Vector3.UnitY, correctionRad * 0.5f);
                        ApplyCanonicalTwistCorrection(target, local, neckIdx, halfRot);
                        ApplyCanonicalTwistCorrection(target, local, headIdx, halfRot);
                    }
                    else
                    {
                        var fullRot = Quaternion.CreateFromAxisAngle(Vector3.UnitY, correctionRad);
                        ApplyCanonicalTwistCorrection(target, local, headIdx, fullRot);
                    }

                    modified = true;
                }
            }
        }

        return modified;
    }

    private static void ApplyCanonicalTwistCorrection(
        Skeleton target,
        Quaternion[] local,
        int jointIdx,
        Quaternion twistCorrectionY)
    {
        var parentIdx = target.ParentOf(jointIdx);
        var oParent = parentIdx >= 0 ? target.RestWorldRotation(parentIdx) : Quaternion.Identity;
        var oJoint = target.RestWorldRotation(jointIdx);
        var nCur = QuaternionMath.Normalize(
            QuaternionMath.Multiply(
                QuaternionMath.Multiply(oParent, local[jointIdx]),
                QuaternionMath.Conjugate(oJoint)));
        var nNew = QuaternionMath.Normalize(QuaternionMath.Multiply(nCur, twistCorrectionY));
        local[jointIdx] = QuaternionMath.Normalize(
            QuaternionMath.Multiply(
                QuaternionMath.Multiply(QuaternionMath.Conjugate(oParent), nNew),
                oJoint));
    }

    private static Quaternion ComputeWorldFromAncestor(
        Skeleton target,
        Quaternion[] local,
        int ancestorIdx,
        Quaternion ancestorWorld,
        int descendantIdx)
    {
        // Walk up from descendantIdx to ancestorIdx (depth <= 4; stack-only, zero heap alloc).
        Span<int> path = stackalloc int[8];
        var depth = 0;
        var cur = descendantIdx;
        while (cur >= 0 && cur != ancestorIdx && depth < path.Length)
        {
            path[depth++] = cur;
            cur = target.ParentOf(cur);
        }

        var w = ancestorWorld;
        for (var i = depth - 1; i >= 0; i--)
        {
            w = QuaternionMath.Normalize(QuaternionMath.Multiply(w, local[path[i]]));
        }

        return w;
    }

    private static bool IsDescendantOf(Skeleton target, int nodeIdx, int ancestorIdx)
    {
        var cur = target.ParentOf(nodeIdx);
        while (cur >= 0)
        {
            if (cur == ancestorIdx)
            {
                return true;
            }

            cur = target.ParentOf(cur);
        }

        return false;
    }

    private static float ExtractYawRadians(Quaternion worldDelta)
    {
        var q = QuaternionMath.Normalize(worldDelta);
        var forward = QuaternionMath.Rotate(Vector3.UnitZ, q);
        var horizSq = (forward.X * forward.X) + (forward.Z * forward.Z);
        if (horizSq > 1e-6f)
        {
            return MathF.Atan2(forward.X, forward.Z);
        }

        DecomposeTwistY(q, out _, out var twistRad);
        return twistRad;
    }

    private static void DecomposeTwistY(Quaternion q, out Quaternion swing, out float twistRad)
    {
        var n = QuaternionMath.Normalize(q);
        if (n.W < 0f)
        {
            n = Quaternion.Negate(n);
        }

        var py = n.Y;
        var pw = n.W;
        var normSq = (py * py) + (pw * pw);
        if (normSq < 1e-12f)
        {
            swing = n;
            twistRad = 0f;
            return;
        }

        var invNorm = 1f / MathF.Sqrt(normSq);
        var twist = new Quaternion(0f, py * invNorm, 0f, pw * invNorm);
        twistRad = WrapRadians(2f * MathF.Atan2(twist.Y, twist.W));
        swing = QuaternionMath.Normalize(QuaternionMath.Multiply(n, QuaternionMath.Conjugate(twist)));
    }

    private static float WrapRadians(float radians)
    {
        while (radians > MathF.PI)
        {
            radians -= 2f * MathF.PI;
        }

        while (radians <= -MathF.PI)
        {
            radians += 2f * MathF.PI;
        }

        return radians;
    }
}
