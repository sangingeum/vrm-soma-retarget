using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Retarget;
using CanonicalPose = VrmSomaRetarget.Canonical.Pose;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace VrmSomaRetarget.Unity
{
    /// <summary>
    /// Blittable per-character sampling parameters consumed by <see cref="SamplePoseParallelJob"/>
    /// and <see cref="SampleSinglePoseJob"/> inside Unity's Job System.
    /// </summary>
    public struct RetargetJobCharacterInput
    {
        /// <summary>Registered clip index in <see cref="UnityJobPoseSampler"/>.</summary>
        public int ClipIndex;

        /// <summary>Unscaled playback time in seconds.</summary>
        public float SampleTime;

        /// <summary>Playback speed multiplier (negative values play in reverse).</summary>
        public float PlaybackSpeed;

        /// <summary>Non-zero to wrap around clip duration; zero to clamp to clip bounds.</summary>
        public byte Loop;
    }

    /// <summary>
    /// Blittable clip metadata consumed by <see cref="SamplePoseParallelJob"/> and
    /// <see cref="SampleSinglePoseJob"/>.
    /// </summary>
    public struct RetargetJobClipDescriptor
    {
        public int FrameCount;
        public int JointCount;
        public int RootIndex;
        public float Fps;
        public float DurationSeconds;
        public int FrameRotationOffset;
        public int FrameRootOffset;
        public int SkeletonJointOffset;
    }

    /// <summary>
    /// Unity <see cref="IJobParallelFor"/> that samples, interpolates (shortest-arc slerp + root
    /// lerp), evaluates forward kinematics, and computes rest-normalised world deltas for many
    /// characters in parallel on Unity's Job System worker threads using unmanaged
    /// <see cref="NativeArray{T}"/> buffers (no Burst required; pure C# Job System).
    /// </summary>
    public struct SamplePoseParallelJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<RetargetJobClipDescriptor> Clips;
        [ReadOnly] public NativeArray<Quaternion> ClipFrameLocalRotations;
        [ReadOnly] public NativeArray<Vector3> ClipFrameRootTranslations;
        [ReadOnly] public NativeArray<int> SkeletonParentIndices;
        [ReadOnly] public NativeArray<Quaternion> SkeletonRestWorldRotations;
        [ReadOnly] public NativeArray<Vector3> SkeletonRestLocalPositions;
        [ReadOnly] public NativeArray<RetargetJobCharacterInput> Characters;
        [ReadOnly] public NativeArray<int> CharacterOutputJointOffsets;

        [NativeDisableParallelForRestriction] public NativeArray<Quaternion> OutputLocalRotations;
        [NativeDisableParallelForRestriction] public NativeArray<Quaternion> OutputWorldRotations;
        [NativeDisableParallelForRestriction] public NativeArray<Quaternion> OutputWorldDeltas;
        [NativeDisableParallelForRestriction] public NativeArray<Vector3> OutputWorldPositions;
        [WriteOnly] public NativeArray<Vector3> OutputRootTranslations;
        [WriteOnly] public NativeArray<float> OutputResolvedTimes;

        public void Execute(int characterIndex)
        {
            JobPoseKernel.EvaluateCharacter(
                characterIndex,
                Clips,
                ClipFrameLocalRotations,
                ClipFrameRootTranslations,
                SkeletonParentIndices,
                SkeletonRestWorldRotations,
                SkeletonRestLocalPositions,
                Characters,
                CharacterOutputJointOffsets,
                OutputLocalRotations,
                OutputWorldRotations,
                OutputWorldDeltas,
                OutputWorldPositions,
                OutputRootTranslations,
                OutputResolvedTimes);
        }
    }

    /// <summary>
    /// Unity <see cref="IJob"/> variant that evaluates a single character slot on Unity's Job
    /// System for callers chaining individual character jobs with custom <see cref="JobHandle"/>
    /// dependencies.
    /// </summary>
    public struct SampleSinglePoseJob : IJob
    {
        public int CharacterIndex;

        [ReadOnly] public NativeArray<RetargetJobClipDescriptor> Clips;
        [ReadOnly] public NativeArray<Quaternion> ClipFrameLocalRotations;
        [ReadOnly] public NativeArray<Vector3> ClipFrameRootTranslations;
        [ReadOnly] public NativeArray<int> SkeletonParentIndices;
        [ReadOnly] public NativeArray<Quaternion> SkeletonRestWorldRotations;
        [ReadOnly] public NativeArray<Vector3> SkeletonRestLocalPositions;
        [ReadOnly] public NativeArray<RetargetJobCharacterInput> Characters;
        [ReadOnly] public NativeArray<int> CharacterOutputJointOffsets;

        [NativeDisableParallelForRestriction] public NativeArray<Quaternion> OutputLocalRotations;
        [NativeDisableParallelForRestriction] public NativeArray<Quaternion> OutputWorldRotations;
        [NativeDisableParallelForRestriction] public NativeArray<Quaternion> OutputWorldDeltas;
        [NativeDisableParallelForRestriction] public NativeArray<Vector3> OutputWorldPositions;
        [NativeDisableParallelForRestriction] public NativeArray<Vector3> OutputRootTranslations;
        [NativeDisableParallelForRestriction] public NativeArray<float> OutputResolvedTimes;

        public void Execute()
        {
            JobPoseKernel.EvaluateCharacter(
                CharacterIndex,
                Clips,
                ClipFrameLocalRotations,
                ClipFrameRootTranslations,
                SkeletonParentIndices,
                SkeletonRestWorldRotations,
                SkeletonRestLocalPositions,
                Characters,
                CharacterOutputJointOffsets,
                OutputLocalRotations,
                OutputWorldRotations,
                OutputWorldDeltas,
                OutputWorldPositions,
                OutputRootTranslations,
                OutputResolvedTimes);
        }
    }

    internal static class JobPoseKernel
    {
        private const float MinLengthSquared = 1e-12f;

        public static void EvaluateCharacter(
            int characterIndex,
            NativeArray<RetargetJobClipDescriptor> clips,
            NativeArray<Quaternion> clipFrameLocalRotations,
            NativeArray<Vector3> clipFrameRootTranslations,
            NativeArray<int> skeletonParentIndices,
            NativeArray<Quaternion> skeletonRestWorldRotations,
            NativeArray<Vector3> skeletonRestLocalPositions,
            NativeArray<RetargetJobCharacterInput> characters,
            NativeArray<int> characterOutputJointOffsets,
            NativeArray<Quaternion> outputLocalRotations,
            NativeArray<Quaternion> outputWorldRotations,
            NativeArray<Quaternion> outputWorldDeltas,
            NativeArray<Vector3> outputWorldPositions,
            NativeArray<Vector3> outputRootTranslations,
            NativeArray<float> outputResolvedTimes)
        {
            var input = characters[characterIndex];
            var clip = clips[input.ClipIndex];
            var jointCount = clip.JointCount;
            var outOffset = characterOutputJointOffsets[characterIndex];
            var skelOffset = clip.SkeletonJointOffset;

            var scaledTime = input.SampleTime * input.PlaybackSpeed;
            float resolvedTime;
            int index0;
            int index1;
            float alpha;

            if (clip.FrameCount <= 1 || clip.DurationSeconds <= 0f)
            {
                resolvedTime = 0f;
                index0 = 0;
                index1 = 0;
                alpha = 0f;
            }
            else
            {
                if (input.Loop != 0)
                {
                    resolvedTime = scaledTime % clip.DurationSeconds;
                    if (resolvedTime < 0f)
                    {
                        resolvedTime += clip.DurationSeconds;
                    }
                }
                else
                {
                    resolvedTime = scaledTime < 0f
                        ? 0f
                        : (scaledTime > clip.DurationSeconds ? clip.DurationSeconds : scaledTime);
                }

                var exactFrame = resolvedTime * clip.Fps;
                index0 = (int)Math.Floor(exactFrame);
                if (index0 < 0)
                {
                    index0 = 0;
                }

                if (index0 >= clip.FrameCount - 1)
                {
                    index0 = clip.FrameCount - 1;
                    index1 = index0;
                    alpha = 0f;
                }
                else
                {
                    index1 = index0 + 1;
                    alpha = exactFrame - index0;
                    if (alpha < 0f)
                    {
                        alpha = 0f;
                    }
                    else if (alpha > 1f)
                    {
                        alpha = 1f;
                    }
                }
            }

            outputResolvedTimes[characterIndex] = resolvedTime;

            var rotBase0 = clip.FrameRotationOffset + index0 * jointCount;
            var rotBase1 = clip.FrameRotationOffset + index1 * jointCount;
            var root0 = clipFrameRootTranslations[clip.FrameRootOffset + index0];
            var root1 = clipFrameRootTranslations[clip.FrameRootOffset + index1];
            var rootPos = alpha <= 0f
                ? root0
                : (alpha >= 1f ? root1 : Vector3.Lerp(root0, root1, alpha));
            outputRootTranslations[characterIndex] = rootPos;

            for (var j = 0; j < jointCount; j++)
            {
                Quaternion localQ;
                if (alpha <= 0f || index0 == index1)
                {
                    localQ = NormalizeCanonical(clipFrameLocalRotations[rotBase0 + j]);
                }
                else if (alpha >= 1f)
                {
                    localQ = NormalizeCanonical(clipFrameLocalRotations[rotBase1 + j]);
                }
                else
                {
                    localQ = SlerpCanonical(
                        clipFrameLocalRotations[rotBase0 + j],
                        clipFrameLocalRotations[rotBase1 + j],
                        alpha);
                }

                outputLocalRotations[outOffset + j] = localQ;

                var parent = skeletonParentIndices[skelOffset + j];
                Quaternion worldQ;
                Vector3 worldP;
                if (parent < 0)
                {
                    worldQ = localQ;
                    worldP = rootPos;
                }
                else
                {
                    var parentWorldQ = outputWorldRotations[outOffset + parent];
                    worldQ = MultiplyCanonical(parentWorldQ, localQ);
                    worldP = outputWorldPositions[outOffset + parent]
                        + RotateCanonical(skeletonRestLocalPositions[skelOffset + j], parentWorldQ);
                }

                outputWorldRotations[outOffset + j] = worldQ;
                outputWorldPositions[outOffset + j] = worldP;
                outputWorldDeltas[outOffset + j] = MultiplyCanonical(
                    worldQ,
                    ConjugateCanonical(skeletonRestWorldRotations[skelOffset + j]));
            }
        }

        private static Quaternion NormalizeCanonical(Quaternion q)
        {
            var lenSq = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
            if (lenSq < MinLengthSquared)
            {
                return Quaternion.identity;
            }

            var len = (float)Math.Sqrt(lenSq);
            return new Quaternion(q.x / len, q.y / len, q.z / len, q.w / len);
        }

        private static Quaternion ConjugateCanonical(Quaternion q)
        {
            return new Quaternion(-q.x, -q.y, -q.z, q.w);
        }

        private static Quaternion MultiplyCanonical(Quaternion a, Quaternion b)
        {
            double ax = a.x, ay = a.y, az = a.z, aw = a.w;
            double bx = b.x, by = b.y, bz = b.z, bw = b.w;
            return NormalizeCanonical(new Quaternion(
                (float)(aw * bx + ax * bw + ay * bz - az * by),
                (float)(aw * by - ax * bz + ay * bw + az * bx),
                (float)(aw * bz + ax * by - ay * bx + az * bw),
                (float)(aw * bw - ax * bx - ay * by - az * bz)));
        }

        private static Vector3 RotateCanonical(Vector3 v, Quaternion q)
        {
            var tx = 2f * (q.y * v.z - q.z * v.y);
            var ty = 2f * (q.z * v.x - q.x * v.z);
            var tz = 2f * (q.x * v.y - q.y * v.x);
            return new Vector3(
                v.x + q.w * tx + (q.y * tz - q.z * ty),
                v.y + q.w * ty + (q.z * tx - q.x * tz),
                v.z + q.w * tz + (q.x * ty - q.y * tx));
        }

        private static Quaternion SlerpCanonical(Quaternion a, Quaternion b, float t)
        {
            a = NormalizeCanonical(a);
            b = NormalizeCanonical(b);
            double ax = a.x, ay = a.y, az = a.z, aw = a.w;
            double bx = b.x, by = b.y, bz = b.z, bw = b.w;
            var dot = ax * bx + ay * by + az * bz + aw * bw;
            if (dot < 0.0)
            {
                bx = -bx;
                by = -by;
                bz = -bz;
                bw = -bw;
                dot = -dot;
            }

            if (dot > 0.999999)
            {
                return NormalizeCanonical(new Quaternion(
                    (float)(ax + (bx - ax) * t),
                    (float)(ay + (by - ay) * t),
                    (float)(az + (bz - az) * t),
                    (float)(aw + (bw - aw) * t)));
            }

            if (dot > 1.0)
            {
                dot = 1.0;
            }

            var theta0 = Math.Acos(dot);
            var sinTheta0 = Math.Sin(theta0);
            var s0 = Math.Sin((1.0 - t) * theta0) / sinTheta0;
            var s1 = Math.Sin(t * theta0) / sinTheta0;
            return NormalizeCanonical(new Quaternion(
                (float)(s0 * ax + s1 * bx),
                (float)(s0 * ay + s1 * by),
                (float)(s0 * az + s1 * bz),
                (float)(s0 * aw + s1 * bw)));
        }
    }

    /// <summary>
    /// Opt-in Unity Job System host that marshals transferred animation clips and character
    /// skeletons into persistent <see cref="NativeArray{T}"/> storage and schedules parallel pose
    /// sampling and FK evaluation via <see cref="SamplePoseParallelJob"/> (<see cref="IJobParallelFor"/>)
    /// or <see cref="SampleSinglePoseJob"/> (<see cref="IJob"/>).
    /// </summary>
    /// <remarks>
    /// Uses only core <c>Unity.Jobs</c> and <c>Unity.Collections.NativeArray&lt;T&gt;</c> built
    /// into <c>UnityEngine.CoreModule</c> — requires no <c>com.unity.collections</c>, no Burst, and
    /// no UniVRM package. Always call <see cref="Dispose"/> (for example in <c>OnDestroy</c>) to
    /// release native allocations cleanly.
    /// </remarks>
    public sealed class UnityJobPoseSampler : IDisposable
    {
        private readonly List<RegisteredClip> _clips = new List<RegisteredClip>();
        private readonly List<CharacterRegistration> _characters = new List<CharacterRegistration>();

        private bool _nativeDirty = true;
        private bool _disposed;
        private bool _hasPendingHandle;
        private JobHandle _pendingHandle;

        private NativeArray<RetargetJobClipDescriptor> _clipDescriptors;
        private NativeArray<Quaternion> _clipFrameLocalRotations;
        private NativeArray<Vector3> _clipFrameRootTranslations;
        private NativeArray<int> _skeletonParentIndices;
        private NativeArray<Quaternion> _skeletonRestWorldRotations;
        private NativeArray<Vector3> _skeletonRestLocalPositions;
        private NativeArray<RetargetJobCharacterInput> _characterInputs;
        private NativeArray<int> _characterOutputJointOffsets;

        private NativeArray<Quaternion> _outputLocalRotations;
        private NativeArray<Quaternion> _outputWorldRotations;
        private NativeArray<Quaternion> _outputWorldDeltas;
        private NativeArray<Vector3> _outputWorldPositions;
        private NativeArray<Vector3> _outputRootTranslations;
        private NativeArray<float> _outputResolvedTimes;

        /// <summary>
        /// Indicates whether jobs in this sampler are Burst-compiled. Currently always <c>false</c>
        /// (pure C# Unity Job System, measured before considering Burst).
        /// </summary>
        public static bool IsBurstCompiled => false;

        /// <summary>Number of registered clips.</summary>
        public int ClipCount => _clips.Count;

        /// <summary>Number of registered character slots.</summary>
        public int CharacterCount => _characters.Count;

        /// <summary>Registers a pre-transferred <see cref="RuntimeClipPlayer"/> and returns its clip ID.</summary>
        public int RegisterClip(RuntimeClipPlayer player)
        {
            ThrowIfDisposed();
            if (player == null)
            {
                throw new ArgumentNullException(nameof(player));
            }

            if (player.TransferResult != null)
            {
                return RegisterClip(player.TransferResult, player.Fps);
            }

            var poses = new CanonicalPose[player.FrameCount];
            var buffer = new RuntimePoseBuffer(player.Target);
            for (var f = 0; f < player.FrameCount; f++)
            {
                var t = player.Fps > 0f ? f / player.Fps : 0f;
                player.Sample(t, buffer, loop: false);
                poses[f] = buffer.ToPose();
            }

            return RegisterClipInternal(player.Target, poses, player.Fps, player.DurationSeconds);
        }

        /// <summary>Registers a <see cref="TransferClipResult"/> directly and returns its clip ID.</summary>
        public int RegisterClip(TransferClipResult transfer, float fps)
        {
            ThrowIfDisposed();
            if (transfer == null)
            {
                throw new ArgumentNullException(nameof(transfer));
            }

            if (!float.IsFinite(fps) || fps <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(fps), "Clip FPS must be finite and positive.");
            }

            var duration = transfer.FrameCount > 1 ? (transfer.FrameCount - 1) / fps : 0f;
            return RegisterClipInternal(transfer.Target, transfer.Poses, fps, duration);
        }

        /// <summary>Adds a character slot playing <paramref name="clipId"/> and returns its character index.</summary>
        public int AddCharacter(int clipId, float initialTime = 0f, bool loop = true, float playbackSpeed = 1f)
        {
            ThrowIfDisposed();
            if (clipId < 0 || clipId >= _clips.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(clipId));
            }

            EnsureCompleted();
            var idx = _characters.Count;
            _characters.Add(new CharacterRegistration(
                clipId,
                initialTime,
                playbackSpeed,
                loop));
            _nativeDirty = true;
            return idx;
        }

        /// <summary>Updates a character slot's sampling parameters before the next <see cref="Schedule"/> call.</summary>
        public void SetCharacterSample(int characterIndex, float timeSeconds, bool loop = true, float playbackSpeed = 1f)
        {
            ThrowIfDisposed();
            ValidateCharacterIndex(characterIndex);
            if (!float.IsFinite(timeSeconds) || !float.IsFinite(playbackSpeed))
            {
                throw new ArgumentException("Sample time and playback speed must be finite.");
            }

            EnsureCompleted();
            var reg = _characters[characterIndex];
            reg.SampleTime = timeSeconds;
            reg.Loop = loop;
            reg.PlaybackSpeed = playbackSpeed;

            if (!_nativeDirty && _characterInputs.IsCreated)
            {
                _characterInputs[characterIndex] = new RetargetJobCharacterInput
                {
                    ClipIndex = reg.ClipIndex,
                    SampleTime = timeSeconds,
                    PlaybackSpeed = playbackSpeed,
                    Loop = loop ? (byte)1 : (byte)0,
                };
            }
        }

        /// <summary>
        /// Schedules <see cref="SamplePoseParallelJob"/> across all registered characters on Unity's
        /// Job System and returns the <see cref="JobHandle"/>.
        /// </summary>
        public JobHandle Schedule(int innerLoopBatchCount = 8, JobHandle dependsOn = default)
        {
            ThrowIfDisposed();
            if (innerLoopBatchCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(innerLoopBatchCount), "Batch count must be positive.");
            }

            EnsureCompleted();
            if (_characters.Count == 0)
            {
                return dependsOn;
            }

            EnsureNativeBuffers();
            var job = new SamplePoseParallelJob
            {
                Clips = _clipDescriptors,
                ClipFrameLocalRotations = _clipFrameLocalRotations,
                ClipFrameRootTranslations = _clipFrameRootTranslations,
                SkeletonParentIndices = _skeletonParentIndices,
                SkeletonRestWorldRotations = _skeletonRestWorldRotations,
                SkeletonRestLocalPositions = _skeletonRestLocalPositions,
                Characters = _characterInputs,
                CharacterOutputJointOffsets = _characterOutputJointOffsets,
                OutputLocalRotations = _outputLocalRotations,
                OutputWorldRotations = _outputWorldRotations,
                OutputWorldDeltas = _outputWorldDeltas,
                OutputWorldPositions = _outputWorldPositions,
                OutputRootTranslations = _outputRootTranslations,
                OutputResolvedTimes = _outputResolvedTimes,
            };

            _pendingHandle = job.Schedule(_characters.Count, innerLoopBatchCount, dependsOn);
            _hasPendingHandle = true;
            return _pendingHandle;
        }

        /// <summary>
        /// Schedules <see cref="SampleSinglePoseJob"/> (<see cref="IJob"/>) for one character slot
        /// on Unity's Job System and returns the <see cref="JobHandle"/>.
        /// </summary>
        public JobHandle ScheduleSingle(int characterIndex, JobHandle dependsOn = default)
        {
            ThrowIfDisposed();
            ValidateCharacterIndex(characterIndex);
            EnsureCompleted();
            EnsureNativeBuffers();

            var job = new SampleSinglePoseJob
            {
                CharacterIndex = characterIndex,
                Clips = _clipDescriptors,
                ClipFrameLocalRotations = _clipFrameLocalRotations,
                ClipFrameRootTranslations = _clipFrameRootTranslations,
                SkeletonParentIndices = _skeletonParentIndices,
                SkeletonRestWorldRotations = _skeletonRestWorldRotations,
                SkeletonRestLocalPositions = _skeletonRestLocalPositions,
                Characters = _characterInputs,
                CharacterOutputJointOffsets = _characterOutputJointOffsets,
                OutputLocalRotations = _outputLocalRotations,
                OutputWorldRotations = _outputWorldRotations,
                OutputWorldDeltas = _outputWorldDeltas,
                OutputWorldPositions = _outputWorldPositions,
                OutputRootTranslations = _outputRootTranslations,
                OutputResolvedTimes = _outputResolvedTimes,
            };

            _pendingHandle = job.Schedule(dependsOn);
            _hasPendingHandle = true;
            return _pendingHandle;
        }

        /// <summary>Completes the most recently scheduled job handle so output buffers are safe to read.</summary>
        public void Complete()
        {
            ThrowIfDisposed();
            EnsureCompleted();
        }

        /// <summary>Returns the canonical local rotation computed for <paramref name="characterIndex"/> and <paramref name="jointIndex"/>.</summary>
        public NumQuaternion GetOutputLocalRotation(int characterIndex, int jointIndex)
        {
            EnsureReadable(characterIndex, jointIndex, out var offset);
            return ToNumQuaternion(_outputLocalRotations[offset + jointIndex]);
        }

        /// <summary>Returns the canonical rest-normalised world delta computed for <paramref name="characterIndex"/> and <paramref name="jointIndex"/>.</summary>
        public NumQuaternion GetOutputWorldDelta(int characterIndex, int jointIndex)
        {
            EnsureReadable(characterIndex, jointIndex, out var offset);
            return ToNumQuaternion(_outputWorldDeltas[offset + jointIndex]);
        }

        /// <summary>Returns the canonical model-space world position computed for <paramref name="characterIndex"/> and <paramref name="jointIndex"/>.</summary>
        public NumVector3 GetOutputWorldPosition(int characterIndex, int jointIndex)
        {
            EnsureReadable(characterIndex, jointIndex, out var offset);
            return ToNumVector3(_outputWorldPositions[offset + jointIndex]);
        }

        /// <summary>Returns the canonical root translation computed for <paramref name="characterIndex"/>.</summary>
        public NumVector3 GetOutputRootTranslation(int characterIndex)
        {
            ThrowIfDisposed();
            ValidateCharacterIndex(characterIndex);
            EnsureCompleted();
            EnsureNativeBuffers();
            return ToNumVector3(_outputRootTranslations[characterIndex]);
        }

        /// <summary>
        /// Applies the completed job output for <paramref name="characterIndex"/> directly onto a
        /// Unity <see cref="HumanoidBoneBinding"/> without allocating managed pose objects.
        /// </summary>
        public int ApplyToBinding(int characterIndex, HumanoidBoneBinding binding, Transform rootReference = null)
        {
            ThrowIfDisposed();
            if (binding == null)
            {
                throw new ArgumentNullException(nameof(binding));
            }

            ValidateCharacterIndex(characterIndex);
            EnsureCompleted();
            EnsureNativeBuffers();

            var offset = _characterOutputJointOffsets[characterIndex];
            var jointCount = _clips[_characters[characterIndex].ClipIndex].Skeleton.Count;
            var root = _outputRootTranslations[characterIndex];
            return binding.ApplyCanonicalWorldDeltas(_outputWorldDeltas, offset, jointCount, root, rootReference);
        }

        /// <summary>Completes any pending jobs and disposes all persistent <see cref="NativeArray{T}"/> allocations.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            EnsureCompleted();
            DisposeNativeBuffers();
            _disposed = true;
        }

        private int RegisterClipInternal(Skeleton skeleton, IReadOnlyList<CanonicalPose> poses, float fps, float durationSeconds)
        {
            EnsureCompleted();
            var id = _clips.Count;
            _clips.Add(new RegisteredClip(skeleton, poses, fps, durationSeconds));
            _nativeDirty = true;
            return id;
        }

        private void EnsureNativeBuffers()
        {
            if (!_nativeDirty)
            {
                return;
            }

            DisposeNativeBuffers();

            var clipCount = _clips.Count;
            var charCount = _characters.Count;
            if (clipCount == 0 || charCount == 0)
            {
                _nativeDirty = false;
                return;
            }

            var totalFrameRots = 0;
            var totalFrameRoots = 0;
            var totalSkelJoints = 0;
            for (var c = 0; c < clipCount; c++)
            {
                var reg = _clips[c];
                totalFrameRots += reg.Poses.Count * reg.Skeleton.Count;
                totalFrameRoots += reg.Poses.Count;
                totalSkelJoints += reg.Skeleton.Count;
            }

            var totalCharJoints = 0;
            for (var i = 0; i < charCount; i++)
            {
                totalCharJoints += _clips[_characters[i].ClipIndex].Skeleton.Count;
            }

            _clipDescriptors = new NativeArray<RetargetJobClipDescriptor>(clipCount, Allocator.Persistent);
            _clipFrameLocalRotations = new NativeArray<Quaternion>(Math.Max(1, totalFrameRots), Allocator.Persistent);
            _clipFrameRootTranslations = new NativeArray<Vector3>(Math.Max(1, totalFrameRoots), Allocator.Persistent);
            _skeletonParentIndices = new NativeArray<int>(Math.Max(1, totalSkelJoints), Allocator.Persistent);
            _skeletonRestWorldRotations = new NativeArray<Quaternion>(Math.Max(1, totalSkelJoints), Allocator.Persistent);
            _skeletonRestLocalPositions = new NativeArray<Vector3>(Math.Max(1, totalSkelJoints), Allocator.Persistent);
            _characterInputs = new NativeArray<RetargetJobCharacterInput>(charCount, Allocator.Persistent);
            _characterOutputJointOffsets = new NativeArray<int>(charCount, Allocator.Persistent);

            _outputLocalRotations = new NativeArray<Quaternion>(Math.Max(1, totalCharJoints), Allocator.Persistent);
            _outputWorldRotations = new NativeArray<Quaternion>(Math.Max(1, totalCharJoints), Allocator.Persistent);
            _outputWorldDeltas = new NativeArray<Quaternion>(Math.Max(1, totalCharJoints), Allocator.Persistent);
            _outputWorldPositions = new NativeArray<Vector3>(Math.Max(1, totalCharJoints), Allocator.Persistent);
            _outputRootTranslations = new NativeArray<Vector3>(charCount, Allocator.Persistent);
            _outputResolvedTimes = new NativeArray<float>(charCount, Allocator.Persistent);

            var rotCursor = 0;
            var rootCursor = 0;
            var skelCursor = 0;
            for (var c = 0; c < clipCount; c++)
            {
                var reg = _clips[c];
                var skel = reg.Skeleton;
                var jointCount = skel.Count;

                _clipDescriptors[c] = new RetargetJobClipDescriptor
                {
                    FrameCount = reg.Poses.Count,
                    JointCount = jointCount,
                    RootIndex = skel.RootIndex,
                    Fps = reg.Fps,
                    DurationSeconds = reg.DurationSeconds,
                    FrameRotationOffset = rotCursor,
                    FrameRootOffset = rootCursor,
                    SkeletonJointOffset = skelCursor,
                };

                for (var j = 0; j < jointCount; j++)
                {
                    _skeletonParentIndices[skelCursor + j] = skel.ParentOf(j);
                    _skeletonRestWorldRotations[skelCursor + j] = ToRawQuaternion(skel.RestWorldRotation(j));
                    _skeletonRestLocalPositions[skelCursor + j] = ToRawVector3(skel.RestLocalPosition(j));
                }

                skelCursor += jointCount;

                for (var f = 0; f < reg.Poses.Count; f++)
                {
                    var pose = reg.Poses[f];
                    _clipFrameRootTranslations[rootCursor + f] = ToRawVector3(pose.RootTranslation);
                    var rots = pose.LocalRotations;
                    for (var j = 0; j < jointCount; j++)
                    {
                        _clipFrameLocalRotations[rotCursor + j] = ToRawQuaternion(rots[j]);
                    }

                    rotCursor += jointCount;
                }

                rootCursor += reg.Poses.Count;
            }

            var outCursor = 0;
            for (var i = 0; i < charCount; i++)
            {
                var ch = _characters[i];
                _characterInputs[i] = new RetargetJobCharacterInput
                {
                    ClipIndex = ch.ClipIndex,
                    SampleTime = ch.SampleTime,
                    PlaybackSpeed = ch.PlaybackSpeed,
                    Loop = ch.Loop ? (byte)1 : (byte)0,
                };
                _characterOutputJointOffsets[i] = outCursor;
                outCursor += _clips[ch.ClipIndex].Skeleton.Count;
            }

            _nativeDirty = false;
        }

        private void DisposeNativeBuffers()
        {
            DisposeIfCreated(ref _clipDescriptors);
            DisposeIfCreated(ref _clipFrameLocalRotations);
            DisposeIfCreated(ref _clipFrameRootTranslations);
            DisposeIfCreated(ref _skeletonParentIndices);
            DisposeIfCreated(ref _skeletonRestWorldRotations);
            DisposeIfCreated(ref _skeletonRestLocalPositions);
            DisposeIfCreated(ref _characterInputs);
            DisposeIfCreated(ref _characterOutputJointOffsets);
            DisposeIfCreated(ref _outputLocalRotations);
            DisposeIfCreated(ref _outputWorldRotations);
            DisposeIfCreated(ref _outputWorldDeltas);
            DisposeIfCreated(ref _outputWorldPositions);
            DisposeIfCreated(ref _outputRootTranslations);
            DisposeIfCreated(ref _outputResolvedTimes);
        }

        private static void DisposeIfCreated<T>(ref NativeArray<T> array) where T : struct
        {
            if (array.IsCreated)
            {
                array.Dispose();
            }
        }

        private void EnsureCompleted()
        {
            if (_hasPendingHandle)
            {
                _pendingHandle.Complete();
                _hasPendingHandle = false;
            }
        }

        private void EnsureReadable(int characterIndex, int jointIndex, out int offset)
        {
            ThrowIfDisposed();
            ValidateCharacterIndex(characterIndex);
            EnsureCompleted();
            EnsureNativeBuffers();

            var jointCount = _clips[_characters[characterIndex].ClipIndex].Skeleton.Count;
            if (jointIndex < 0 || jointIndex >= jointCount)
            {
                throw new ArgumentOutOfRangeException(nameof(jointIndex));
            }

            offset = _characterOutputJointOffsets[characterIndex];
        }

        private void ValidateCharacterIndex(int characterIndex)
        {
            if (characterIndex < 0 || characterIndex >= _characters.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(characterIndex));
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(UnityJobPoseSampler));
            }
        }

        private static Quaternion ToRawQuaternion(NumQuaternion q)
        {
            return new Quaternion(q.X, q.Y, q.Z, q.W);
        }

        private static Vector3 ToRawVector3(NumVector3 v)
        {
            return new Vector3(v.X, v.Y, v.Z);
        }

        private static NumQuaternion ToNumQuaternion(Quaternion q)
        {
            return new NumQuaternion(q.x, q.y, q.z, q.w);
        }

        private static NumVector3 ToNumVector3(Vector3 v)
        {
            return new NumVector3(v.x, v.y, v.z);
        }

        private sealed class RegisteredClip
        {
            public readonly Skeleton Skeleton;
            public readonly IReadOnlyList<CanonicalPose> Poses;
            public readonly float Fps;
            public readonly float DurationSeconds;

            public RegisteredClip(Skeleton skeleton, IReadOnlyList<CanonicalPose> poses, float fps, float durationSeconds)
            {
                Skeleton = skeleton;
                Poses = poses;
                Fps = fps;
                DurationSeconds = durationSeconds;
            }
        }

        private sealed class CharacterRegistration
        {
            public readonly int ClipIndex;
            public float SampleTime;
            public float PlaybackSpeed;
            public bool Loop;

            public CharacterRegistration(int clipIndex, float sampleTime, float playbackSpeed, bool loop)
            {
                ClipIndex = clipIndex;
                SampleTime = sampleTime;
                PlaybackSpeed = playbackSpeed;
                Loop = loop;
            }
        }
    }
}
