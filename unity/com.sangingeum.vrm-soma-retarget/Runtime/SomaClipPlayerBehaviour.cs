using System;
using UnityEngine;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;

namespace VrmSomaRetarget.Unity
{
    /// <summary>
    /// Unity runtime component that plays and crossfades <see cref="SomaClip"/>,
    /// <see cref="Soma77Clip"/>, or <see cref="RuntimeClipPlayer"/> instances directly in memory
    /// via <see cref="RuntimeClipCrossfader"/> and a reusable <see cref="RuntimePoseBuffer"/>,
    /// without creating or reading <c>.vrma</c> files.
    /// </summary>
    public sealed class SomaClipPlayerBehaviour : MonoBehaviour
    {
        [SerializeField] private Animator targetAnimator;
        [SerializeField] private bool loop = true;
        [SerializeField] private float playbackSpeed = 1f;
        [SerializeField] private bool playOnBind = true;

        private RuntimeClipCrossfader _crossfader;
        private RuntimePoseBuffer _poseBuffer;
        private HumanoidBoneBinding _boneBinding;
        private UnityCharacterProfile _characterProfile;
        private RuntimeDiagnosticsCollector _diagnostics;
        private Action<RuntimePoseBuffer> _customApplier;
        private Transform _rootReference;
        private bool _isPlaying;

        /// <summary>The bound character profile, or null when bound directly without a profile.</summary>
        public UnityCharacterProfile CharacterProfile => _characterProfile;

        /// <summary>
        /// Optional runtime diagnostics collector attached to this player. Receives missing-bone,
        /// invalid-pose, retargeting-warning, and contact-failure diagnostics with zero heap
        /// allocations on healthy frames.
        /// </summary>
        public RuntimeDiagnosticsCollector Diagnostics
        {
            get => _diagnostics;
            set
            {
                _diagnostics = value;
                if (_crossfader != null)
                {
                    _crossfader.Diagnostics = value;
                }

                if (_characterProfile != null && value != null)
                {
                    _characterProfile.Diagnostics = value;
                }
                else if (_boneBinding != null && value != null)
                {
                    _boneBinding.ReportMissingBones(value);
                }
            }
        }

        /// <summary>The active primary runtime clip player, or null before a clip is bound.</summary>
        public RuntimeClipPlayer Player => _crossfader != null ? _crossfader.CurrentClip : null;

        /// <summary>The underlying allocation-free clip crossfader, or null before a clip is bound.</summary>
        public RuntimeClipCrossfader Crossfader => _crossfader;

        /// <summary>The reusable per-frame pose buffer updated on each sample.</summary>
        public RuntimePoseBuffer CurrentBuffer => _poseBuffer;

        /// <summary>Current playback cursor of the primary clip in seconds.</summary>
        public float CurrentTime => _crossfader != null ? _crossfader.CurrentTime : 0f;

        /// <summary>Whether a timed crossfade transition to a second clip is currently running.</summary>
        public bool IsCrossfading => _crossfader != null && _crossfader.IsCrossfading;

        /// <summary>Current crossfade blend weight in <c>[0, 1]</c> (0 when not crossfading).</summary>
        public float BlendWeight => _crossfader != null ? _crossfader.BlendWeight : 0f;

        /// <summary>Whether playback advances automatically in <c>Update</c>.</summary>
        public bool IsPlaying => _isPlaying;

        /// <summary>Whether newly bound clips wrap at the end of the clip.</summary>
        public bool Loop
        {
            get => loop;
            set => loop = value;
        }

        /// <summary>Playback rate multiplier for newly bound clips (1.0 = normal speed).</summary>
        public float PlaybackSpeed
        {
            get => playbackSpeed;
            set => playbackSpeed = value;
        }

        private void Awake()
        {
            if (targetAnimator == null)
            {
                TryGetComponent<Animator>(out targetAnimator);
            }
        }

        private void Update()
        {
            if (!_isPlaying || _crossfader == null || _poseBuffer == null)
            {
                return;
            }

            AdvanceBy(Time.deltaTime);

            var active = _crossfader.CurrentClip;
            if (!loop && !_crossfader.IsCrossfading && active != null && active.DurationSeconds > 0f &&
                _crossfader.CurrentTime * Math.Abs(playbackSpeed) >= active.DurationSeconds)
            {
                _isPlaying = false;
            }
        }

        /// <summary>
        /// Retargets a 30-joint <see cref="SomaClip"/> onto <paramref name="targetSkeleton"/> once
        /// and binds it for direct allocation-free runtime playback.
        /// </summary>
        public void Bind(
            SomaClip clip,
            Skeleton targetSkeleton,
            ContactIkOptions contactIk = null,
            bool useSoma77Expansion = false,
            HumanoidBoneBinding binding = null,
            Transform rootReference = null)
        {
            var player = RuntimeClipPlayer.FromSomaClip(clip, targetSkeleton, contactIk, useSoma77Expansion);
            Bind(player, binding, rootReference);
        }

        /// <summary>
        /// Retargets a native 77-joint <see cref="Soma77Clip"/> onto <paramref name="targetSkeleton"/>
        /// once and binds it for direct allocation-free runtime playback.
        /// </summary>
        public void Bind(
            Soma77Clip clip,
            Skeleton targetSkeleton,
            ContactIkOptions contactIk = null,
            HumanoidBoneBinding binding = null,
            Transform rootReference = null)
        {
            var player = RuntimeClipPlayer.FromSoma77Clip(clip, targetSkeleton, contactIk);
            Bind(player, binding, rootReference);
        }

        /// <summary>Binds an existing <see cref="RuntimeClipPlayer"/> to this component.</summary>
        public void Bind(
            RuntimeClipPlayer player,
            HumanoidBoneBinding binding = null,
            Transform rootReference = null)
        {
            if (player == null)
            {
                throw new ArgumentNullException(nameof(player));
            }

            EnsureBuffers(player.Target);
            _customApplier = null;
            _rootReference = rootReference != null ? rootReference : transform;

            if (binding != null)
            {
                _boneBinding = binding;
                if (_diagnostics != null)
                {
                    _boneBinding.ReportMissingBones(_diagnostics);
                }
            }
            else if (targetAnimator != null)
            {
                _boneBinding = HumanoidBoneBinding.FromAnimator(targetAnimator, player.Target, _diagnostics);
            }
            else
            {
                _boneBinding = null;
            }

            _crossfader.Play(player, loop, playbackSpeed, 0f);
            _isPlaying = playOnBind;
            ApplyCurrentSample();
        }

        /// <summary>
        /// Binds a <see cref="RuntimeClipPlayer"/> with a custom applier callback (for example,
        /// <c>UniVrmRetargetBridge.ApplyPoseBuffer</c> in the optional UniVRM adapter assembly).
        /// </summary>
        public void BindWithCustomApplier(RuntimeClipPlayer player, Action<RuntimePoseBuffer> applier)
        {
            if (player == null)
            {
                throw new ArgumentNullException(nameof(player));
            }

            if (applier == null)
            {
                throw new ArgumentNullException(nameof(applier));
            }

            EnsureBuffers(player.Target);
            _boneBinding = null;
            _customApplier = applier;
            _rootReference = transform;
            _crossfader.Play(player, loop, playbackSpeed, 0f);
            _isPlaying = playOnBind;
            ApplyCurrentSample();
        }

        /// <summary>
        /// Starts a smooth crossfade from the currently playing clip to a new <see cref="SomaClip"/>
        /// over <paramref name="durationSeconds"/>.
        /// </summary>
        public void CrossfadeTo(
            SomaClip nextClip,
            float durationSeconds,
            ContactIkOptions contactIk = null,
            bool useSoma77Expansion = false,
            bool nextLoop = true,
            float nextPlaybackSpeed = 1f)
        {
            if (_crossfader == null)
            {
                throw new InvalidOperationException("Bind an initial clip before calling CrossfadeTo.");
            }

            var nextPlayer = RuntimeClipPlayer.FromSomaClip(nextClip, _crossfader.Target, contactIk, useSoma77Expansion);
            CrossfadeTo(nextPlayer, durationSeconds, nextLoop, nextPlaybackSpeed);
        }

        /// <summary>
        /// Starts a smooth crossfade from the currently playing clip to a new <see cref="Soma77Clip"/>
        /// over <paramref name="durationSeconds"/>.
        /// </summary>
        public void CrossfadeTo(
            Soma77Clip nextClip,
            float durationSeconds,
            ContactIkOptions contactIk = null,
            bool nextLoop = true,
            float nextPlaybackSpeed = 1f)
        {
            if (_crossfader == null)
            {
                throw new InvalidOperationException("Bind an initial clip before calling CrossfadeTo.");
            }

            var nextPlayer = RuntimeClipPlayer.FromSoma77Clip(nextClip, _crossfader.Target, contactIk);
            CrossfadeTo(nextPlayer, durationSeconds, nextLoop, nextPlaybackSpeed);
        }

        /// <summary>
        /// Starts a smooth crossfade from the currently playing clip to <paramref name="nextPlayer"/>
        /// over <paramref name="durationSeconds"/> with zero per-frame allocations during the transition.
        /// </summary>
        public void CrossfadeTo(
            RuntimeClipPlayer nextPlayer,
            float durationSeconds,
            bool nextLoop = true,
            float nextPlaybackSpeed = 1f,
            float nextStartTime = 0f)
        {
            if (_crossfader == null)
            {
                throw new InvalidOperationException("Bind an initial clip before calling CrossfadeTo.");
            }

            _crossfader.CrossfadeTo(nextPlayer, durationSeconds, nextLoop, nextPlaybackSpeed, nextStartTime);
            _isPlaying = true;
            ApplyCurrentSample();
        }

        /// <summary>
        /// Binds a <see cref="UnityCharacterProfile"/> once (reusing its cached rest pose,
        /// <see cref="HumanoidBoneBinding"/>, <see cref="CharacterRetargetConfig"/>, and clip registry).
        /// </summary>
        public void BindProfile(UnityCharacterProfile characterProfile)
        {
            if (characterProfile == null)
            {
                throw new ArgumentNullException(nameof(characterProfile));
            }

            _characterProfile = characterProfile;
            if (_diagnostics == null && characterProfile.Diagnostics != null)
            {
                _diagnostics = characterProfile.Diagnostics;
            }
            else if (_diagnostics != null && characterProfile.Diagnostics == null)
            {
                characterProfile.Diagnostics = _diagnostics;
            }

            EnsureBuffers(characterProfile.Skeleton);
            _boneBinding = characterProfile.BoneBinding;
            _customApplier = null;
            _rootReference = characterProfile.RootTransform != null ? characterProfile.RootTransform : transform;
            _poseBuffer.WriteFrom(characterProfile.CachedRestPose, 0f);
            _isPlaying = false;
            ApplyBufferToRig();
        }

        /// <summary>
        /// Retargets and plays a <see cref="SomaClip"/> using the bound <see cref="CharacterProfile"/>'s
        /// cached skeleton and <see cref="CharacterRetargetConfig"/>.
        /// </summary>
        public void PlayClip(SomaClip clip, CharacterRetargetConfig configOverride = null)
        {
            if (_characterProfile == null)
            {
                throw new InvalidOperationException("Call BindProfile before PlayClip.");
            }

            var player = _characterProfile.Profile.CreatePlayer(clip, configOverride);
            _crossfader.Play(player, loop, playbackSpeed, 0f);
            _isPlaying = playOnBind;
            ApplyCurrentSample();
        }

        /// <summary>Plays a clip registered on <see cref="CharacterProfile"/> by its <paramref name="clipId"/>.</summary>
        public void PlayRegisteredClip(string clipId, bool? loopOverride = null, float? speedOverride = null, float startTime = 0f)
        {
            if (_characterProfile == null)
            {
                throw new InvalidOperationException("Call BindProfile before PlayRegisteredClip.");
            }

            _crossfader.PlayClip(
                _characterProfile.Profile,
                clipId,
                loopOverride.HasValue ? loopOverride.Value : loop,
                speedOverride.HasValue ? speedOverride.Value : playbackSpeed,
                startTime);
            _isPlaying = playOnBind;
            ApplyCurrentSample();
        }

        /// <summary>Crossfades to a clip registered on <see cref="CharacterProfile"/> by its <paramref name="clipId"/>.</summary>
        public void CrossfadeToRegisteredClip(
            string clipId,
            float durationSeconds,
            bool nextLoop = true,
            float nextPlaybackSpeed = 1f,
            float nextStartTime = 0f)
        {
            if (_characterProfile == null)
            {
                throw new InvalidOperationException("Call BindProfile before CrossfadeToRegisteredClip.");
            }

            _crossfader.CrossfadeToClip(
                _characterProfile.Profile,
                clipId,
                durationSeconds,
                nextLoop,
                nextPlaybackSpeed,
                nextStartTime);
            _isPlaying = true;
            ApplyCurrentSample();
        }

        /// <summary>Starts or resumes playback.</summary>
        public void Play() => _isPlaying = _crossfader != null && _crossfader.CurrentClip != null;

        /// <summary>Pauses playback at the current time.</summary>
        public void Pause() => _isPlaying = false;

        /// <summary>Stops playback and resets the primary clip cursor to time 0.</summary>
        public void Stop()
        {
            _isPlaying = false;
            if (_crossfader != null && _crossfader.CurrentClip != null)
            {
                _crossfader.Play(_crossfader.CurrentClip, loop, playbackSpeed, 0f);
                ApplyCurrentSample();
            }
        }

        /// <summary>
        /// Advances playback (and any active crossfade) by <paramref name="deltaTimeSeconds"/>,
        /// writes into <see cref="CurrentBuffer"/>, and applies to the bound rig without allocating.
        /// </summary>
        public int AdvanceBy(float deltaTimeSeconds)
        {
            if (_crossfader == null || _poseBuffer == null)
            {
                throw new InvalidOperationException("No SomaClip or RuntimeClipPlayer is bound.");
            }

            _crossfader.Advance(deltaTimeSeconds, _poseBuffer);
            return ApplyBufferToRig();
        }

        /// <summary>
        /// Evaluates the primary bound clip at <paramref name="timeSeconds"/> (cancelling any active
        /// crossfade) into <see cref="CurrentBuffer"/> and applies it immediately to the bound rig.
        /// </summary>
        public int SampleAt(float timeSeconds)
        {
            if (_crossfader == null || _crossfader.CurrentClip == null || _poseBuffer == null)
            {
                throw new InvalidOperationException("No SomaClip or RuntimeClipPlayer is bound.");
            }

            _crossfader.Play(_crossfader.CurrentClip, loop, playbackSpeed, timeSeconds);
            return ApplyCurrentSample();
        }

        private void EnsureBuffers(Skeleton target)
        {
            if (_crossfader == null || !ReferenceEquals(_crossfader.Target, target))
            {
                _crossfader = new RuntimeClipCrossfader(target)
                {
                    Diagnostics = _diagnostics,
                };
                _poseBuffer = new RuntimePoseBuffer(target);
            }
            else
            {
                _crossfader.Diagnostics = _diagnostics;
            }
        }

        private int ApplyCurrentSample()
        {
            _crossfader.Sample(_poseBuffer);
            return ApplyBufferToRig();
        }

        private int ApplyBufferToRig()
        {
            if (_customApplier != null)
            {
                if (!_poseBuffer.TryValidate(_diagnostics))
                {
                    return 0;
                }

                _customApplier(_poseBuffer);
                return 0;
            }

            return _boneBinding != null ? _boneBinding.Apply(_poseBuffer, _rootReference, _diagnostics) : 0;
        }
    }
}
