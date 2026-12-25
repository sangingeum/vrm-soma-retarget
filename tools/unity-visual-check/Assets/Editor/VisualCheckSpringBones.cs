using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UniVRM10;

namespace UnityVisualCheck.Editor
{
    /// <summary>
    /// Steps the VRM 1.0 spring-bone runtime of one loaded character and measures what the
    /// simulation did, for the sequence renderer.
    ///
    /// Runtime: in an edit-mode batch-mode session (no player loop, Application.isPlaying false)
    /// the UniVRM loader creates <c>Vrm10FastSpringboneRuntimeStandalone</c>; its InitializeAsync is
    /// gated on Application.isPlaying and builds nothing, so the buffer is built explicitly with
    /// <c>ReconstructSpringBone</c>. At the clip's first frame the spring joints are reset to their
    /// rest local rotation with <c>RestoreInitialTransform</c> (tails at the posed transforms, zero
    /// velocity); every clip frame then calls <c>Process</c> with a fixed 1/30 s delta after the
    /// frame's pose is applied and before the meshes are baked. Process schedules the fast
    /// spring-bone job chain (pull transforms, integrate, push transforms) and completes it, so the
    /// result depends only on the clip's poses and the fixed step, never on the editor clock.
    ///
    /// The measurement compares each spring joint with the rigid pose it would have if its local
    /// rotation never changed: rigid world rotation = anchor world rotation x rest offset, and the
    /// chain tail's rigid world position = anchor.localToWorldMatrix x rest local position. A rigid
    /// run (spring bones off) therefore reports zero on every frame.
    /// </summary>
    public sealed class SpringBoneSimulation
    {
        /// <summary>Fixed simulation step per clip frame, seconds (the clips are 30 fps).</summary>
        public const float StepSeconds = 1f / 30f;

        public const string RuntimeDescription =
            "UniVRM Vrm10FastSpringboneRuntimeStandalone (fast spring-bone job runtime), stepped explicitly in batch mode: ReconstructSpringBone, RestoreInitialTransform at frame 0, Process(1/30 s) after each frame's pose";

        public const string OffDescription =
            "off (rigid: spring-bone joints follow their parents with the rest local rotation)";

        private sealed class JointState
        {
            public Transform Transform;
            public Transform Anchor;
            public Quaternion RigidOffset;
            public bool IsSkirt;
            public string Name;
        }

        private sealed class ChainState
        {
            public Transform Anchor;
            public Transform Tail;
            public Vector3 TailLocalInAnchor;
            public bool IsSkirt;
            public string TailName;
        }

        private readonly bool _enabled;
        private readonly IVrm10SpringBoneRuntime _runtime;
        private readonly string _runtimeName;
        private readonly List<JointState> _joints = new List<JointState>();
        private readonly List<ChainState> _chains = new List<ChainState>();

        private int _springCount;
        private int _skirtSpringCount;
        private int _skirtJointCount;
        private int _colliderCount;
        private int _colliderGroupCount;

        private float _maxAngle;
        private string _maxAngleJoint = string.Empty;
        private int _maxAngleFrame = -1;
        private float _maxSkirtAngle;
        private string _maxSkirtAngleJoint = string.Empty;
        private int _maxSkirtAngleFrame = -1;
        private float _maxSkirtTail;
        private string _maxSkirtTailName = string.Empty;
        private int _maxSkirtTailFrame = -1;

        private SpringBoneSimulation(Vrm10Instance instance, bool enabled, IVrm10SpringBoneRuntime runtime)
        {
            _enabled = enabled;
            _runtime = runtime;
            _runtimeName = runtime != null ? runtime.GetType().Name : "none";
            Capture(instance);
        }

        public static SpringBoneSimulation Create(Vrm10Instance instance, bool enabled)
        {
            if (instance == null)
            {
                throw new ArgumentNullException(nameof(instance));
            }

            IVrm10SpringBoneRuntime runtime = null;
            if (enabled)
            {
                runtime = instance.Runtime.SpringBone;
                if (runtime == null)
                {
                    throw new InvalidOperationException("the loaded VRM instance exposes no spring-bone runtime");
                }

                if (!runtime.ReconstructSpringBone())
                {
                    throw new InvalidOperationException("the spring-bone runtime did not reconstruct its buffer");
                }
            }

            return new SpringBoneSimulation(instance, enabled, runtime);
        }

        private void Capture(Vrm10Instance instance)
        {
            var springBone = instance.SpringBone;
            if (springBone == null)
            {
                return;
            }

            if (springBone.ColliderGroups != null)
            {
                _colliderGroupCount = springBone.ColliderGroups.Count;
                for (var i = 0; i < springBone.ColliderGroups.Count; i++)
                {
                    var group = springBone.ColliderGroups[i];
                    if (group != null && group.Colliders != null)
                    {
                        _colliderCount += group.Colliders.Count;
                    }
                }
            }

            if (springBone.Springs == null)
            {
                return;
            }

            _springCount = springBone.Springs.Count;
            for (var s = 0; s < springBone.Springs.Count; s++)
            {
                var spring = springBone.Springs[s];
                if (spring == null || spring.Joints == null || spring.Joints.Count == 0)
                {
                    continue;
                }

                var first = spring.Joints[0];
                if (first == null || first.transform.parent == null)
                {
                    continue;
                }

                // The chain anchor is rigid with the humanoid skeleton (the parent of the first
                // spring joint, itself either a humanoid bone or a rigid child of one), so its
                // current world transform carries the whole chain's rigid reference pose.
                var anchor = first.transform.parent;
                var chainIsSkirt = false;
                for (var j = 0; j < spring.Joints.Count; j++)
                {
                    var joint = spring.Joints[j];
                    if (joint == null)
                    {
                        continue;
                    }

                    var jointIsSkirt = joint.transform.name.IndexOf("Skirt", StringComparison.OrdinalIgnoreCase) >= 0;
                    chainIsSkirt |= jointIsSkirt;
                    if (jointIsSkirt)
                    {
                        _skirtJointCount++;
                    }

                    _joints.Add(new JointState
                    {
                        Transform = joint.transform,
                        Anchor = anchor,
                        RigidOffset = Quaternion.Inverse(anchor.rotation) * joint.transform.rotation,
                        IsSkirt = jointIsSkirt,
                        Name = joint.transform.name,
                    });
                }

                if (chainIsSkirt)
                {
                    _skirtSpringCount++;
                }

                var last = spring.Joints[spring.Joints.Count - 1];
                if (last != null)
                {
                    var tail = last.transform;
                    _chains.Add(new ChainState
                    {
                        Anchor = anchor,
                        Tail = tail,
                        TailLocalInAnchor = anchor.worldToLocalMatrix.MultiplyPoint3x4(tail.position),
                        IsSkirt = chainIsSkirt,
                        TailName = tail.name,
                    });
                }
            }
        }

        /// <summary>Returns every spring joint to its rest local rotation and zeroes the tails.</summary>
        public void Reset()
        {
            if (!_enabled)
            {
                return;
            }

            _runtime.RestoreInitialTransform();
        }

        /// <summary>Advances the simulation one fixed step and records the frame's deviation from rigid.</summary>
        public void Step(int frame)
        {
            if (_enabled)
            {
                _runtime.Process(StepSeconds);
            }

            Measure(frame);
        }

        private void Measure(int frame)
        {
            for (var i = 0; i < _joints.Count; i++)
            {
                var joint = _joints[i];
                var rigid = joint.Anchor.rotation * joint.RigidOffset;
                var angle = Quaternion.Angle(joint.Transform.rotation, rigid);
                if (angle > _maxAngle)
                {
                    _maxAngle = angle;
                    _maxAngleJoint = joint.Name;
                    _maxAngleFrame = frame;
                }

                if (joint.IsSkirt && angle > _maxSkirtAngle)
                {
                    _maxSkirtAngle = angle;
                    _maxSkirtAngleJoint = joint.Name;
                    _maxSkirtAngleFrame = frame;
                }
            }

            for (var i = 0; i < _chains.Count; i++)
            {
                var chain = _chains[i];
                if (!chain.IsSkirt)
                {
                    continue;
                }

                var rigidTail = chain.Anchor.localToWorldMatrix.MultiplyPoint3x4(chain.TailLocalInAnchor);
                var displacement = Vector3.Distance(chain.Tail.position, rigidTail);
                if (displacement > _maxSkirtTail)
                {
                    _maxSkirtTail = displacement;
                    _maxSkirtTailName = chain.TailName;
                    _maxSkirtTailFrame = frame;
                }
            }
        }

        /// <summary>Adds a failure when the simulation is on but no spring joint moved.</summary>
        public void Validate(string characterName, List<string> failures)
        {
            if (!_enabled || _joints.Count == 0)
            {
                return;
            }

            if (_maxAngle <= 0f)
            {
                failures.Add(characterName + ": spring bones are on but no spring joint moved away from the rigid pose (max angle 0 deg)");
            }

            if (_skirtJointCount > 0 && (_maxSkirtAngle <= 0f || _maxSkirtTail <= 0f))
            {
                failures.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}: spring bones are on but the skirt stayed rigid (max skirt joint angle {1:0.000} deg, max skirt tail displacement {2:0.00000} m)",
                    characterName,
                    _maxSkirtAngle,
                    _maxSkirtTail));
            }
        }

        public SequenceSpringBoneReport ToReport()
        {
            return new SequenceSpringBoneReport
            {
                enabled = _enabled,
                runtime = _enabled ? RuntimeDescription : OffDescription,
                runtimeType = _runtimeName,
                stepSeconds = _enabled ? StepSeconds : 0f,
                springs = _springCount,
                joints = _joints.Count,
                skirtSprings = _skirtSpringCount,
                skirtJoints = _skirtJointCount,
                colliders = _colliderCount,
                colliderGroups = _colliderGroupCount,
                maxJointAngleFromRigidDeg = _maxAngle,
                maxJointAngleFromRigidJoint = _maxAngleJoint,
                maxJointAngleFromRigidFrame = _maxAngleFrame,
                maxSkirtJointAngleFromRigidDeg = _maxSkirtAngle,
                maxSkirtJointAngleFromRigidJoint = _maxSkirtAngleJoint,
                maxSkirtJointAngleFromRigidFrame = _maxSkirtAngleFrame,
                maxSkirtTailDisplacementM = _maxSkirtTail,
                maxSkirtTailDisplacementJoint = _maxSkirtTailName,
                maxSkirtTailDisplacementFrame = _maxSkirtTailFrame,
            };
        }
    }
}
