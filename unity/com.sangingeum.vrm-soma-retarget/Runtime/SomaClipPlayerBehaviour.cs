using System;
using UnityEngine;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;

namespace VrmSomaRetarget.Unity
{
    /// <summary>
    /// Unity runtime component that plays a <see cref="SomaClip"/> or <see cref="Soma77Clip"/>
    /// directly in memory via <see cref="RuntimeClipPlayer"/> and a reusable
    /// <see cref="RuntimePoseBuffer"/>, without creating or reading <c>.vrma</c> files.
    /// </summary>
    public sealed class SomaClipPlayerBehaviour : MonoBehaviour
    {
        [SerializeField] private Animator targetAnimator;
        [SerializeField] private bool loop = true;
        [SerializeField] private float playbackSpeed = 1f;
        [SerializeField] private bool playOnBind = true;

        private RuntimeClipPlayer _player;
        private RuntimePoseBuffer _poseBuffer;
        private HumanoidBoneBinding _boneBinding;
        private Action<RuntimePoseBuffer> _customApplier;
        private Transform _rootReference;
        private float _currentTime;
        private bool _isPlaying;

        /// <summary>The active runtime clip player, or null before a clip is bound.</summary>
        public RuntimeClipPlayer Player => _player;

        /// <summary>The reusable per-frame pose buffer updated on each sample.</summary>
        public RuntimePoseBuffer CurrentBuffer => _poseBuffer;

        /// <summary>Current playback cursor in seconds.</summary>
        public float CurrentTime => _currentTime;

        /// <summary>Whether playback advances automatically in <c>Update</c>.</summary>
        public bool IsPlaying => _isPlaying;

        /// <summary>Whether playback wraps at the end of the clip.</summary>
        public bool Loop
        {
            get => loop;
            set => loop = value;
        }

        /// <summary>Playback rate multiplier (1.0 = normal speed).</summary>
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
            if (!_isPlaying || _player == null || _poseBuffer == null)
            {
                return;
            }

            _currentTime += Time.deltaTime * playbackSpeed;
            SampleAt(_currentTime);

            if (!loop && _player.DurationSeconds > 0f && _currentTime >= _player.DurationSeconds)
            {
                _isPlaying = false;
            }
        }

        /// <summary>
        /// Retargets a 30-joint <see cref="SomaClip"/> onto <paramref name="targetSkeleton"/> once
        /// and binds it to <see cref="targetAnimator"/> (or <paramref name="binding"/>) for direct
        /// allocation-free runtime playback.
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

            _player = player;
            _poseBuffer = new RuntimePoseBuffer(player.Target);
            _customApplier = null;
            _rootReference = rootReference != null ? rootReference : transform;

            if (binding != null)
            {
                _boneBinding = binding;
            }
            else if (targetAnimator != null)
            {
                _boneBinding = HumanoidBoneBinding.FromAnimator(targetAnimator, player.Target);
            }
            else
            {
                _boneBinding = null;
            }

            _currentTime = 0f;
            _isPlaying = playOnBind;
            SampleAt(0f);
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

            _player = player;
            _poseBuffer = new RuntimePoseBuffer(player.Target);
            _boneBinding = null;
            _customApplier = applier;
            _rootReference = transform;
            _currentTime = 0f;
            _isPlaying = playOnBind;
            SampleAt(0f);
        }

        /// <summary>Starts or resumes playback.</summary>
        public void Play() => _isPlaying = _player != null;

        /// <summary>Pauses playback at the current time.</summary>
        public void Pause() => _isPlaying = false;

        /// <summary>Stops playback and resets the cursor to time 0.</summary>
        public void Stop()
        {
            _isPlaying = false;
            _currentTime = 0f;
            if (_player != null && _poseBuffer != null)
            {
                SampleAt(0f);
            }
        }

        /// <summary>
        /// Evaluates the bound clip at <paramref name="timeSeconds"/> into <see cref="CurrentBuffer"/>
        /// and applies it immediately to the bound rig. Returns the number of bone transforms updated
        /// (or 0 if using a custom applier).
        /// </summary>
        public int SampleAt(float timeSeconds)
        {
            if (_player == null || _poseBuffer == null)
            {
                throw new InvalidOperationException("No SomaClip or RuntimeClipPlayer is bound.");
            }

            _currentTime = timeSeconds;
            _player.Sample(timeSeconds, _poseBuffer, loop);

            if (_customApplier != null)
            {
                _customApplier(_poseBuffer);
                return 0;
            }

            return _boneBinding != null ? _boneBinding.Apply(_poseBuffer, _rootReference) : 0;
        }
    }
}
