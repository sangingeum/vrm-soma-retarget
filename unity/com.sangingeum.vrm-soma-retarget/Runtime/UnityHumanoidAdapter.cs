using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Retarget;
using CanonicalPose = VrmSomaRetarget.Canonical.Pose;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace VrmSomaRetarget.Unity
{
    /// <summary>
    /// Configuration options for building a canonical humanoid rig from a Unity Humanoid
    /// <see cref="Animator"/> or <see cref="HumanBodyBones"/> transform map.
    /// </summary>
    public sealed class UnityHumanoidOptions
    {
        /// <summary>Default Unity Humanoid adapter options (T-pose limb normalization enabled at 10 deg; all 15 required bones enforced).</summary>
        public static UnityHumanoidOptions Default { get; } = new UnityHumanoidOptions();

        /// <summary>
        /// When <c>true</c>, limbs resting more than <see cref="RestPoseThresholdDegrees"/> from
        /// canonical T-pose are normalized into T-pose in the canonical skeleton (matching
        /// <c>VrmAdapter</c> and <c>MixamoAdapter</c>). Default: <c>true</c>.
        /// </summary>
        public bool NormalizeRestPose { get; set; } = true;

        /// <summary>
        /// Deviation threshold in degrees above which limb T-pose normalization triggers.
        /// Default: <c>10.0</c> degrees.
        /// </summary>
        public float RestPoseThresholdDegrees { get; set; } = 10.0f;

        /// <summary>
        /// When <c>true</c> (default), all 15 standard humanoid bones (<see cref="HumanoidBoneMap.RequiredUnityBones"/>)
        /// must be present for <see cref="UnityHumanoidRig.IsValid"/> to be <c>true</c>. When
        /// <c>false</c>, only <c>Hips</c> is strictly required while missing standard bones are
        /// still reported through diagnostics.
        /// </summary>
        public bool RequireAllStandardBones { get; set; } = true;
    }

    /// <summary>
    /// Cached per-character binding between a Unity Humanoid character (<see cref="Animator"/> or
    /// <see cref="HumanBodyBones"/> transform hierarchy) and its canonical <see cref="Skeleton"/>
    /// and rest pose.
    /// </summary>
    /// <remarks>
    /// Built once per character by <see cref="UnityHumanoidAdapter"/> so rest transforms, parent
    /// topology, and canonical joint mappings are cached and reused across frames without
    /// rebuilding the skeleton or calling <c>Animator.GetBoneTransform</c> per frame.
    /// </remarks>
    public sealed class UnityHumanoidRig
    {
        internal UnityHumanoidRig(
            string name,
            Skeleton skeleton,
            CanonicalPose cachedRestPose,
            Transform rootTransform,
            HumanoidBoneBinding boneBinding,
            IReadOnlyDictionary<HumanBodyBones, Transform> boundBones,
            IReadOnlyList<HumanBodyBones> missingRequiredBones,
            IReadOnlyList<HumanBodyBones> missingOptionalBodyBones,
            IReadOnlyList<Diagnostic> diagnostics,
            Transform[] bonesByCanonicalIndex,
            bool restPoseWasNormalized)
        {
            Name = name;
            Skeleton = skeleton;
            CachedRestPose = cachedRestPose;
            RootTransform = rootTransform;
            BoneBinding = boneBinding;
            BoundBones = boundBones;
            MissingRequiredBones = missingRequiredBones;
            MissingOptionalBodyBones = missingOptionalBodyBones;
            Diagnostics = diagnostics;
            BonesByCanonicalIndex = bonesByCanonicalIndex;
            RestPoseWasNormalized = restPoseWasNormalized;

            var count = skeleton != null ? skeleton.Count : 0;
            ScratchWorldRotations = count > 0 ? new NumQuaternion[count] : Array.Empty<NumQuaternion>();
            ScratchLocalRotations = count > 0 ? new NumQuaternion[count] : Array.Empty<NumQuaternion>();
        }

        /// <summary>Human-readable character or rig name.</summary>
        public string Name { get; }

        /// <summary>Whether the rig passed hierarchy and bone validation and is ready to read/apply poses.</summary>
        public bool IsValid => Skeleton != null;

        /// <summary>Canonical glTF right-handed humanoid skeleton extracted from the Unity rig, or null when invalid.</summary>
        public Skeleton Skeleton { get; }

        /// <summary>Cached canonical rest pose computed once at build time, or null when invalid.</summary>
        public CanonicalPose CachedRestPose { get; }

        /// <summary>Optional character root transform used as the character-local frame for reading and applying poses.</summary>
        public Transform RootTransform { get; }

        /// <summary>Pre-bound <see cref="HumanoidBoneBinding"/> reusing the same Unity bone transforms for <see cref="UnityCharacterProfile"/> / <see cref="SomaClipPlayerBehaviour"/>.</summary>
        public HumanoidBoneBinding BoneBinding { get; }

        /// <summary>Every mapped Unity <see cref="HumanBodyBones"/> resolved to a non-null <see cref="Transform"/>.</summary>
        public IReadOnlyDictionary<HumanBodyBones, Transform> BoundBones { get; }

        /// <summary>Required humanoid bones (<see cref="HumanoidBoneMap.RequiredUnityBones"/>) that were missing at bind time.</summary>
        public IReadOnlyList<HumanBodyBones> MissingRequiredBones { get; }

        /// <summary>Optional body bones (<see cref="HumanoidBoneMap.OptionalBodyUnityBones"/>) that were absent at bind time.</summary>
        public IReadOnlyList<HumanBodyBones> MissingOptionalBodyBones { get; }

        /// <summary>Diagnostics recorded while inspecting and building this Unity Humanoid rig.</summary>
        public IReadOnlyList<Diagnostic> Diagnostics { get; }

        /// <summary>Whether any limb was adjusted from a non-T-pose rest orientation into canonical T-pose.</summary>
        public bool RestPoseWasNormalized { get; }

        /// <summary>Number of canonical humanoid joints in <see cref="Skeleton"/> (0 if invalid).</summary>
        public int JointCount => Skeleton != null ? Skeleton.Count : 0;

        /// <summary>Estimated character height in metres (0 if invalid).</summary>
        public float HeightMetres => Skeleton != null ? Skeleton.Definition.Height : 0f;

        /// <summary>Rest hips height above ground in metres (0 if invalid).</summary>
        public float HipHeightMetres => Skeleton != null ? Skeleton.HipHeight : 0f;

        internal Transform[] BonesByCanonicalIndex { get; }
        internal NumQuaternion[] ScratchWorldRotations { get; }
        internal NumQuaternion[] ScratchLocalRotations { get; }

        /// <summary>Looks up the bound Unity <see cref="Transform"/> for <paramref name="unityBone"/>.</summary>
        public bool TryGetTransform(HumanBodyBones unityBone, out Transform boneTransform)
        {
            return BoundBones.TryGetValue(unityBone, out boneTransform);
        }

        /// <summary>Looks up the bound Unity <see cref="Transform"/> for canonical <paramref name="joint"/>.</summary>
        public bool TryGetTransform(HumanoidJoint joint, out Transform boneTransform)
        {
            if (HumanoidBoneMap.TryToUnityBone(joint, out var unityBone))
            {
                return BoundBones.TryGetValue(unityBone, out boneTransform);
            }

            boneTransform = null;
            return false;
        }

        /// <summary>Reads the rig's current live Unity transforms into a canonical <see cref="CanonicalPose"/>.</summary>
        public CanonicalPose ReadPose(bool includeJointPositions = false, RuntimeDiagnosticsCollector diagnostics = null)
        {
            return UnityHumanoidAdapter.ReadPose(this, includeJointPositions, diagnostics);
        }

        /// <summary>Reads the rig's current live Unity transforms into an existing <see cref="RuntimePoseBuffer"/>.</summary>
        public bool ReadPoseInto(
            RuntimePoseBuffer buffer,
            float sampleTime = 0f,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            return UnityHumanoidAdapter.ReadPoseInto(this, buffer, sampleTime, diagnostics);
        }

        /// <summary>Applies a canonical <see cref="CanonicalPose"/> onto this Unity Humanoid rig.</summary>
        public int ApplyPose(CanonicalPose pose, RuntimeDiagnosticsCollector diagnostics = null)
        {
            return UnityHumanoidAdapter.ApplyPose(this, pose, diagnostics);
        }

        /// <summary>Applies a <see cref="RuntimePoseBuffer"/> onto this Unity Humanoid rig with zero allocations.</summary>
        public int ApplyBuffer(RuntimePoseBuffer buffer, RuntimeDiagnosticsCollector diagnostics = null)
        {
            return UnityHumanoidAdapter.ApplyBuffer(this, buffer, diagnostics);
        }

        /// <summary>
        /// Creates a <see cref="UnityCharacterProfile"/> directly from this Unity Humanoid rig
        /// (no <c>.vrm</c> file required), ready for <see cref="SomaClipPlayerBehaviour.BindProfile"/>,
        /// <see cref="RuntimeClipPlayer"/>, and <see cref="RuntimeClipCrossfader"/>.
        /// </summary>
        public UnityCharacterProfile CreateCharacterProfile(
            CharacterRetargetConfig config = null,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            if (!IsValid)
            {
                throw new InvalidOperationException(
                    "Cannot create a UnityCharacterProfile from an invalid UnityHumanoidRig '" + Name + "'.");
            }

            var profile = new CharacterRetargetProfile(Name, Skeleton, config);
            return new UnityCharacterProfile(profile, BoneBinding, RootTransform, diagnostics);
        }
    }

    /// <summary>
    /// Unity-side counterpart to <c>VrmAdapter</c> and <c>MixamoAdapter</c>: converts a Unity
    /// Humanoid <see cref="Animator"/> (or any <see cref="HumanBodyBones"/> transform hierarchy)
    /// into a cached canonical <see cref="UnityHumanoidRig"/>, reads live Unity poses into the
    /// canonical right-handed glTF model, and applies canonical poses or
    /// <see cref="RuntimePoseBuffer"/>s back onto Unity transforms.
    /// </summary>
    /// <remarks>
    /// Reuses <see cref="HumanoidBoneMap"/> (all 55 <see cref="HumanBodyBones"/>),
    /// <see cref="UnityCoordinateBridge"/> (left-handed Unity &lt;-&gt; right-handed glTF
    /// conversion), and <see cref="HumanoidBoneBinding"/> without duplicating bone tables or
    /// adding any UniVRM dependency.
    /// </remarks>
    public static class UnityHumanoidAdapter
    {
        private static readonly (HumanoidJoint Joint, HumanoidJoint Child, NumVector3 Canonical)[] LimbSegments =
        {
            (HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftLowerArm, NumVector3.UnitX),
            (HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftHand, NumVector3.UnitX),
            (HumanoidJoint.RightUpperArm, HumanoidJoint.RightLowerArm, -NumVector3.UnitX),
            (HumanoidJoint.RightLowerArm, HumanoidJoint.RightHand, -NumVector3.UnitX),
            (HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg, -NumVector3.UnitY),
            (HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot, -NumVector3.UnitY),
            (HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg, -NumVector3.UnitY),
            (HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot, -NumVector3.UnitY),
        };

        private static readonly Dictionary<HumanoidJoint, HumanoidJoint> CanonicalParents = BuildCanonicalParents();

        /// <summary>
        /// Inspects a Unity Humanoid <see cref="Animator"/> in its rest pose, caches its canonical
        /// <see cref="Skeleton"/> and rest transforms, and returns a <see cref="UnityHumanoidRig"/>.
        /// </summary>
        public static UnityHumanoidRig FromAnimator(
            Animator animator,
            UnityHumanoidOptions options = null,
            Transform rootTransform = null,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            if (animator == null)
            {
                throw new ArgumentNullException(nameof(animator));
            }

            var name = !string.IsNullOrWhiteSpace(animator.name) ? animator.name : "UnityHumanoid";
            var effectiveRoot = rootTransform != null ? rootTransform : animator.transform;

            if (!animator.isHuman)
            {
                var diagList = new List<Diagnostic>
                {
                    new Diagnostic(
                        DiagnosticCodes.RuntimeMissingBone,
                        DiagnosticSeverity.Error,
                        "Animator '" + name + "' does not have a Humanoid Avatar configured (animator.isHuman == false).",
                        HumanoidJoint.Hips),
                };

                if (diagnostics != null)
                {
                    diagnostics.ReportRange(diagList);
                }

                return InvalidRig(
                    name,
                    effectiveRoot,
                    new Dictionary<HumanBodyBones, Transform>(),
                    HumanoidBoneMap.RequiredUnityBones,
                    HumanoidBoneMap.OptionalBodyUnityBones,
                    diagList);
            }

            return FromResolver(
                name,
                bone => animator.GetBoneTransform(bone),
                effectiveRoot,
                options,
                diagnostics);
        }

        /// <summary>
        /// Builds a cached <see cref="UnityHumanoidRig"/> from an explicit
        /// <see cref="HumanBodyBones"/>-to-<see cref="Transform"/> dictionary.
        /// </summary>
        public static UnityHumanoidRig FromBones(
            string name,
            IReadOnlyDictionary<HumanBodyBones, Transform> bones,
            Transform rootTransform = null,
            UnityHumanoidOptions options = null,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            if (bones == null)
            {
                throw new ArgumentNullException(nameof(bones));
            }

            return FromResolver(
                name,
                bone => bones.TryGetValue(bone, out var tr) ? tr : null,
                rootTransform,
                options,
                diagnostics);
        }

        /// <summary>
        /// Builds a cached <see cref="UnityHumanoidRig"/> from a custom
        /// <see cref="HumanBodyBones"/> resolver, folding any intervening non-humanoid Unity
        /// transforms and converting left-handed Unity rest geometry into canonical glTF space.
        /// </summary>
        public static UnityHumanoidRig FromResolver(
            string name,
            Func<HumanBodyBones, Transform> boneResolver,
            Transform rootTransform = null,
            UnityHumanoidOptions options = null,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            if (boneResolver == null)
            {
                throw new ArgumentNullException(nameof(boneResolver));
            }

            var effectiveName = !string.IsNullOrWhiteSpace(name) ? name.Trim() : "UnityHumanoid";
            var opts = options ?? UnityHumanoidOptions.Default;
            var diagList = new List<Diagnostic>();
            var boundBones = new Dictionary<HumanBodyBones, Transform>();
            var jointToTransform = new Dictionary<HumanoidJoint, Transform>();
            var transformToJoint = new Dictionary<Transform, HumanoidJoint>();

            if (!IsFinite(opts.RestPoseThresholdDegrees) || opts.RestPoseThresholdDegrees < 0f)
            {
                diagList.Add(new Diagnostic(
                    DiagnosticCodes.RuntimeInvalidPose,
                    DiagnosticSeverity.Error,
                    "UnityHumanoidOptions.RestPoseThresholdDegrees must be finite and >= 0."));
                ReportAll(diagnostics, diagList);
                return InvalidRig(effectiveName, rootTransform, boundBones, Array.Empty<HumanBodyBones>(), Array.Empty<HumanBodyBones>(), diagList);
            }

            // Resolve all 55 HumanBodyBones entries through HumanoidBoneMap.
            foreach (var pair in HumanoidBoneMap.UnityToCanonical)
            {
                var unityBone = pair.Key;
                var joint = pair.Value;
                var tr = boneResolver(unityBone);
                if (tr == null)
                {
                    continue;
                }

                if (transformToJoint.TryGetValue(tr, out var existingJoint))
                {
                    diagList.Add(new Diagnostic(
                        DiagnosticCodes.RuntimeInvalidPose,
                        DiagnosticSeverity.Error,
                        "Unity Transform '" + tr.name + "' is mapped to multiple humanoid bones ('" +
                        existingJoint + "' and '" + joint + "').",
                        joint));
                    ReportAll(diagnostics, diagList);
                    return InvalidRig(effectiveName, rootTransform, boundBones, Array.Empty<HumanBodyBones>(), Array.Empty<HumanBodyBones>(), diagList);
                }

                boundBones[unityBone] = tr;
                jointToTransform[joint] = tr;
                transformToJoint[tr] = joint;
            }

            // Check required and optional body bones.
            var missingRequired = new List<HumanBodyBones>();
            for (var i = 0; i < HumanoidBoneMap.RequiredUnityBones.Count; i++)
            {
                var req = HumanoidBoneMap.RequiredUnityBones[i];
                if (!boundBones.ContainsKey(req))
                {
                    missingRequired.Add(req);
                    if (HumanoidBoneMap.TryToHumanoidJoint(req, out var reqJoint))
                    {
                        diagList.Add(new Diagnostic(
                            DiagnosticCodes.RuntimeMissingBone,
                            DiagnosticSeverity.Error,
                            "Required Unity Humanoid bone '" + req + "' ('" + reqJoint + "') is missing on rig '" + effectiveName + "'.",
                            reqJoint));
                    }
                }
            }

            var missingOptional = new List<HumanBodyBones>();
            for (var i = 0; i < HumanoidBoneMap.OptionalBodyUnityBones.Count; i++)
            {
                var opt = HumanoidBoneMap.OptionalBodyUnityBones[i];
                if (!boundBones.ContainsKey(opt))
                {
                    missingOptional.Add(opt);
                    if (HumanoidBoneMap.TryToHumanoidJoint(opt, out var optJoint))
                    {
                        diagList.Add(new Diagnostic(
                            DiagnosticCodes.RuntimeMissingBone,
                            DiagnosticSeverity.Info,
                            "Optional Unity Humanoid bone '" + opt + "' ('" + optJoint + "') is absent on rig '" + effectiveName + "'.",
                            optJoint));
                    }
                }
            }

            if (!jointToTransform.ContainsKey(HumanoidJoint.Hips) ||
                (opts.RequireAllStandardBones && missingRequired.Count > 0))
            {
                ReportAll(diagnostics, diagList);
                return InvalidRig(effectiveName, rootTransform, boundBones, missingRequired, missingOptional, diagList);
            }

            // Determine parent-child relationships using actual Unity Transform ancestry first,
            // falling back to canonical humanoid ancestry if a bone sits outside the Hips subtree.
            var presentJoints = new List<HumanoidJoint>(jointToTransform.Count);
            presentJoints.Add(HumanoidJoint.Hips);
            foreach (var joint in jointToTransform.Keys)
            {
                if (joint != HumanoidJoint.Hips)
                {
                    presentJoints.Add(joint);
                }
            }

            presentJoints.Sort(1, presentJoints.Count - 1, Comparer<HumanoidJoint>.Default);

            var rawIndexByJoint = new Dictionary<HumanoidJoint, int>(presentJoints.Count);
            for (var i = 0; i < presentJoints.Count; i++)
            {
                rawIndexByJoint[presentJoints[i]] = i;
            }

            var rawParents = new int[presentJoints.Count];
            rawParents[0] = -1; // Hips is root.
            for (var i = 1; i < presentJoints.Count; i++)
            {
                var joint = presentJoints[i];
                var tr = jointToTransform[joint];
                var parentJoint = FindNearestMappedAncestor(tr, transformToJoint);
                if (!parentJoint.HasValue || parentJoint.Value == joint || !rawIndexByJoint.ContainsKey(parentJoint.Value))
                {
                    parentJoint = FindCanonicalFallbackParent(joint, rawIndexByJoint);
                }

                rawParents[i] = rawIndexByJoint[parentJoint.Value];
            }

            var topoOrder = TopologicalSort(presentJoints.Count, rawParents);
            if (topoOrder == null || topoOrder[0] != 0)
            {
                diagList.Add(new Diagnostic(
                    DiagnosticCodes.RuntimeInvalidPose,
                    DiagnosticSeverity.Error,
                    "Unity Humanoid bone hierarchy on '" + effectiveName + "' contains a cycle or is not rooted at Hips.",
                    HumanoidJoint.Hips));
                ReportAll(diagnostics, diagList);
                return InvalidRig(effectiveName, rootTransform, boundBones, missingRequired, missingOptional, diagList);
            }

            var oldToNew = new int[presentJoints.Count];
            for (var n = 0; n < topoOrder.Length; n++)
            {
                oldToNew[topoOrder[n]] = n;
            }

            // Capture rest world positions & orientations relative to rootTransform and convert LH -> RH.
            var rootRot = rootTransform != null ? rootTransform.rotation : Quaternion.identity;
            var invRootRot = Quaternion.Inverse(rootRot);

            var count = topoOrder.Length;
            var bonesByCanonical = new Transform[count];
            var orderedJoints = new HumanoidJoint[count];
            var orderedParents = new int[count];
            var canonWorldPos = new NumVector3[count];
            var canonWorldRot = new NumQuaternion[count];

            for (var n = 0; n < count; n++)
            {
                var oldIdx = topoOrder[n];
                var joint = presentJoints[oldIdx];
                var tr = jointToTransform[joint];
                bonesByCanonical[n] = tr;
                orderedJoints[n] = joint;
                orderedParents[n] = rawParents[oldIdx] < 0 ? -1 : oldToNew[rawParents[oldIdx]];

                var unityPos = rootTransform != null
                    ? rootTransform.InverseTransformPoint(tr.position)
                    : tr.position;
                var unityRot = invRootRot * tr.rotation;

                if (!IsFinite(unityPos) || !IsValidUnityRotation(unityRot))
                {
                    diagList.Add(new Diagnostic(
                        DiagnosticCodes.RuntimeInvalidPose,
                        DiagnosticSeverity.Error,
                        "Unity Humanoid bone '" + joint + "' has a non-finite rest position or degenerate rest rotation.",
                        joint));
                    ReportAll(diagnostics, diagList);
                    return InvalidRig(effectiveName, rootTransform, boundBones, missingRequired, missingOptional, diagList);
                }

                canonWorldPos[n] = UnityCoordinateBridge.ToGltfPosition(unityPos);
                canonWorldRot[n] = QuaternionMath.Normalize(UnityCoordinateBridge.ToGltfRotation(unityRot));
            }

            if (!(canonWorldPos[0].Y > 0f))
            {
                diagList.Add(new Diagnostic(
                    DiagnosticCodes.NonPositiveHipHeight,
                    DiagnosticSeverity.Error,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "Unity Humanoid rig '{0}' has non-positive rest hip height ({1:F4} m).",
                        effectiveName,
                        canonWorldPos[0].Y),
                    HumanoidJoint.Hips));
                ReportAll(diagnostics, diagList);
                return InvalidRig(effectiveName, rootTransform, boundBones, missingRequired, missingOptional, diagList);
            }

            // Build parent-local canonical JointDefinitions (automatically folding intermediate non-humanoid nodes).
            var definitions = new JointDefinition[count];
            definitions[0] = new JointDefinition(HumanoidJoint.Hips, -1, canonWorldPos[0], canonWorldRot[0]);
            for (var n = 1; n < count; n++)
            {
                var p = orderedParents[n];
                var parentWorldRot = canonWorldRot[p];
                var parentInv = QuaternionMath.Conjugate(parentWorldRot);
                var relPos = QuaternionMath.Rotate(canonWorldPos[n] - canonWorldPos[p], parentInv);
                var relRot = QuaternionMath.Normalize(QuaternionMath.Multiply(parentInv, canonWorldRot[n]));
                definitions[n] = new JointDefinition(orderedJoints[n], p, relPos, relRot);
            }

            var restPoseNormalized = false;
            if (opts.NormalizeRestPose)
            {
                restPoseNormalized = NormalizeRestPoseLimbs(definitions, opts.RestPoseThresholdDegrees, diagList);
            }

            // Estimate character height from rest FK (matching VrmAdapter / MixamoAdapter).
            var restFkPositions = EvaluateRestPositions(definitions);
            var headIdx = -1;
            for (var i = 0; i < count; i++)
            {
                if (definitions[i].Semantic == HumanoidJoint.Head)
                {
                    headIdx = i;
                    break;
                }
            }

            var hipsY = restFkPositions[0].Y;
            var headY = headIdx >= 0 ? restFkPositions[headIdx].Y : hipsY * 1.6f;
            var height = Math.Max(headY + 0.14f, hipsY * 1.6f);

            var skeleton = new Skeleton(new SkeletonDefinition(effectiveName, definitions, 0, height));
            var cachedRestPose = skeleton.RestPose();
            var boneBinding = HumanoidBoneBinding.FromResolver(
                skeleton,
                j => jointToTransform.TryGetValue(j, out var tr) ? tr : null);

            ReportAll(diagnostics, diagList);

            return new UnityHumanoidRig(
                effectiveName,
                skeleton,
                cachedRestPose,
                rootTransform,
                boneBinding,
                boundBones,
                missingRequired,
                missingOptional,
                diagList,
                bonesByCanonical,
                restPoseNormalized);
        }

        /// <summary>
        /// Reads the current live Unity transforms of <paramref name="rig"/> and converts them
        /// from Unity left-handed space into a canonical right-handed glTF <see cref="CanonicalPose"/>.
        /// </summary>
        public static CanonicalPose ReadPose(
            UnityHumanoidRig rig,
            bool includeJointPositions = false,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            ValidateRig(rig);

            var skeleton = rig.Skeleton;
            var count = skeleton.Count;
            var worldRotations = new NumQuaternion[count];
            var localRotations = new NumQuaternion[count];

            if (!ReadLiveIntoArrays(rig, worldRotations, localRotations, out var rootTranslation, diagnostics))
            {
                return rig.CachedRestPose.Clone();
            }

            var pose = new CanonicalPose(localRotations, rootTranslation);
            return includeJointPositions
                ? pose.WithJointPositions(skeleton.JointPositions(pose))
                : pose;
        }

        /// <summary>
        /// Reads the current live Unity transforms of <paramref name="rig"/> into an existing
        /// <see cref="RuntimePoseBuffer"/>, reusing the rig's scratch arrays to avoid per-frame
        /// array allocations. Returns <c>false</c> and leaves <paramref name="buffer"/> unchanged
        /// if any transform holds a non-finite or degenerate value.
        /// </summary>
        public static bool ReadPoseInto(
            UnityHumanoidRig rig,
            RuntimePoseBuffer buffer,
            float sampleTime = 0f,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            ValidateRig(rig);
            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }

            if (buffer.JointCount != rig.JointCount)
            {
                throw new ArgumentException(
                    "RuntimePoseBuffer joint count (" + buffer.JointCount +
                    ") does not match UnityHumanoidRig '" + rig.Name + "' (" + rig.JointCount + ").",
                    nameof(buffer));
            }

            if (!ReadLiveIntoArrays(rig, rig.ScratchWorldRotations, rig.ScratchLocalRotations, out var rootTranslation, diagnostics))
            {
                return false;
            }

            return buffer.TryWriteFrom(new CanonicalPose(rig.ScratchLocalRotations, rootTranslation), sampleTime, diagnostics);
        }

        /// <summary>
        /// Applies a canonical <see cref="CanonicalPose"/> onto <paramref name="rig"/>, converting
        /// from glTF right-handed space back into Unity left-handed space and respecting
        /// <see cref="UnityHumanoidRig.RootTransform"/>'s current orientation and position.
        /// Invalid poses are rejected before mutating any transform.
        /// </summary>
        public static int ApplyPose(
            UnityHumanoidRig rig,
            CanonicalPose pose,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            ValidateRig(rig);
            if (pose == null)
            {
                throw new ArgumentNullException(nameof(pose));
            }

            var skeleton = rig.Skeleton;
            if (pose.JointCount != skeleton.Count)
            {
                throw new ArgumentException(
                    "Pose joint count (" + pose.JointCount + ") does not match UnityHumanoidRig '" +
                    rig.Name + "' (" + skeleton.Count + ").",
                    nameof(pose));
            }

            if (!RuntimePoseBuffer.IsValidPose(pose))
            {
                if (diagnostics != null)
                {
                    diagnostics.Report(
                        DiagnosticCodes.RuntimeInvalidPose,
                        DiagnosticSeverity.Error,
                        "Canonical pose has non-finite or degenerate values; Unity Humanoid apply rejected.");
                }

                return 0;
            }

            var worldRotations = skeleton.WorldRotations(pose);
            var rootTransform = rig.RootTransform;
            var rootRot = rootTransform != null ? rootTransform.rotation : Quaternion.identity;
            var rootIndex = skeleton.RootIndex;
            var bones = rig.BonesByCanonicalIndex;
            var applied = 0;

            for (var i = 0; i < bones.Length; i++)
            {
                var tr = bones[i];
                if (tr == null)
                {
                    continue;
                }

                tr.rotation = rootRot * UnityCoordinateBridge.ToUnityRotation(worldRotations[i]);
                applied++;

                if (i == rootIndex)
                {
                    var localHipsUnity = UnityCoordinateBridge.ToUnityPosition(pose.RootTranslation);
                    tr.position = rootTransform != null
                        ? rootTransform.TransformPoint(localHipsUnity)
                        : localHipsUnity;
                }
            }

            return applied;
        }

        /// <summary>
        /// Applies a pre-evaluated <see cref="RuntimePoseBuffer"/> onto <paramref name="rig"/>
        /// with zero heap allocations, converting from canonical glTF space into Unity space and
        /// respecting <see cref="UnityHumanoidRig.RootTransform"/>. Invalid buffers are rejected
        /// before mutating any transform.
        /// </summary>
        public static int ApplyBuffer(
            UnityHumanoidRig rig,
            RuntimePoseBuffer buffer,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            ValidateRig(rig);
            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }

            var skeleton = rig.Skeleton;
            if (buffer.JointCount != skeleton.Count)
            {
                throw new ArgumentException(
                    "RuntimePoseBuffer joint count (" + buffer.JointCount +
                    ") does not match UnityHumanoidRig '" + rig.Name + "' (" + skeleton.Count + ").",
                    nameof(buffer));
            }

            if (!buffer.TryValidate(diagnostics))
            {
                return 0;
            }

            var rootTransform = rig.RootTransform;
            var rootRot = rootTransform != null ? rootTransform.rotation : Quaternion.identity;
            var rootIndex = skeleton.RootIndex;
            var bones = rig.BonesByCanonicalIndex;
            var applied = 0;

            for (var i = 0; i < bones.Length; i++)
            {
                var tr = bones[i];
                if (tr == null)
                {
                    continue;
                }

                tr.rotation = rootRot * UnityCoordinateBridge.ToUnityRotation(buffer.GetWorldRotation(i));
                applied++;

                if (i == rootIndex)
                {
                    var localHipsUnity = UnityCoordinateBridge.ToUnityPosition(buffer.RootTranslation);
                    tr.position = rootTransform != null
                        ? rootTransform.TransformPoint(localHipsUnity)
                        : localHipsUnity;
                }
            }

            return applied;
        }

        /// <summary>
        /// Reads the live pose of <paramref name="sourceRig"/> and retargets it onto any canonical
        /// <paramref name="targetSkeleton"/> (such as a VRM model, SOMA skeleton, or another Unity
        /// Humanoid rig) via <see cref="RetargetCore.Transfer"/>.
        /// </summary>
        public static RetargetResult RetargetPose(
            UnityHumanoidRig sourceRig,
            Skeleton targetSkeleton,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            ValidateRig(sourceRig);
            if (targetSkeleton == null)
            {
                throw new ArgumentNullException(nameof(targetSkeleton));
            }

            var sourcePose = ReadPose(sourceRig, includeJointPositions: false, diagnostics: diagnostics);
            var result = RetargetCore.Transfer(sourcePose, sourceRig.Skeleton, targetSkeleton);
            if (diagnostics != null)
            {
                diagnostics.ReportRange(result.Diagnostics);
            }

            return result;
        }

        /// <summary>
        /// Reads the live pose of <paramref name="sourceRig"/>, retargets it onto
        /// <paramref name="targetRig"/> via <see cref="RetargetCore.Transfer"/>, and applies the
        /// transferred pose onto <paramref name="targetRig"/>'s Unity transforms.
        /// </summary>
        public static int RetargetToRig(
            UnityHumanoidRig sourceRig,
            UnityHumanoidRig targetRig,
            RuntimeDiagnosticsCollector diagnostics = null)
        {
            ValidateRig(sourceRig);
            ValidateRig(targetRig);

            var result = RetargetPose(sourceRig, targetRig.Skeleton, diagnostics);
            return ApplyPose(targetRig, result.Pose, diagnostics);
        }

        private static bool ReadLiveIntoArrays(
            UnityHumanoidRig rig,
            NumQuaternion[] worldRotations,
            NumQuaternion[] localRotations,
            out NumVector3 rootTranslation,
            RuntimeDiagnosticsCollector diagnostics)
        {
            var skeleton = rig.Skeleton;
            var bones = rig.BonesByCanonicalIndex;
            var rootTransform = rig.RootTransform;
            var rootRot = rootTransform != null ? rootTransform.rotation : Quaternion.identity;
            var invRootRot = Quaternion.Inverse(rootRot);
            var rootIndex = skeleton.RootIndex;
            rootTranslation = skeleton.RestPosition(rootIndex);

            for (var i = 0; i < bones.Length; i++)
            {
                var tr = bones[i];
                var p = skeleton.ParentOf(i);
                if (tr == null)
                {
                    var joint = skeleton.SemanticOf(i);
                    if (diagnostics != null)
                    {
                        diagnostics.ReportMissingBone(joint, "UnityHumanoidRig '" + rig.Name + "'");
                    }

                    worldRotations[i] = p < 0
                        ? skeleton.RestWorldRotation(i)
                        : QuaternionMath.Multiply(worldRotations[p], skeleton.RestLocalRotation(i));
                }
                else
                {
                    var unityCharRot = invRootRot * tr.rotation;
                    if (!IsValidUnityRotation(unityCharRot))
                    {
                        var joint = skeleton.SemanticOf(i);
                        if (diagnostics != null)
                        {
                            diagnostics.Report(
                                DiagnosticCodes.RuntimeInvalidPose,
                                DiagnosticSeverity.Error,
                                "Unity Humanoid bone '" + joint + "' has a non-finite or degenerate rotation.",
                                joint);
                        }

                        return false;
                    }

                    worldRotations[i] = QuaternionMath.Normalize(UnityCoordinateBridge.ToGltfRotation(unityCharRot));

                    if (i == rootIndex)
                    {
                        var unityHipsPos = rootTransform != null
                            ? rootTransform.InverseTransformPoint(tr.position)
                            : tr.position;
                        if (!IsFinite(unityHipsPos))
                        {
                            if (diagnostics != null)
                            {
                                diagnostics.Report(
                                    DiagnosticCodes.RuntimeInvalidPose,
                                    DiagnosticSeverity.Error,
                                    "Unity Humanoid Hips bone has a non-finite position.",
                                    HumanoidJoint.Hips);
                            }

                            return false;
                        }

                        rootTranslation = UnityCoordinateBridge.ToGltfPosition(unityHipsPos);
                    }
                }

                localRotations[i] = p < 0
                    ? worldRotations[i]
                    : QuaternionMath.Normalize(
                        QuaternionMath.Multiply(QuaternionMath.Conjugate(worldRotations[p]), worldRotations[i]));
            }

            return true;
        }

        private static HumanoidJoint? FindNearestMappedAncestor(
            Transform boneTransform,
            Dictionary<Transform, HumanoidJoint> transformToJoint)
        {
            var cursor = boneTransform.parent;
            while (cursor != null)
            {
                if (transformToJoint.TryGetValue(cursor, out var joint))
                {
                    return joint;
                }

                cursor = cursor.parent;
            }

            return null;
        }

        private static HumanoidJoint FindCanonicalFallbackParent(
            HumanoidJoint joint,
            Dictionary<HumanoidJoint, int> presentJoints)
        {
            var current = joint;
            while (CanonicalParents.TryGetValue(current, out var parent))
            {
                if (presentJoints.ContainsKey(parent))
                {
                    return parent;
                }

                current = parent;
            }

            return HumanoidJoint.Hips;
        }

        private static int[] TopologicalSort(int count, int[] parents)
        {
            var state = new byte[count]; // 0 = unvisited, 1 = visiting, 2 = visited
            var order = new List<int>(count);

            bool Visit(int idx)
            {
                if (state[idx] == 2)
                {
                    return true;
                }

                if (state[idx] == 1)
                {
                    return false;
                }

                state[idx] = 1;
                var p = parents[idx];
                if (p >= 0 && !Visit(p))
                {
                    return false;
                }

                state[idx] = 2;
                order.Add(idx);
                return true;
            }

            for (var i = 0; i < count; i++)
            {
                if (!Visit(i))
                {
                    return null;
                }
            }

            return order.ToArray();
        }

        private static bool NormalizeRestPoseLimbs(
            JointDefinition[] joints,
            float thresholdDegrees,
            List<Diagnostic> diagnostics)
        {
            var indexOf = new Dictionary<HumanoidJoint, int>(joints.Length);
            for (var i = 0; i < joints.Length; i++)
            {
                indexOf[joints[i].Semantic] = i;
            }

            var anyNormalized = false;
            for (var s = 0; s < LimbSegments.Length; s++)
            {
                var segmentSpec = LimbSegments[s];
                if (!indexOf.TryGetValue(segmentSpec.Joint, out var jointIndex) ||
                    !indexOf.TryGetValue(segmentSpec.Child, out var childIndex))
                {
                    continue;
                }

                EvaluateRestFk(joints, out var worldRot, out var worldPos);
                var segment = worldPos[childIndex] - worldPos[jointIndex];
                var len = segment.Length();
                if (!IsFinite(len) || len <= 1e-6f)
                {
                    continue;
                }

                var dir = segment / len;
                var angle = AngleDegrees(dir, segmentSpec.Canonical);
                if (!(angle > thresholdDegrees))
                {
                    continue;
                }

                var parentIndex = joints[jointIndex].ParentIndex;
                var turnedWorld = QuaternionMath.Multiply(FromTo(dir, segmentSpec.Canonical), worldRot[jointIndex]);
                var local = parentIndex < 0
                    ? turnedWorld
                    : QuaternionMath.Multiply(QuaternionMath.Conjugate(worldRot[parentIndex]), turnedWorld);
                var old = joints[jointIndex];
                joints[jointIndex] = new JointDefinition(
                    old.Semantic,
                    old.ParentIndex,
                    old.RestPosition,
                    QuaternionMath.Normalize(local));
                anyNormalized = true;

                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.RestPoseNormalized,
                    DiagnosticSeverity.Warning,
                    string.Format(
                        CultureInfo.InvariantCulture,
                        "Unity Humanoid rest pose is not a T-pose: '{0}' rests {1:0.0} deg from canonical T-pose and was normalized (threshold {2:0.0} deg).",
                        segmentSpec.Joint,
                        angle,
                        thresholdDegrees),
                    segmentSpec.Joint));
            }

            return anyNormalized;
        }

        private static NumVector3[] EvaluateRestPositions(JointDefinition[] joints)
        {
            EvaluateRestFk(joints, out _, out var positions);
            return positions;
        }

        private static void EvaluateRestFk(
            JointDefinition[] joints,
            out NumQuaternion[] rotations,
            out NumVector3[] positions)
        {
            var count = joints.Length;
            rotations = new NumQuaternion[count];
            positions = new NumVector3[count];
            for (var i = 0; i < count; i++)
            {
                var j = joints[i];
                var p = j.ParentIndex;
                var l = QuaternionMath.Normalize(j.RestRotation);
                if (p < 0)
                {
                    rotations[i] = l;
                    positions[i] = j.RestPosition;
                }
                else
                {
                    rotations[i] = QuaternionMath.Multiply(rotations[p], l);
                    positions[i] = positions[p] + QuaternionMath.Rotate(j.RestPosition, rotations[p]);
                }
            }
        }

        private static double AngleDegrees(NumVector3 a, NumVector3 b)
        {
            var dot = Math.Max(-1.0, Math.Min(1.0, (double)NumVector3.Dot(a, b)));
            return Math.Acos(dot) * (180.0 / Math.PI);
        }

        private static NumQuaternion FromTo(NumVector3 from, NumVector3 to)
        {
            var dot = NumVector3.Dot(from, to);
            if (dot > 0.999999f)
            {
                return NumQuaternion.Identity;
            }

            if (dot < -0.999999f)
            {
                var ortho = Math.Abs(from.X) < 0.9f ? NumVector3.UnitX : NumVector3.UnitY;
                var axis = NumVector3.Normalize(NumVector3.Cross(from, ortho));
                return new NumQuaternion(axis.X, axis.Y, axis.Z, 0f);
            }

            var cross = NumVector3.Cross(from, to);
            return QuaternionMath.Normalize(new NumQuaternion(cross.X, cross.Y, cross.Z, 1f + dot));
        }

        private static void ValidateRig(UnityHumanoidRig rig)
        {
            if (rig == null)
            {
                throw new ArgumentNullException(nameof(rig));
            }

            if (!rig.IsValid)
            {
                throw new ArgumentException(
                    "UnityHumanoidRig '" + rig.Name + "' is not valid: " + string.Join("; ", rig.Diagnostics),
                    nameof(rig));
            }
        }

        private static UnityHumanoidRig InvalidRig(
            string name,
            Transform rootTransform,
            IReadOnlyDictionary<HumanBodyBones, Transform> boundBones,
            IReadOnlyList<HumanBodyBones> missingRequired,
            IReadOnlyList<HumanBodyBones> missingOptional,
            IReadOnlyList<Diagnostic> diagnostics)
        {
            return new UnityHumanoidRig(
                name,
                null,
                null,
                rootTransform,
                null,
                boundBones,
                missingRequired,
                missingOptional,
                diagnostics,
                Array.Empty<Transform>(),
                false);
        }

        private static void ReportAll(RuntimeDiagnosticsCollector collector, List<Diagnostic> diagnostics)
        {
            if (collector != null && diagnostics.Count > 0)
            {
                collector.ReportRange(diagnostics);
            }
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool IsFinite(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);

        private static bool IsValidUnityRotation(Quaternion q)
        {
            if (!IsFinite(q.x) || !IsFinite(q.y) || !IsFinite(q.z) || !IsFinite(q.w))
            {
                return false;
            }

            var lenSq = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
            return lenSq >= 1e-12f;
        }

        private static Dictionary<HumanoidJoint, HumanoidJoint> BuildCanonicalParents()
        {
            return new Dictionary<HumanoidJoint, HumanoidJoint>
            {
                { HumanoidJoint.Spine, HumanoidJoint.Hips },
                { HumanoidJoint.Chest, HumanoidJoint.Spine },
                { HumanoidJoint.UpperChest, HumanoidJoint.Chest },
                { HumanoidJoint.Neck, HumanoidJoint.UpperChest },
                { HumanoidJoint.Head, HumanoidJoint.Neck },
                { HumanoidJoint.Jaw, HumanoidJoint.Head },
                { HumanoidJoint.LeftEye, HumanoidJoint.Head },
                { HumanoidJoint.RightEye, HumanoidJoint.Head },

                { HumanoidJoint.LeftShoulder, HumanoidJoint.UpperChest },
                { HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftShoulder },
                { HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftUpperArm },
                { HumanoidJoint.LeftHand, HumanoidJoint.LeftLowerArm },
                { HumanoidJoint.RightShoulder, HumanoidJoint.UpperChest },
                { HumanoidJoint.RightUpperArm, HumanoidJoint.RightShoulder },
                { HumanoidJoint.RightLowerArm, HumanoidJoint.RightUpperArm },
                { HumanoidJoint.RightHand, HumanoidJoint.RightLowerArm },

                { HumanoidJoint.LeftUpperLeg, HumanoidJoint.Hips },
                { HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftUpperLeg },
                { HumanoidJoint.LeftFoot, HumanoidJoint.LeftLowerLeg },
                { HumanoidJoint.LeftToes, HumanoidJoint.LeftFoot },
                { HumanoidJoint.RightUpperLeg, HumanoidJoint.Hips },
                { HumanoidJoint.RightLowerLeg, HumanoidJoint.RightUpperLeg },
                { HumanoidJoint.RightFoot, HumanoidJoint.RightLowerLeg },
                { HumanoidJoint.RightToes, HumanoidJoint.RightFoot },

                { HumanoidJoint.LeftThumbMetacarpal, HumanoidJoint.LeftHand },
                { HumanoidJoint.LeftThumbProximal, HumanoidJoint.LeftThumbMetacarpal },
                { HumanoidJoint.LeftThumbDistal, HumanoidJoint.LeftThumbProximal },
                { HumanoidJoint.LeftIndexProximal, HumanoidJoint.LeftHand },
                { HumanoidJoint.LeftIndexIntermediate, HumanoidJoint.LeftIndexProximal },
                { HumanoidJoint.LeftIndexDistal, HumanoidJoint.LeftIndexIntermediate },
                { HumanoidJoint.LeftMiddleProximal, HumanoidJoint.LeftHand },
                { HumanoidJoint.LeftMiddleIntermediate, HumanoidJoint.LeftMiddleProximal },
                { HumanoidJoint.LeftMiddleDistal, HumanoidJoint.LeftMiddleIntermediate },
                { HumanoidJoint.LeftRingProximal, HumanoidJoint.LeftHand },
                { HumanoidJoint.LeftRingIntermediate, HumanoidJoint.LeftRingProximal },
                { HumanoidJoint.LeftRingDistal, HumanoidJoint.LeftRingIntermediate },
                { HumanoidJoint.LeftLittleProximal, HumanoidJoint.LeftHand },
                { HumanoidJoint.LeftLittleIntermediate, HumanoidJoint.LeftLittleProximal },
                { HumanoidJoint.LeftLittleDistal, HumanoidJoint.LeftLittleIntermediate },

                { HumanoidJoint.RightThumbMetacarpal, HumanoidJoint.RightHand },
                { HumanoidJoint.RightThumbProximal, HumanoidJoint.RightThumbMetacarpal },
                { HumanoidJoint.RightThumbDistal, HumanoidJoint.RightThumbProximal },
                { HumanoidJoint.RightIndexProximal, HumanoidJoint.RightHand },
                { HumanoidJoint.RightIndexIntermediate, HumanoidJoint.RightIndexProximal },
                { HumanoidJoint.RightIndexDistal, HumanoidJoint.RightIndexIntermediate },
                { HumanoidJoint.RightMiddleProximal, HumanoidJoint.RightHand },
                { HumanoidJoint.RightMiddleIntermediate, HumanoidJoint.RightMiddleProximal },
                { HumanoidJoint.RightMiddleDistal, HumanoidJoint.RightMiddleIntermediate },
                { HumanoidJoint.RightRingProximal, HumanoidJoint.RightHand },
                { HumanoidJoint.RightRingIntermediate, HumanoidJoint.RightRingProximal },
                { HumanoidJoint.RightRingDistal, HumanoidJoint.RightRingIntermediate },
                { HumanoidJoint.RightLittleProximal, HumanoidJoint.RightHand },
                { HumanoidJoint.RightLittleIntermediate, HumanoidJoint.RightLittleProximal },
                { HumanoidJoint.RightLittleDistal, HumanoidJoint.RightLittleIntermediate },
            };
        }
    }
}
