// Local-only Obi skirt cloth rig for the sequence renderer: compiled only when OBI_PRESENT is defined.
//
// Obi is a paid Unity Asset Store package and is not part of this repository. Drop a licensed
// Obi 7.2 install under Assets/Obi and define OBI_PRESENT (see the README, "Obi cloth (local, not
// distributed)") and this rig appears; in a clean checkout without Obi it compiles to nothing and
// no committed code references an Obi type.
#if OBI_PRESENT
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using UniVRM10;
using Obi;

namespace UnityVisualCheck.Editor
{
    /// <summary>
    /// Registers the local Obi skirt cloth rig with the editor assembly's factory seam
    /// (<see cref="SkirtCloth.Factory"/>) when the editor loads (also in -batchmode).
    /// </summary>
    [InitializeOnLoad]
    public static class ObiSkirtClothRegistration
    {
        static ObiSkirtClothRegistration()
        {
            SkirtCloth.Factory = SkirtClothRig.Create;
        }
    }

    /// <summary>
    /// The Obi 7.2 skinned-cloth skirt rig of one loaded character, driven by the sequence renderer.
    ///
    /// Rig (<see cref="Create"/>): the skirt sub-mesh SkirtLookup finds (humanis-default:
    /// Body.baked sub-mesh 1, 138 vertices, 220 triangles) is cut into a stand-alone mesh, welded by
    /// an <c>ObiSkinnedClothBlueprint</c> (132 particles) and simulated by an <c>ObiSkinnedCloth</c>
    /// in an <c>ObiSolver</c> (Burst backend) with an <c>ObiSkinnedClothRenderer</c> (the render
    /// system that pushes the animated skeleton into the skin constraint targets every step).
    ///
    /// Pins: the waistband particles - the particles whose skirt vertices carry skin weight on
    /// the hips bone (33 vertices; their hips weight is about 0.3, the rest on the skirt chains) -
    /// are held on the Hips bone: inverse mass zero and their position set from the Hips
    /// transform every frame, the same thing an Obi static particle attachment does at simulation
    /// start. Everything below the waistband simulates.
    ///
    /// Collision: five capsule <c>ObiCollider</c>s (CapsuleCollider + ObiCollider on a plain child
    /// object of the solver, repositioned from the humanoid bones every frame): Hips (hips to
    /// spine, 0.12 m), UpperLeg L/R (0.06 m, starting 12 % of the thigh below the hip joint: the
    /// seated thigh must not swallow the waistband ring pinned on the Hips bone) and LowerLeg L/R
    /// (knee to ankle, 0.05 m). The VRM's own spring colliders are not reused: they are spheres
    /// placed for the spring-bone chains (hair, sleeves, the two upper-leg groups), and the leg
    /// capsules cover the same thigh volume the skirt has to slide over. The pinned waistband
    /// particles keep an inverse mass of 0, so a collision cannot push them: where the seated
    /// thigh folds against the waistband ring they stay inside the upper-leg capsule (reported:
    /// colliderOverlapPinnedSamples / worstPinnedOverlapClearanceM); the simulated cloth is
    /// collision-resolved (reported: colliderOverlapFreeSamples / worstFreeOverlapClearanceM).
    ///
    /// Material: Obi's cloth defaults (stretch compliance 0, bending compliance 0.01 with max
    /// bending 0.025, air drag and lift 0.05, no self collisions), tethers off (at the default
    /// 1.02 tether scale a hem particle could not move more than 2 % past its rest distance from
    /// the waistband, which would freeze the skirt; the distance constraints already keep the mesh
    /// from stretching), solver gravity (0, -9.81, 0), damping 0.05, 4 substeps per 1/30 s step
    /// (1/120 s substeps) and 4/2/2/2 distance/bending/skin/collision iterations. The skin
    /// constraints get radius 0.30 m instead of the blueprint's 0.05 m, so a particle may hang
    /// and swing up to 30 cm away from the rigid skinned skirt (the skinned skeleton), with the
    /// blueprint's 0.10 m backstop keeping it in front of its skinned surface; their compliance
    /// stays 0 (hard limit).
    ///
    /// Skinning: the skin constraint targets are the animated skeleton's skirt bones, so the
    /// sequence renderer holds the skirt spring joints at their rest local rotation while the
    /// cloth drives the skirt (SpringBoneSimulation.Create(..., skipSkirtJoints: true)) - the
    /// sleeves, bust and hair springs keep running.
    ///
    /// Stepping: a fixed 1/30 s per clip frame, deterministic: after the frame's pose is applied
    /// and the springs have been stepped, the collider capsules are moved to the humanoid bones
    /// and the collider world updated, the pinned particles are placed from the Hips transform,
    /// then <c>ObiSolver.StartSimulation(1/30 s, 1)</c> and <c>CompleteSimulation()</c>. In a
    /// batch-mode edit-mode session the solver's collision world is initialised by hand (the
    /// same workaround as ObiSkirtSmoke: Unity does not call Awake on the BurstCollisionWorld
    /// object the Burst solver creates) and the solver is driven explicitly instead of by the
    /// player loop.
    ///
    /// Rendering: the sequence renderer draws world-space snapshot meshes of the baked skinned
    /// meshes. <see cref="WriteSkirtVertices"/> moves the 138 skirt vertices of that world mesh
    /// to the cloth deformation - the skin map's particle-to-vertex blend, the formula Obi's own
    /// cloth mesh update job evaluates (particle position x the particle's bind pose, blended by
    /// the vertex's particle influences; cloth particles have identity orientation, so the rest
    /// normals stay valid and are kept).
    /// </summary>
    public sealed class SkirtClothRig : ISkirtClothRig
    {
        // --- solver ---
        /// <summary>Fixed simulation step per clip frame, seconds (the clips are 30 fps).</summary>
        public const float StepSeconds = 1f / 30f;

        /// <summary>Obi's default 4 substeps per step: 1/120 s per substep.</summary>
        public const int Substeps = 4;

        /// <summary>Solver steps run at the clip's first frame before frame 0 is measured or drawn (1/30 s each: 2 s of settling on the frame-0 pose).</summary>
        public const int WarmupSteps = 60;

        /// <summary>Gravity, m/s^2 (the solver transform is identity, so this is world down).</summary>
        public const float GravityY = -9.81f;

        /// <summary>Velocity lost per second (Oni.SolverParameters.damping), 0..1.</summary>
        public const float SolverDamping = 0.05f;

        // --- cloth material ---
        /// <summary>Skin constraint radius: how far a particle may be from its skinned (rigid skirt) position. The blueprint's default is 0.05 m.</summary>
        public const float SkinRadiusM = 0.30f;

        /// <summary>Skin constraint backstop sphere radius (the blueprint's default 0.10 m): keeps the cloth in front of its skinned surface.</summary>
        public const float SkinBackstopRadiusM = 0.10f;

        public const float StretchCompliance = 0f;
        public const float BendCompliance = 0.01f;
        public const float MaxBending = 0.025f;
        public const float Drag = 0.05f;
        public const float Lift = 0.05f;
        public const bool TethersEnabled = false;
        public const bool SelfCollisions = false;
        public const int DistanceIterations = 4;
        public const int BendingIterations = 2;
        public const int SkinIterations = 2;
        public const int CollisionIterations = 2;

        // --- body colliders (capsules along the humanoid bones) ---
        public const float HipsRadiusM = 0.12f;
        public const float UpperLegRadiusM = 0.06f;
        public const float LowerLegRadiusM = 0.05f;

        /// <summary>Fraction of the thigh the upper-leg capsule leaves uncovered at the hip joint (0.12 of 0.36 m = 4.3 cm): the seated thigh must not swallow the waistband ring that is pinned on the Hips bone.</summary>
        public const float UpperLegHeadFraction = 0.12f;

        /// <summary>A waistband vertex carries skin weight on the hips bone (any influence on the Hips bone: the waistband's hips weight is about 0.3 on average, the rest on the skirt chains).</summary>
        public const float WaistbandHipsWeight = 0.01f;

        private sealed class BodyCollider
        {
            public string Name;
            public Transform Head;
            public Transform Tail;
            public float Radius;
            public float HeadFraction;
            public GameObject Object;
            public CapsuleCollider Capsule;
            public ObiCollider Collider;
            public Vector3 HeadWorld;
            public Vector3 TailWorld;
            public float Length;
        }

        private readonly SkirtLookup.SkirtInfo _skirt;
        private readonly Mesh _skirtMesh;
        private readonly GameObject _solverGo;
        private readonly GameObject _clothGo;
        private readonly ObiSolver _solver;
        private readonly ObiSkinnedCloth _cloth;
        private readonly ObiSkinnedClothRenderer _clothRenderer;
        private readonly ObiSkinnedClothBlueprint _blueprint;
        private readonly Transform _hips;

        private readonly int _particleCount;
        private readonly int[] _solverIndex;
        private readonly Vector3[] _restPosition;
        private readonly float[] _particleRadius;
        private readonly int[] _boneOffset;
        private readonly int[] _boneInfluenceBone;
        private readonly float[] _boneInfluenceWeight;
        private readonly Transform[] _skinBones;
        private readonly Matrix4x4[] _bindPoses;
        private readonly Vector3[] _skirtVertices;
        private readonly int[] _vertexOffset;
        private readonly int[] _vertexParticle;
        private readonly float[] _vertexWeight;
        private readonly Matrix4x4[] _particleBindPose;

        private readonly int[] _pinParticles;
        private readonly bool[] _isPinned;
        private readonly Vector3[] _pinOffsets;
        private readonly List<BodyCollider> _colliders = new List<BodyCollider>();

        private readonly Matrix4x4[] _boneDeform;
        private readonly List<float> _displacements = new List<float>();
        private float _maxDisplacement;
        private int _maxDisplacementFrame = -1;
        private int _maxDisplacementParticle = -1;
        private float _sumDisplacement;
        private float _minClearance = float.PositiveInfinity;
        private int _minClearanceFrame = -1;
        private long _overlapSamples;
        private int[] _overlapsByCollider;
        private long _overlapPinnedSamples;
        private long _overlapFreeSamples;
        private long _overlapDeeper01;
        private long _overlapDeeper02;
        private long _overlapDeeper05;
        private long _overlapDeeper08;
        private int _overlapFrames;
        private int _firstOverlapFrame = -1;
        private int _lastOverlapFrame = -1;
        private float _worstOverlapClearance = float.PositiveInfinity;
        private int _worstOverlapFrame = -1;
        private int _worstOverlapParticle = -1;
        private int _worstOverlapCollider = -1;
        private float _worstFreeOverlapClearance = float.PositiveInfinity;
        private int _worstFreeOverlapFrame = -1;
        private float _worstPinnedOverlapClearance = float.PositiveInfinity;
        private int _worstPinnedOverlapFrame = -1;
        private int _solverSteps;
        private int _warmupFrames;
        private float _rigidReferenceError = -1f;
        private bool _initialised;
        private bool _disposed;

        private SkirtClothRig(Vrm10Instance instance, SkirtLookup.SkirtInfo skirt)
        {
            _skirt = skirt;
            _skirtMesh = SkirtLookup.BuildSkirtMesh(skirt.renderer, skirt);
            _skirtVertices = _skirtMesh.vertices;

            _hips = instance.Humanoid.GetBoneTransform(HumanBodyBones.Hips);
            if (_hips == null)
            {
                throw new InvalidOperationException("the loaded rig has no humanoid hips bone");
            }

            _solverGo = new GameObject("ObiSkirtClothSolver");
            _solver = _solverGo.AddComponent<ObiSolver>();
            _solver.simulateWhenInvisible = true;
            _solver.substeps = Substeps;
            _solver.gravity = new Vector3(0f, GravityY, 0f);
            _solver.parameters.damping = SolverDamping;
            _solver.distanceConstraintParameters.iterations = DistanceIterations;
            _solver.bendingConstraintParameters.iterations = BendingIterations;
            _solver.skinConstraintParameters.iterations = SkinIterations;
            _solver.collisionConstraintParameters.iterations = CollisionIterations;

            // The cloth object sits at the solver's origin (identity transform): the blueprint's
            // particles and the default skin map's particle bind poses are in the skirt mesh's
            // space, so solver space and mesh space have to coincide.
            _clothGo = new GameObject("ObiSkirtCloth");
            _clothGo.transform.SetParent(_solverGo.transform, false);
            _clothGo.transform.localPosition = Vector3.zero;
            _clothGo.transform.localRotation = Quaternion.identity;
            _clothGo.transform.localScale = Vector3.one;

            var smr = _clothGo.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = _skirtMesh;
            smr.bones = skirt.renderer.bones;
            smr.rootBone = skirt.renderer.rootBone;
            smr.sharedMaterials = new[] { skirt.renderer.sharedMaterials[skirt.submeshIndex] };
            smr.enabled = false;

            _cloth = _clothGo.AddComponent<ObiSkinnedCloth>();

            _blueprint = ScriptableObject.CreateInstance<ObiSkinnedClothBlueprint>();
            _blueprint.name = "ObiSkirtClothBlueprint";
            _blueprint.inputMesh = _skirtMesh;
            _blueprint.scale = Vector3.one;
            _blueprint.rotation = Quaternion.identity;
            _blueprint.vertexWeldDistance = 0.0001f;
            _blueprint.minimumParticleSize = 0f;
            _blueprint.GenerateImmediate();
            _cloth.skinnedClothBlueprint = _blueprint;

            // Batch-mode edit-mode workaround (as ObiSkirtSmoke): the Burst solver creates the
            // BurstCollisionWorld object and Unity does not call Awake on it, so its grid is never
            // allocated and it is never registered with the collider world; initialise it by hand.
            var burstColliderWorld = UnityEngine.Object.FindAnyObjectByType<BurstColliderWorld>();
            var colliderWorld = ObiColliderWorld.GetInstance();
            if (burstColliderWorld != null && (colliderWorld.implementations == null || !colliderWorld.implementations.Contains(burstColliderWorld)))
            {
                burstColliderWorld.Awake();
            }

            colliderWorld.SetDirty();
            colliderWorld.UpdateWorld(0f);

            // The renderer registers the skinned-cloth render system (the system that pushes the
            // animated skeleton onto the skin constraint targets on every solver step).
            _clothRenderer = _clothGo.AddComponent<ObiSkinnedClothRenderer>();

            // Build the render system's batches (skinmap, mesh and skeleton data) once.
            _solver.Render(0f);
            _solver.PushSolverParameters();

            if (!_cloth.isLoaded)
            {
                throw new InvalidOperationException("the Obi skirt cloth actor was not loaded into the solver");
            }

            // --- material: Obi's cloth defaults, tethers off, skin radius raised ---
            _cloth.distanceConstraintsEnabled = true;
            _cloth.stretchingScale = 1f;
            _cloth.stretchCompliance = StretchCompliance;
            _cloth.bendConstraintsEnabled = true;
            _cloth.bendCompliance = BendCompliance;
            _cloth.maxBending = MaxBending;
            _cloth.aerodynamicsEnabled = true;
            _cloth.drag = Drag;
            _cloth.lift = Lift;
            _cloth.tetherConstraintsEnabled = TethersEnabled;
            _cloth.selfCollisions = SelfCollisions;

            var skinConstraints = _blueprint.GetConstraintsByType(Oni.ConstraintType.Skin) as ObiConstraints<ObiSkinConstraintsBatch>;
            if (skinConstraints == null || skinConstraints.batchCount == 0)
            {
                throw new InvalidOperationException("the skirt blueprint has no skin constraints");
            }

            var skinBatch = skinConstraints.batches[0];
            for (var i = 0; i < skinBatch.activeConstraintCount; i++)
            {
                skinBatch.skinRadiiBackstop[i * 3] = SkinRadiusM;
                skinBatch.skinRadiiBackstop[i * 3 + 1] = SkinBackstopRadiusM;
                skinBatch.skinRadiiBackstop[i * 3 + 2] = 0f;
                skinBatch.skinCompliance[i] = 0f;
            }

            _cloth.SetConstraintsDirty(Oni.ConstraintType.Skin);

            // --- snapshots of the particle data and the skin maps ---
            _particleCount = _cloth.particleCount;
            _solverIndex = new int[_particleCount];
            _restPosition = new Vector3[_particleCount];
            _particleRadius = new float[_particleCount];
            for (var i = 0; i < _particleCount; i++)
            {
                _solverIndex[i] = _cloth.solverIndices[i];
                _restPosition[i] = _blueprint.positions[i];
                _particleRadius[i] = _blueprint.principalRadii[i].x;
            }

            var skinMap = _clothRenderer.skinMap;
            if (skinMap == null)
            {
                throw new InvalidOperationException("the Obi skinned cloth renderer has no skin map");
            }

            var bonesOnParticles = skinMap.bonesOnParticles;
            _boneOffset = new int[bonesOnParticles.influenceOffsets.count];
            for (var i = 0; i < _boneOffset.Length; i++)
            {
                _boneOffset[i] = bonesOnParticles.influenceOffsets[i];
            }

            var boneInfluenceCount = bonesOnParticles.influences.count;
            _boneInfluenceBone = new int[boneInfluenceCount];
            _boneInfluenceWeight = new float[boneInfluenceCount];
            for (var k = 0; k < boneInfluenceCount; k++)
            {
                var influence = bonesOnParticles.influences[k];
                _boneInfluenceBone[k] = influence.index;
                _boneInfluenceWeight[k] = influence.weight;
            }

            var particlesOnVertices = skinMap.particlesOnVertices;
            _vertexOffset = new int[particlesOnVertices.influenceOffsets.count];
            for (var i = 0; i < _vertexOffset.Length; i++)
            {
                _vertexOffset[i] = particlesOnVertices.influenceOffsets[i];
            }

            var vertexInfluenceCount = particlesOnVertices.influences.count;
            _vertexParticle = new int[vertexInfluenceCount];
            _vertexWeight = new float[vertexInfluenceCount];
            for (var k = 0; k < vertexInfluenceCount; k++)
            {
                var influence = particlesOnVertices.influences[k];
                _vertexParticle[k] = influence.index;
                _vertexWeight[k] = influence.weight;
            }

            _particleBindPose = new Matrix4x4[skinMap.bindPoses.count];
            for (var k = 0; k < _particleBindPose.Length; k++)
            {
                _particleBindPose[k] = skinMap.bindPoses[k];
            }

            _skinBones = skirt.renderer.bones;
            _bindPoses = _skirtMesh.bindposes;
            _boneDeform = new Matrix4x4[_skinBones.Length];

            // --- the waistband pins ---
            var boneWeights = _skirtMesh.boneWeights;
            var waistband = new bool[_skirtVertices.Length];
            for (var v = 0; v < waistband.Length; v++)
            {
                var w = boneWeights[v];
                var hipsWeight = HipsWeight(w.boneIndex0, w.weight0) + HipsWeight(w.boneIndex1, w.weight1)
                                 + HipsWeight(w.boneIndex2, w.weight2) + HipsWeight(w.boneIndex3, w.weight3);
                waistband[v] = hipsWeight >= WaistbandHipsWeight;
            }

            var pinned = new List<int>();
            var waistbandVertices = 0;
            for (var v = 0; v < waistband.Length; v++)
            {
                if (waistband[v])
                {
                    waistbandVertices++;
                }
            }
            var clusters = _blueprint.topology.clusters;
            for (var c = 0; c < clusters.Count; c++)
            {
                var member = clusters[c].vertexIndices;
                if (member == null)
                {
                    continue;
                }

                for (var m = 0; m < member.Count; m++)
                {
                    var v = member[m];
                    if (v >= 0 && v < waistband.Length && waistband[v])
                    {
                        pinned.Add(c);
                        break;
                    }
                }
            }

            _pinParticles = pinned.ToArray();
            _isPinned = new bool[_particleCount];
            for (var k = 0; k < _pinParticles.Length; k++)
            {
                _isPinned[_pinParticles[k]] = true;
            }

            _pinOffsets = new Vector3[_pinParticles.Length];
            var hipsToLocal = _hips.worldToLocalMatrix;
            for (var k = 0; k < _pinParticles.Length; k++)
            {
                // the rig is created at the model's rest pose, at the solver's origin (the sequence
                // renderer loads the fixture at position zero, identity rotation): the rest position is world.
                _pinOffsets[k] = hipsToLocal.MultiplyPoint3x4(_restPosition[_pinParticles[k]]);
            }

            // --- body colliders ---
            var humanoid = instance.Humanoid;
            AddCollider("hips", humanoid.GetBoneTransform(HumanBodyBones.Hips), humanoid.GetBoneTransform(HumanBodyBones.Spine), HipsRadiusM, 0f);
            AddCollider("leftUpperLeg", humanoid.GetBoneTransform(HumanBodyBones.LeftUpperLeg), humanoid.GetBoneTransform(HumanBodyBones.LeftLowerLeg), UpperLegRadiusM, UpperLegHeadFraction);
            AddCollider("rightUpperLeg", humanoid.GetBoneTransform(HumanBodyBones.RightUpperLeg), humanoid.GetBoneTransform(HumanBodyBones.RightLowerLeg), UpperLegRadiusM, UpperLegHeadFraction);
            AddCollider("leftLowerLeg", humanoid.GetBoneTransform(HumanBodyBones.LeftLowerLeg), humanoid.GetBoneTransform(HumanBodyBones.LeftFoot), LowerLegRadiusM, 0f);
            AddCollider("rightLowerLeg", humanoid.GetBoneTransform(HumanBodyBones.RightLowerLeg), humanoid.GetBoneTransform(HumanBodyBones.RightFoot), LowerLegRadiusM, 0f);
            _overlapsByCollider = new int[_colliders.Count];

            // --- the pin inverse masses (fixed for the whole run) ---
            for (var k = 0; k < _pinParticles.Length; k++)
            {
                _solver.invMasses[_solverIndex[_pinParticles[k]]] = 0f;
            }

            _rigidReferenceError = MeasureRigidReference();

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH rig: {0} vertices, {1} triangles, {2} particles, {10} waistband vertices, {3} pinned particles, {4} colliders, renderer {5}, skin map {6} vertex influences / {7} particle bone influences, bind poses {8}, rigid reference error {9:0.000000} m",
                skirt.skirtVertexCount,
                skirt.skirtTriangleCount,
                _particleCount,
                _pinParticles.Length,
                _colliders.Count,
                skirt.renderer.name,
                vertexInfluenceCount,
                boneInfluenceCount,
                _particleBindPose.Length,
                _rigidReferenceError,
                waistbandVertices));
        }

        /// <summary>Creates the rig for one loaded character; null when the character has no skirt.</summary>
        public static ISkirtClothRig Create(Vrm10Instance instance, SkinnedMeshRenderer[] renderers, string characterName)
        {
            if (instance == null)
            {
                throw new ArgumentNullException(nameof(instance));
            }

            var skirt = SkirtLookup.Find(renderers);
            if (skirt == null)
            {
                return null;
            }

            return new SkirtClothRig(instance, skirt);
        }

        private float HipsWeight(int boneIndex, float weight)
        {
            if (weight <= 0f || boneIndex < 0 || boneIndex >= _skinBones.Length || _skinBones[boneIndex] == null)
            {
                return 0f;
            }

            return _skinBones[boneIndex].name.IndexOf("Hips", StringComparison.OrdinalIgnoreCase) >= 0 ? weight : 0f;
        }

        private void AddCollider(string name, Transform head, Transform tail, float radius, float headFraction)
        {
            if (head == null || tail == null)
            {
                Console.WriteLine("SKIRT-CLOTH collider " + name + " skipped: the humanoid bone was not found");
                return;
            }

            var go = new GameObject("SkirtCollider_" + name);
            go.transform.SetParent(_solverGo.transform, false);
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.radius = radius;
            capsule.height = 2f * radius;
            capsule.isTrigger = false;
            var collider = go.AddComponent<ObiCollider>();
            // Touch the handle so the collider data exists even if Unity does not call OnEnable on
            // the component in a batch-mode edit-mode session, and keep it in the update block.
            var handle = collider.Handle;
            collider.ForceUpdate();
            _colliders.Add(new BodyCollider
            {
                Name = name,
                Head = head,
                Tail = tail,
                Radius = radius,
                HeadFraction = headFraction,
                Object = go,
                Capsule = capsule,
                Collider = collider,
            });
        }

        /// <summary>
        /// The rigid skinned position of every particle at the rest pose: the skinned skeleton's
        /// bone transforms applied to the particle's bone influences. At the rest pose this has to
        /// reproduce the skirt mesh's own vertex positions transformed with the source renderer
        /// (the solver and mesh space assumption); the error is reported.
        /// </summary>
        private float MeasureRigidReference()
        {
            UpdateBoneDeform();
            var rendererLocalToWorld = _skirt.renderer.transform.localToWorldMatrix;
            var error = 0f;
            for (var i = 0; i < _particleCount; i++)
            {
                var rigid = RigidTarget(i);
                var restWorld = rendererLocalToWorld.MultiplyPoint3x4(_restPosition[i]);
                error = Mathf.Max(error, Vector3.Distance(rigid, restWorld));
            }

            return error;
        }

        private Vector3 RigidTarget(int particle)
        {
            var rest = _restPosition[particle];
            var p = Vector3.zero;
            var start = _boneOffset[particle];
            var end = _boneOffset[particle + 1];
            for (var k = start; k < end; k++)
            {
                var b = _boneInfluenceBone[k];
                if (b < 0 || b >= _boneDeform.Length)
                {
                    continue;
                }

                p += _boneDeform[b].MultiplyPoint3x4(rest) * _boneInfluenceWeight[k];
            }

            return p;
        }

        private void UpdateBoneDeform()
        {
            for (var b = 0; b < _skinBones.Length; b++)
            {
                var bone = _skinBones[b];
                if (bone == null)
                {
                    _boneDeform[b] = Matrix4x4.zero;
                    continue;
                }

                var deform = Matrix4x4.TRS(bone.position, bone.rotation, bone.lossyScale);
                _boneDeform[b] = deform * _bindPoses[b];
            }
        }

        private void UpdateColliders()
        {
            for (var i = 0; i < _colliders.Count; i++)
            {
                var c = _colliders[i];
                var head = c.Head.position;
                var tail = c.Tail.position;
                if (c.HeadFraction > 0f)
                {
                    head = Vector3.Lerp(head, tail, c.HeadFraction);
                }

                var direction = tail - head;
                var length = direction.magnitude;
                c.HeadWorld = head;
                c.TailWorld = tail;
                c.Length = length;
                if (length < 1e-5f)
                {
                    continue;
                }

                c.Capsule.height = length + 2f * c.Radius;
                c.Object.transform.SetPositionAndRotation(head + direction * 0.5f, Quaternion.FromToRotation(Vector3.up, direction / length));
            }

            var colliderWorld = ObiColliderWorld.GetInstance();
            colliderWorld.SetDirty();
            colliderWorld.UpdateWorld(StepSeconds);
        }

        private void UpdatePins()
        {
            if (_pinParticles.Length == 0)
            {
                return;
            }

            var hipsToWorld = _hips.localToWorldMatrix;
            var worldToSolver = _solver.transform.worldToLocalMatrix;
            for (var k = 0; k < _pinParticles.Length; k++)
            {
                var index = _solverIndex[_pinParticles[k]];
                var world = hipsToWorld.MultiplyPoint3x4(_pinOffsets[k]);
                var p = worldToSolver.MultiplyPoint3x4(world);
                var pin = new Vector4(p.x, p.y, p.z, 1f);
                _solver.invMasses[index] = 0f;
                _solver.positions[index] = pin;
                _solver.startPositions[index] = pin;
                _solver.endPositions[index] = pin;
                _solver.prevPositions[index] = pin;
                _solver.velocities[index] = Vector4.zero;
            }
        }

        private void InitialiseParticles()
        {
            UpdateBoneDeform();
            for (var i = 0; i < _particleCount; i++)
            {
                var target = RigidTarget(i);
                var index = _solverIndex[i];
                var p = new Vector4(target.x, target.y, target.z, 1f);
                _solver.positions[index] = p;
                _solver.startPositions[index] = p;
                _solver.endPositions[index] = p;
                _solver.prevPositions[index] = p;
                _solver.velocities[index] = Vector4.zero;
            }
        }

        /// <summary>
        /// Settles the cloth on the clip's first frame, before frame 0 is measured or drawn:
        /// <see cref="WarmupSteps"/> solver steps at the fixed 1/30 s with the frame-0 pose applied.
        /// The pins hold the waistband on the Hips bone, while this model's skirt front and back
        /// chains hang from the upper-leg bones (J_Sec_*_SkirtFront0 / SkirtBack0 are children of
        /// J_Bip_*_UpperLeg; only the side chains are children of the Hips). The rigid skinned
        /// skirt of the first posed frame, which follows the upper legs, is therefore not a valid
        /// rest state for a cloth pinned at the waist: without the warm-up the first solver step
        /// resolves that mismatch in one frame (up to 0.21 m on the walk clip's hem). After the
        /// warm-up the particle velocities are zeroed, so the clip starts from a settled state.
        /// </summary>
        private void WarmUp()
        {
            for (var i = 0; i < WarmupSteps; i++)
            {
                _solver.StartSimulation(StepSeconds, 1);
                _solver.CompleteSimulation();
                _solverSteps += Substeps;
            }

            for (var i = 0; i < _particleCount; i++)
            {
                var index = _solverIndex[i];
                _solver.prevPositions[index] = _solver.positions[index];
                _solver.velocities[index] = Vector4.zero;
            }

            _warmupFrames = WarmupSteps;
        }

        /// <summary>Particle-collider overlaps and the worst clearance of the current state, for the log.</summary>
        private void ReportClearance(string tag)
        {
            var overlaps = 0;
            var worstClearance = float.PositiveInfinity;
            var worstParticle = -1;
            var worstCollider = -1;
            for (var i = 0; i < _particleCount; i++)
            {
                var pos = _solver.positions[_solverIndex[i]];
                var p = new Vector3(pos.x, pos.y, pos.z);
                for (var c = 0; c < _colliders.Count; c++)
                {
                    var collider = _colliders[c];
                    if (collider.Length < 1e-5f)
                    {
                        continue;
                    }

                    var clearance = DistanceToSegment(p, collider.HeadWorld, collider.TailWorld) - (collider.Radius + _particleRadius[i]);
                    if (clearance < 0f)
                    {
                        overlaps++;
                    }

                    if (clearance < worstClearance)
                    {
                        worstClearance = clearance;
                        worstParticle = i;
                        worstCollider = c;
                    }
                }
            }

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH {0}: {1} particle-collider overlaps, worst clearance {2:0.000} m (particle {3}, collider {4})",
                tag,
                overlaps,
                worstClearance,
                worstParticle,
                worstCollider >= 0 ? _colliders[worstCollider].Name : "none"));
        }

        /// <summary>Advances the cloth one fixed clip step and records the frame's measurements.</summary>
        public void Step(int frame)
        {
            if (_disposed)
            {
                return;
            }

            UpdateColliders();
            if (!_initialised)
            {
                InitialiseParticles();
                UpdatePins();
                if (WarmupSteps > 0)
                {
                    WarmUp();
                }

                _initialised = true;
                ReportClearance("settled");
            }

            UpdatePins();

            _solver.StartSimulation(StepSeconds, 1);
            _solver.CompleteSimulation();
            _solverSteps += Substeps;

            Measure(frame);
        }

        private void Measure(int frame)
        {
            UpdateBoneDeform();
            var frameOverlap = false;
            for (var i = 0; i < _particleCount; i++)
            {
                var pos = _solver.positions[_solverIndex[i]];
                var p = new Vector3(pos.x, pos.y, pos.z);
                var rigid = RigidTarget(i);
                var displacement = Vector3.Distance(p, rigid);
                _displacements.Add(displacement);
                _sumDisplacement += displacement;
                if (displacement > _maxDisplacement)
                {
                    _maxDisplacement = displacement;
                    _maxDisplacementFrame = frame;
                    _maxDisplacementParticle = i;
                }

                for (var c = 0; c < _colliders.Count; c++)
                {
                    var collider = _colliders[c];
                    if (collider.Length < 1e-5f)
                    {
                        continue;
                    }

                    var distance = DistanceToSegment(p, collider.HeadWorld, collider.TailWorld);
                    var clearance = distance - (collider.Radius + _particleRadius[i]);
                    if (clearance < _minClearance)
                    {
                        _minClearance = clearance;
                        _minClearanceFrame = frame;
                    }

                    if (clearance < 0f)
                    {
                        _overlapSamples++;
                        _overlapsByCollider[c]++;
                        if (_isPinned[i])
                        {
                            _overlapPinnedSamples++;
                            if (clearance < _worstPinnedOverlapClearance)
                            {
                                _worstPinnedOverlapClearance = clearance;
                                _worstPinnedOverlapFrame = frame;
                            }
                        }
                        else
                        {
                            _overlapFreeSamples++;
                            if (clearance < _worstFreeOverlapClearance)
                            {
                                _worstFreeOverlapClearance = clearance;
                                _worstFreeOverlapFrame = frame;
                            }
                        }

                        if (clearance <= -0.01f) _overlapDeeper01++;
                        if (clearance <= -0.02f) _overlapDeeper02++;
                        if (clearance <= -0.05f) _overlapDeeper05++;
                        if (clearance <= -0.08f) _overlapDeeper08++;
                        frameOverlap = true;
                        if (clearance < _worstOverlapClearance)
                        {
                            _worstOverlapClearance = clearance;
                            _worstOverlapFrame = frame;
                            _worstOverlapParticle = i;
                            _worstOverlapCollider = c;
                        }
                    }
                }
            }

            if (frameOverlap)
            {
                _overlapFrames++;
                if (_firstOverlapFrame < 0)
                {
                    _firstOverlapFrame = frame;
                }

                _lastOverlapFrame = frame;
            }
        }

        private static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            var lengthSq = ab.sqrMagnitude;
            if (lengthSq < 1e-12f)
            {
                return Vector3.Distance(point, a);
            }

            var t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / lengthSq);
            return Vector3.Distance(point, a + ab * t);
        }

        /// <summary>
        /// Moves the skirt vertices of a world-space snapshot mesh to the cloth deformation: for
        /// every skirt vertex, the weighted blend over its particle influences of the particle's
        /// bind-pose transform applied to the rest vertex (<c>Translate(particle) x particleBindPose</c>,
        /// the formula Obi's UpdateClothMeshJob evaluates; cloth particle orientations are identity).
        /// </summary>
        public void WriteSkirtVertices(SkinnedMeshRenderer renderer, Mesh worldMesh)
        {
            if (_disposed || worldMesh == null || renderer != _skirt.renderer)
            {
                return;
            }

            var vertices = worldMesh.vertices;
            var solverLocalToWorld = _solver.transform.localToWorldMatrix;
            for (var v = 0; v < _skirtVertices.Length; v++)
            {
                var meshVertex = _skirtVertices[v];
                var blended = Vector3.zero;
                var start = _vertexOffset[v];
                var end = _vertexOffset[v + 1];
                for (var k = start; k < end; k++)
                {
                    var particle = _vertexParticle[k];
                    if (particle < 0 || particle >= _particleCount)
                    {
                        continue;
                    }

                    var position = _solver.positions[_solverIndex[particle]];
                    var trfm = Matrix4x4.Translate(new Vector3(position.x, position.y, position.z)) * _particleBindPose[particle];
                    blended += trfm.MultiplyPoint3x4(meshVertex) * _vertexWeight[k];
                }

                vertices[_skirt.vertices[v]] = solverLocalToWorld.MultiplyPoint3x4(blended);
            }

            worldMesh.vertices = vertices;
            worldMesh.RecalculateBounds();
        }

        public SequenceSkirtClothReport ToReport()
        {
            var report = new SequenceSkirtClothReport
            {
                enabled = true,
                rig = string.Format(
                    CultureInfo.InvariantCulture,
                    "Obi 7.2 ObiSkinnedCloth on {0} sub-mesh {1} ({2} vertices, {3} triangles, {4} welded particles) in an ObiSolver ({5} backend); renderer ObiSkinnedClothRenderer; {6}",
                    _skirt.meshName,
                    _skirt.submeshIndex,
                    _skirt.skirtVertexCount,
                    _skirt.skirtTriangleCount,
                    _particleCount,
                    _solver.backendType,
                    _solver.GetRenderSystem(Oni.RenderingSystemType.SkinnedCloth) != null
                        ? "skinned-cloth render system registered"
                        : "NO skinned-cloth render system"),
                backend = _solver.backendType.ToString(),
                particles = _particleCount,
                pinnedParticles = _pinParticles.Length,
                pin = "waistband particles (particles of the skirt vertices that carry skin weight on the Hips bone: 33 vertices, about 0.3 of their weight) held on the Hips bone: inverse mass 0, position set from the Hips transform before every step (the operation of an Obi static particle attachment)",
                skirtVertices = _skirt.skirtVertexCount,
                skirtTriangles = _skirt.skirtTriangleCount,
                colliders = _colliders.Count,
                colliderBones = ColliderNames(),
                colliderRadiiM = string.Format(CultureInfo.InvariantCulture, "hips {0:0.000}, upperLeg {1:0.000} (starts {2:0.00} of the thigh below the hip joint), lowerLeg {3:0.000}", HipsRadiusM, UpperLegRadiusM, UpperLegHeadFraction, LowerLegRadiusM),
                substeps = Substeps,
                stepSeconds = StepSeconds,
                solverSteps = _solverSteps,
                warmupFrames = _warmupFrames,
                gravityY = GravityY,
                damping = SolverDamping,
                skinRadiusM = SkinRadiusM,
                skinBackstopRadiusM = SkinBackstopRadiusM,
                stretchCompliance = StretchCompliance,
                bendingCompliance = BendCompliance,
                maxBending = MaxBending,
                drag = Drag,
                lift = Lift,
                tethers = TethersEnabled,
                selfCollisions = SelfCollisions,
                distanceIterations = DistanceIterations,
                bendingIterations = BendingIterations,
                skinIterations = SkinIterations,
                collisionIterations = CollisionIterations,
                maxDisplacementM = _maxDisplacement,
                maxDisplacementFrame = _maxDisplacementFrame,
                maxDisplacementParticle = _maxDisplacementParticle,
                p99DisplacementM = Percentile(0.99f),
                meanDisplacementM = _displacements.Count > 0 ? _sumDisplacement / _displacements.Count : 0f,
                displacementSamples = _displacements.Count,
                minColliderClearanceM = float.IsInfinity(_minClearance) ? float.NaN : _minClearance,
                minColliderClearanceFrame = _minClearanceFrame,
                colliderOverlapSamples = _overlapSamples,
                colliderOverlapPinnedSamples = _overlapPinnedSamples,
                colliderOverlapFreeSamples = _overlapFreeSamples,
                overlapSamplesDeeperThan1cm = _overlapDeeper01,
                overlapSamplesDeeperThan2cm = _overlapDeeper02,
                overlapSamplesDeeperThan5cm = _overlapDeeper05,
                overlapSamplesDeeperThan8cm = _overlapDeeper08,
                overlapFrames = _overlapFrames,
                firstOverlapFrame = _firstOverlapFrame,
                lastOverlapFrame = _lastOverlapFrame,
                worstOverlapClearanceM = float.IsInfinity(_worstOverlapClearance) ? float.NaN : _worstOverlapClearance,
                worstOverlapClearanceFrame = _worstOverlapFrame,
                worstOverlapClearanceParticle = _worstOverlapParticle,
                worstOverlapClearanceCollider = _worstOverlapCollider >= 0 ? _colliders[_worstOverlapCollider].Name : string.Empty,
                worstFreeOverlapClearanceM = float.IsInfinity(_worstFreeOverlapClearance) ? float.NaN : _worstFreeOverlapClearance,
                worstFreeOverlapFrame = _worstFreeOverlapFrame,
                worstPinnedOverlapClearanceM = float.IsInfinity(_worstPinnedOverlapClearance) ? float.NaN : _worstPinnedOverlapClearance,
                worstPinnedOverlapFrame = _worstPinnedOverlapFrame,
                overlapsByCollider = OverlapsByCollider(),
                rigidReferenceErrorM = _rigidReferenceError,
            };
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH overlaps: {0} samples ({1} pinned, {2} free) in {3} frames ({4}..{5}); deeper than 1/2/5/8 cm: {6}/{7}/{8}/{9}; worst {10:0.000} m @ frame {11} particle {12} collider {13} (pinned {15}); worst free {16:0.000} m @ frame {17}, worst pinned {18:0.000} m @ frame {19}; by collider: {14}",
                _overlapSamples,
                _overlapPinnedSamples,
                _overlapFreeSamples,
                _overlapFrames,
                _firstOverlapFrame,
                _lastOverlapFrame,
                _overlapDeeper01,
                _overlapDeeper02,
                _overlapDeeper05,
                _overlapDeeper08,
                float.IsInfinity(_worstOverlapClearance) ? 0f : _worstOverlapClearance,
                _worstOverlapFrame,
                _worstOverlapParticle,
                _worstOverlapCollider >= 0 ? _colliders[_worstOverlapCollider].Name : "none",
                report.overlapsByCollider,
                _worstOverlapParticle >= 0 && _isPinned[_worstOverlapParticle],
                float.IsInfinity(_worstFreeOverlapClearance) ? 0f : _worstFreeOverlapClearance,
                _worstFreeOverlapFrame,
                float.IsInfinity(_worstPinnedOverlapClearance) ? 0f : _worstPinnedOverlapClearance,
                _worstPinnedOverlapFrame));
            return report;
        }

        private string OverlapsByCollider()
        {
            var parts = new List<string>();
            for (var i = 0; i < _colliders.Count; i++)
            {
                parts.Add(_colliders[i].Name + " " + _overlapsByCollider[i]);
            }

            return string.Join(", ", parts);
        }

        private string ColliderNames()
        {
            var names = new List<string>();
            for (var i = 0; i < _colliders.Count; i++)
            {
                names.Add(_colliders[i].Name);
            }

            return string.Join(", ", names);
        }

        private float Percentile(float percentile)
        {
            if (_displacements.Count == 0)
            {
                return 0f;
            }

            var sorted = new List<float>(_displacements);
            sorted.Sort();
            var index = Mathf.Clamp(Mathf.CeilToInt(percentile * sorted.Count) - 1, 0, sorted.Count - 1);
            return sorted[index];
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            for (var i = 0; i < _colliders.Count; i++)
            {
                if (_colliders[i].Object != null)
                {
                    UnityEngine.Object.DestroyImmediate(_colliders[i].Object);
                }
            }

            _colliders.Clear();

            if (_clothGo != null)
            {
                UnityEngine.Object.DestroyImmediate(_clothGo);
            }

            if (_solverGo != null)
            {
                UnityEngine.Object.DestroyImmediate(_solverGo);
            }

            if (_blueprint != null)
            {
                UnityEngine.Object.DestroyImmediate(_blueprint);
            }

            if (_skirtMesh != null)
            {
                UnityEngine.Object.DestroyImmediate(_skirtMesh);
            }
        }
    }
}
#endif
