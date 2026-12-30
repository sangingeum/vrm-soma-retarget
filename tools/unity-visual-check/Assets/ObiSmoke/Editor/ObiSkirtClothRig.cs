// Local-only Obi skirt cloth rig for the sequence renderer: compiled only when OBI_PRESENT is defined.
//
// Obi is a paid Unity Asset Store package and is not part of this repository. Drop a licensed
// Obi 7.2 install under Assets/Obi and define OBI_PRESENT (see the README, "Obi cloth (local, not
// distributed)") and this rig appears; in a clean checkout without Obi it compiles to nothing and
// no committed code references an Obi type.
#if OBI_PRESENT
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using UniVRM10;
using UniHumanoid;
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
    /// Collision: eleven capsule <c>ObiCollider</c>s (CapsuleCollider + ObiCollider on a plain
    /// child object of the solver, repositioned from the humanoid bones every frame): Hips (hips
    /// to spine, 0.095 m), UpperLeg L/R (0.06 m, starting 12 % of the thigh below the hip joint:
    /// the seated thigh must not swallow the waistband ring pinned on the Hips bone), LowerLeg
    /// L/R (knee to ankle, 0.05 m), UpperArm L/R (upper arm to elbow, 0.045 m), Forearm L/R
    /// (elbow to wrist, 0.032 m) and Hand L/R (wrist to the middle-finger proximal bone: 0.065 m
    /// on humanis-default, else a fixed 0.09 m along the forearm direction; 0.042 m). The arm
    /// radii come from the humanoid mesh at the rest pose (dominant-weight vertices: forearm
    /// radial extent median 0.029 m, hand maximum 0.039 m; the hand is wider than its bone). The
    /// hips radius is 0.095 m: at 0.12 m the capsule's lower cap dipped below the floor in the
    /// lying frames (the clip's own ground penetration), trapping cloth particles in a
    /// floor-capsule wedge. Every collider carries a 2 mm contact offset (ObiCollider.Thickness)
    /// and the cloth particles collide as 4 mm spheres instead of the blueprint's half-shortest-
    /// edge radius (about 23 mm): the particle centre is where the mesh vertex is drawn, so a
    /// 23 mm sphere made the cloth hover 23 mm above the floor, the lap and the chair seats and
    /// stopped it draping into the gaps beside the body. The VRM's own spring colliders are not
    /// reused: they are spheres placed for the spring-bone chains (hair, sleeves, the two
    /// upper-leg groups), and the leg capsules cover the same thigh volume the skirt has to
    /// slide over. The pinned waistband particles keep an inverse mass of 0, so a collision
    /// cannot push them: where the seated thigh folds against the waistband ring they stay
    /// inside the upper-leg capsule (reported: colliderOverlapPinnedSamples /
    /// worstPinnedOverlapClearanceM); the simulated cloth is collision-resolved (reported:
    /// colliderOverlapFreeSamples / worstFreeOverlapClearanceM). In a batch-mode edit-mode
    /// session Unity does not tick physics, so the shape tracker's CapsuleCollider.bounds stayed
    /// frozen at the creation pose (centred on the origin) and the broadphase produced no
    /// contacts at all: UpdateColliders calls Physics.SyncTransforms() before the collider world
    /// update so the collider bounds follow the bones (reported: colliderContacts, the collider
    /// contacts of the last solver step).
    ///
    /// Obstacles (props and floor): the sequence renderer passes the clip's solid objects as
    /// <see cref="ClothObstacle"/>s - one per prop box of the <c>*.props.json</c> spec (with its
    /// visible frame range) and the stage's floor box (always visible; top face at y = 0). The
    /// rig mirrors each one into a world-space <c>BoxCollider</c> + <c>ObiCollider</c> on its own
    /// root object, copying the source box's position, rotation, scale, centre and size before
    /// every collider-world update while the obstacle is active (parked far below the floor
    /// otherwise). The particle-sphere / box overlap is measured every frame in the rig as
    /// well (clearance = signed distance from the box to the particle centre minus the particle
    /// radius): propOverlapSamples (free / pinned), propNearSamples (within 1 cm of the box),
    /// worstFreePropOverlapDepthM and propOverlapsByCollider give the collision evidence, and
    /// nonFiniteParticleSamples / minParticleHeightM / maxParticleHeightM guard against an
    /// explosion or tunnelling.
    ///
    /// Drape measurement: a frame counts as lying when the Hips and the Chest bone centres are
    /// both below 0.25 m above the floor. Over those frames the free (non-pinned) particles'
    /// height above the floor is collected (drapeMeanHeightM / drapeMaxHeightM /
    /// drapeMinHeightM against drapeRigidMeanHeightM, the animated skinned skirt's own height),
    /// together with lap contact (drapeLapContactFraction: the particle sphere within 1 cm of
    /// either thigh capsule) and floor contact (drapeFloorContactFraction: the particle sphere
    /// within 1 cm of the floor plane and not below it).
    ///
    /// Hand-overlap measurement: the two hand capsules are also tracked as probe segments every
    /// frame whether or not their collider objects are counted, giving the number of particle
    /// samples with the particle centre within the hand capsule radius (handOverlapSamples /
    /// handOverlapFrames / worstHandOverlapDepthM), the same measure before and after the arm
    /// colliders were added.
    ///
    /// Gravity probe: the solver's gravity is (0, -9.81, 0) m/s^2 (solver transform identity,
    /// gravitySpace Self). To show it acts, <see cref="ToReport"/> runs a free-fall probe on a
    /// temporary solver with the same gravity: a 4-particle quad cloth with every constraint and
    /// aerodynamics off and damping 0, stepped 30 x 1/30 s (4 substeps each); the end velocity
    /// over the elapsed time reads 9.81 m/s^2 and the drop matches the semi-implicit Euler
    /// expectation to the millimetre (gravityProbeMps2 / gravityProbeDropM /
    /// gravityProbeExpectedDropM).
    ///
    /// Material: stretch compliance 0 (stretchingScale 1), distance-constraint maxCompression 1
    /// (Obi's default 0 resists any shortening, so the closed hem ring of the flared skirt acts
    /// like an incompressible hoop and cannot collapse onto the lap), bending compliance 0.05
    /// with max bending 0.08 (Obi's defaults are 0.01 / 0.025), air drag and lift 0.05, no self
    /// collisions, tethers off (at the default 1.02 tether scale a hem particle could not move
    /// more than 2 % past its rest distance from the waistband, which would freeze the skirt;
    /// the distance constraints already keep the mesh from stretching), solver gravity
    /// (0, -9.81, 0), damping 0.05, 4 substeps per 1/30 s step (1/120 s substeps) and 4/2/2/2
    /// distance/bending/skin/collision iterations. The skin constraints get radius 0.50 m and
    /// compliance 0.05 (the blueprint's radius is 0.05 m and its compliance 0, a hard limit),
    /// and the backstop sphere is switched off (0): at the blueprint's 0.10 m radius the
    /// backstop sphere is tangent to the rigid skinned skirt surface at every particle, so a
    /// particle can only slide along that surface or move outward - the top of the lying skirt
    /// cone cannot move down onto the lap at all (measured: the particles stayed within 12 cm
    /// of their skinned positions and no free particle came within 1 cm of a thigh capsule).
    /// The eleven body capsules are the body backstop instead: the simulated cloth's free
    /// overlap stays within 1 cm and the body is not penetrated.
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
    /// T-001272: the skirt cloth mesh is uniformly subdivided (barycentric order 4: 138 vertices /
    /// 220 triangles become 1869 vertices / 3520 triangles, 1848 welded particles, rest edges at
    /// most 0.026 m instead of 0.102 m) so a rendered triangle can no longer span a hand or
    /// forearm capsule; the 33 source waistband vertices become 213 fine ring vertices (212 pinned
    /// particles) with pin compliance 2.0 so the ring yields under a hand press without sagging in
    /// the parkour vault; the hand capsule radius is 0.039 m with a 0.004 m contact offset; the
    /// thigh capsule stays 0.092 m (0.084 m measured worse); the solver runs 12 substeps / 12
    /// distance / 6 collision iterations. The mesh-surface metric also records the arm-end overlaps
    /// per frame (meshSurfaceArm*: frames, longest run, per-hand counts, squeezed samples, minimum
    /// effective gap between an arm capsule and another body capsule) and the cloth edge stretch
    /// (clothMeshMaxEdgeStretchRatio, clothMeshMaxDeformedEdgeM, clothMeshStretchEdgesOver15x /
    /// Over2x).
    /// </summary>
    public sealed class SkirtClothRig : ISkirtClothRig
    {
        // --- solver ---
        /// <summary>Fixed simulation step per clip frame, seconds (the clips are 30 fps).</summary>
        public const float StepSeconds = 1f / 30f;

        /// <summary>Substeps per 1/30 s clip step: 12 substeps of 1/360 s each (T-001271: 8; Obi's default 4). With the subdivided cloth (edges 4x shorter) the solver needs the smaller substep and more distance iterations to keep the cloth from tearing across an overlapping capsule pair.</summary>
        public const int Substeps = 12;

        /// <summary>Contact passes per 1/30 s clip step (-vcClothContactPasses, default 1): Obi generates collider contacts once per StartSimulation call, from the positions at its start, and keeps them fixed through the substeps; with one pass a free-falling skirt hem (2.2 m/s while the seated pose meets the floor) is 3 cm deep in the floor for a frame. Two passes run the clip step as two half-steps of Substeps / 2 substeps (same 12 substeps and 1/360 s substep) and refresh the contacts mid-step.</summary>
        private static int ContactPasses => Math.Max(1, SkirtCloth.ContactPasses);

        /// <summary>Skin constraint radius: the sweep override (-vcSkinRadius) when set, else SkinRadiusM.</summary>
        private static float SkinRadiusValue => SkirtCloth.SkinRadiusOverride > 0f ? SkirtCloth.SkinRadiusOverride : SkinRadiusM;

        /// <summary>Skin constraint compliance: the sweep override (-vcSkinCompliance) when set, else SkinCompliance.</summary>
        private static float SkinComplianceValue => float.IsNaN(SkirtCloth.SkinComplianceOverride) ? SkinCompliance : SkirtCloth.SkinComplianceOverride;

        /// <summary>Static friction of the cloth material (-vcClothStaticFriction when set, else -vcClothFriction): NaN when the sweep leaves the cloth without a collision material.</summary>
        private static float ClothStaticFrictionValue => float.IsNaN(SkirtCloth.ClothStaticFrictionOverride) ? SkirtCloth.ClothFrictionOverride : SkirtCloth.ClothStaticFrictionOverride;

        /// <summary>Dynamic friction of the cloth material (-vcClothDynamicFriction when set, else -vcClothFriction): NaN when the sweep leaves the cloth without a collision material.</summary>
        private static float ClothDynamicFrictionValue => float.IsNaN(SkirtCloth.ClothDynamicFrictionOverride) ? SkirtCloth.ClothFrictionOverride : SkirtCloth.ClothDynamicFrictionOverride;

        private static float BendComplianceValue => float.IsNaN(SkirtCloth.BendComplianceOverride) ? BendCompliance : SkirtCloth.BendComplianceOverride;
        private static float MaxBendingValue => float.IsNaN(SkirtCloth.MaxBendingOverride) ? MaxBending : SkirtCloth.MaxBendingOverride;
        private static float BehaviourLeashRadiusValue => float.IsNaN(SkirtCloth.BehaviourLeashRadiusOverride) ? BehaviourLeashRadiusM : SkirtCloth.BehaviourLeashRadiusOverride;
        private static float BehaviourLeashComplianceValue => float.IsNaN(SkirtCloth.BehaviourLeashComplianceOverride) ? BehaviourLeashCompliance : SkirtCloth.BehaviourLeashComplianceOverride;
        private static float BehaviourLeashBottomValue => float.IsNaN(SkirtCloth.BehaviourLeashBottomOverride) ? BehaviourLeashBottom : SkirtCloth.BehaviourLeashBottomOverride;
        private static float BehaviourLeashTopValue => float.IsNaN(SkirtCloth.BehaviourLeashTopOverride) ? BehaviourLeashTop : SkirtCloth.BehaviourLeashTopOverride;
        private static float BehaviourLeashMidValue => 0.5f * (BehaviourLeashBottomValue + BehaviourLeashTopValue);
        private static float BehaviourPinBottomValue => float.IsNaN(SkirtCloth.BehaviourPinBottomOverride) ? BehaviourPinBottom : SkirtCloth.BehaviourPinBottomOverride;
        private static float BehaviourPinMidValue => 0.5f * (Mathf.Min(1f, BehaviourPinBottomValue) + 1f);
        private static float BehaviourDistanceMinSlackValue => float.IsNaN(SkirtCloth.BehaviourDistanceMinSlackOverride) ? 0f : SkirtCloth.BehaviourDistanceMinSlackOverride;
        private static float BehaviourLeashMaxBendingValue => float.IsNaN(SkirtCloth.BehaviourMaxBendingOverride) ? BehaviourLeashMaxBending : SkirtCloth.BehaviourMaxBendingOverride;
        private static float BehaviourLeashBendComplianceValue => float.IsNaN(SkirtCloth.BehaviourBendComplianceOverride) ? BehaviourLeashBendCompliance : SkirtCloth.BehaviourBendComplianceOverride;

        /// <summary>Solver steps run at the clip's first frame before frame 0 is measured or drawn (1/30 s each: 2 s of settling on the frame-0 pose).</summary>
        public const int WarmupSteps = 60;

        /// <summary>Gravity, m/s^2 (the solver transform is identity, so this is world down).</summary>
        public const float GravityY = -9.81f;

        /// <summary>Velocity lost per second (Oni.SolverParameters.damping), 0..1.</summary>
        public const float SolverDamping = 0.05f;

        // --- cloth material ---
        /// <summary>Skin constraint radius: how far a particle may be from its skinned (rigid skirt) position. The blueprint's default is 0.05 m.</summary>
        public const float SkinRadiusM = 0.50f;

        /// <summary>Skin constraint compliance (the blueprint's value is 0: a hard limit at the radius). The solver time-scales it (compliance / dt^2, dt the substep); a positive value lets the cloth leave the skinned cone softly instead of being clamped to it.</summary>
        public const float SkinCompliance = 0.05f;

        /// <summary>Skin constraint backstop sphere radius (the blueprint's default 0.10 m): 0 disables it. At 0.10 the backstop keeps every particle on the outer side of the rigid skinned skirt surface (the sphere is tangent to the surface at each particle), so the top of the lying skirt cone cannot move downward at all and the product stays stiff; the eleven body capsules are the body backstop.</summary>
        public const float SkinBackstopRadiusM = 0f;

        public const float StretchCompliance = 0f;
        /// <summary>Compression allowance of the distance constraints (Obi's maxCompression, a fraction of each rest length; Obi's default 0 resists any shortening like an incompressible shell, which locks the closed hem ring of the flared skirt around the thighs). 1 lets an edge shorten freely (cloth buckles instead of resisting).</summary>
        public const float MaxCompression = 1.0f;
        public const float BendCompliance = 0.05f;
        public const float MaxBending = 0.08f;
        public const float Drag = 0.05f;
        public const float Lift = 0.05f;
        public const bool TethersEnabled = false;
        /// <summary>Particle-collision constraint iterations of the solver (Obi's default 1); SkirtCloth.SelfCollisions turns the cloth's self collision on through the particles' SelfCollide phase flag.</summary>
        public const int ParticleCollisionIterations = 1;
        public const int DistanceIterations = 12;
        public const int BendingIterations = 2;
        public const int SkinIterations = 2;
        public const int CollisionIterations = 6;

        // --- garment behaviour map (T-001333, experiment A) ---
        /// <summary>Rest-height fraction (0 = hem, 1 = skirt top) at or above which a particle carries the full leash weight (the leashed hip / upper-thigh region).</summary>
        public const float BehaviourLeashTop = 0.62f;

        /// <summary>Rest-height fraction at or below which a particle is free (lower skirt / hem); the leash weight ramps from 1 to 0 over [BehaviourLeashBottom, BehaviourLeashTop].</summary>
        public const float BehaviourLeashBottom = 0.42f;

        /// <summary>Rest-height fraction of the hard boundary in the step map mode (the midpoint of the ramp band).</summary>
        public const float BehaviourLeashMid = 0.52f;

        /// <summary>Rest-height fraction above which the soft-pin ramp starts (below the waistband ring): 1 at the skirt top.</summary>
        public const float BehaviourPinBottom = 0.82f;

        /// <summary>Rest-height fraction of the hard boundary of the soft-pin band in the step map mode.</summary>
        public const float BehaviourPinMid = 0.91f;

        /// <summary>Smallest soft-pin weight that still receives a pin constraint (below it the compliance is so large that the pin is inert).</summary>
        public const float BehaviourPinMinWeight = 0.12f;

        /// <summary>Skin-constraint radius at full leash weight, metres (the T-001332 measured soft-leash radius).</summary>
        public const float BehaviourLeashRadiusM = 0.15f;

        /// <summary>Skin-constraint compliance at full leash weight (the T-001332 measured soft-leash compliance; 0.0005 x 129600 = 64.8 after the solver's 1/dt^2 scaling).</summary>
        public const float BehaviourLeashCompliance = 0.0005f;

        /// <summary>Maximum bending at full leash weight (the free baseline is 0.08).</summary>
        public const float BehaviourLeashMaxBending = 0.02f;

        /// <summary>Bending compliance at full leash weight (the free baseline is 0.05).</summary>
        public const float BehaviourLeashBendCompliance = 0.005f;

        // --- region-limited sticking constraint (T-001333, experiment C) ---
        /// <summary>Axial parameter band of the upper-leg (thigh) capsules in the sticking region.</summary>
        public const float StickThighTMin = 0.05f;
        public const float StickThighTMax = 0.95f;
        /// <summary>Axial parameter band of the lower-leg (knee collar) capsules in the sticking region: t = 0 is the knee joint.</summary>
        public const float StickKneeTMin = 0.0f;
        public const float StickKneeTMax = 0.25f;
        /// <summary>Minimum radial up component (the particle direction from the capsule axis) for a top-facing sticking point.</summary>
        public const float StickTopFacing = 0.2f;
        /// <summary>Collision-clearance band (capsule surface to particle surface) within which a free particle activates a sticking constraint: the same 1 cm as the lap-contact test.</summary>
        public const float StickActivationBandM = 0.01f;

        // --- constraint diagnostics (T-001333) ---
        /// <summary>Violation above which a constraint counts as active in the diagnostics, metres (0.1 mm).</summary>
        public const float ConstraintDiagnosticEpsilonM = 1e-4f;
        private const int DiagSkin = 0;
        private const int DiagPin = 1;
        private const int DiagDistance = 2;
        private const int DiagBend = 3;
        private const int DiagSticking = 4;
        private const int DiagGroupCount = 5;
        private static readonly string[] DiagGroupNames = { "skin", "pin", "distance", "bend", "sticking" };

        // --- drape and obstacle measurement ---
        /// <summary>Collision radius of the cloth particles, metres (the blueprint's half-shortest-edge value is about 0.023 m: a 2.3 cm sphere makes the coarse cloth hover 2.3 cm above the floor, the lap and the chair seat, and blocks it from draping into the gaps beside the body). 0.006 m is a thin-cloth radius: the particle centre (which is where the mesh vertex is drawn) rests 6 mm above the surface it touches.</summary>
        public const float ParticleCollisionRadiusM = 0.004f;

        /// <summary>Contact offset added to every collider (ObiCollider.Thickness), metres: collisions keep the particle sphere this far outside the collider surface, so a resting contact is a positive clearance and not counted as an overlap.</summary>
        public const float ColliderThicknessM = 0.002f;

        /// <summary>Contact offset of the two hand capsules, metres (T-001272: 0.004). The hand capsule is 0.039 m in radius (the measured hand mesh radial max), so the effective collision surface is 0.043 m and the particle standoff 0.047 m. T-001271's 0.016 m offset (effective 0.058 m, standoff 0.062 m) was sized for the coarse 0.102 m edge and made the hand exclusion overlap the thigh; with the subdivided cloth (0.026 m rest edges, about 0.07 m where a squeeze stretches them) the offset sets the chord of a stretched fine edge against the hand capsule. 0.005 m sat on the edge of the hand-on-thigh squeeze (moving_chair landed on two attractors: mesh-surface samples deeper than 1 cm 18 vs 256-337, worst 0.011 vs 0.030 m) and 0.002 m is stable but deeper (sustained run max 0.012-0.013 m); 0.004 m is stable in two runs (moving_chair 12 and 39 samples deeper than 1 cm, longest run 108..125 max 0.011-0.012 m).</summary>
        public const float HandColliderThicknessM = 0.002f;

        /// <summary>Contact offsets of the lower-leg, upper-arm and forearm capsules, metres: the same edge-chord bound as the hand (the longest skirt edge is 0.102 m, so a capsule whose radius is below 0.051 m can be spanned by one edge; the offset keeps the longest chord within 1 cm of the capsule surface). The effective collision radius is the capsule radius plus this offset: lower leg 0.056 m (calf mesh max 0.085 m), upper arm 0.078 m (sleeve max 0.074 m), forearm 0.068 m (sleeve max 0.066 m).</summary>
        public const float LowerLegColliderThicknessM = 0.006f;
        public const float UpperArmColliderThicknessM = 0.033f;
        public const float ForearmColliderThicknessM = 0.036f;

        /// <summary>Contact offset of the two thigh capsules, metres: the thigh capsule is 0.092 m (the measured thigh mesh radial max is 0.090 m, the covered part max 0.087 m), so a 0.002 m offset puts the effective collision surface at 0.094 m, outside the visible thigh.</summary>
        public const float ThighColliderThicknessM = 0.002f;

        /// <summary>A frame counts as lying when the Hips and the Chest bone centres are both below this height above the floor (pose_puppet: frames 80..153 of 229).</summary>
        public const float LyingHeightM = 0.25f;

        /// <summary>Distance from a free particle sphere to the thigh capsule surface within which it counts as lap contact, metres (clearance = distance to the capsule axis minus the capsule radius minus the particle radius; negative = the particle sphere penetrates the capsule).</summary>
        public const float LapContactThresholdM = 0.01f;

        /// <summary>Distance from the floor plane (y = 0) to a free particle sphere centre within which it counts as floor contact, metres (|height - particle radius| <= threshold: the sphere is touching the floor within 1 cm and is not below it).</summary>
        public const float FloorContactThresholdM = 0.01f;

        /// <summary>Clearance within which a particle sphere counts as near (touching) a prop/floor obstacle, metres.</summary>
        public const float PropNearThresholdM = 0.01f;

        /// <summary>Height an inactive obstacle's collision box is parked at, metres (far below the floor, out of the broadphase).</summary>
        public const float ObstacleParkedY = -1000f;

        // --- animation -> physics synchronisation proof (T-001273) ---
        /// <summary>Bone motion of a collider centre between two frames above which the frame counts as a moved check (metres): a stale collider copy would still read the previous frame's centre.</summary>
        public const float SyncMoveEpsilonM = 0.0005f;

        /// <summary>Distance below which a collider read-back (Unity physics bounds or the Obi collider world) counts as "still the previous frame's centre", metres.</summary>
        public const float SyncStaleEpsilonM = 0.00001f;

        /// <summary>The order of one clip frame's animation -> physics -> render chain, as reported.</summary>
        public const string SyncOrderText = "clip pose applied to the humanoid bones -> skeleton transforms final -> collider transforms set from the bones -> Physics.SyncTransforms -> collider world update -> cloth solve -> measurements -> bake and render";

        // --- fast-hand tunnelling check (T-001274) ---
        /// <summary>Proximity gate of the swept-segment/edge check: a frame counts as near the skirt when an arm-end capsule axis passes within this distance of a cloth vertex, metres.</summary>
        public const float ArmSweepNearM = 0.06f;

        /// <summary>The four T-001272 arm-end capsules tracked by the per-substep motion and swept-segment check (leftHand, rightHand, leftForearm, rightForearm).</summary>
        public const int ArmEndColliderCount = 4;

        /// <summary>Surface-sample clearance at or below which an arm-end capsule counts as touching the cloth (T-001274), metres: the 4 mm particle radius plus contact slack.</summary>
        public const float ArmContactBandM = 0.008f;

        // --- body colliders (capsules along the humanoid bones) ---
        public const float HipsRadiusM = 0.095f;
        public const float UpperLegRadiusM = 0.092f;
        public const float LowerLegRadiusM = 0.05f;
        public const float UpperArmRadiusM = 0.045f;
        public const float ForearmRadiusM = 0.032f;
        /// <summary>Radius of the two hand capsules, metres: the measured hand mesh radial max at rest is 0.039 m (median 0.024, p95 0.037), so the capsule radius is 0.039 m (0.042 m in T-001271); with the 0.004 m contact offset the effective collision surface is 0.043 m, covering the visible hand.</summary>
        public const float HandRadiusM = 0.039f;

        /// <summary>Length of the hand capsule when the humanoid has no middle-finger proximal bone, as a fraction of the forearm bone length: 0.30 x 0.216 m = 0.065 m on humanis-default, the measured wrist-to-middle-finger length (the T-001272 constant was 0.09 m, an absolute humanis-default length).</summary>
        public const float HandFallbackLengthFraction = 0.30f;

        /// <summary>Fraction of the thigh the upper-leg capsule leaves uncovered at the hip joint (0.12 of 0.36 m = 4.3 cm): the seated thigh must not swallow the waistband ring that is pinned on the Hips bone.</summary>
        public const float UpperLegHeadFraction = 0.12f;

        // --- joint and pelvis proxies (T-001273): sized from the character's own mesh and bone lengths ---
        /// <summary>Fraction of the adjacent bone length a joint capsule (elbow, wrist, knee) reaches beyond the joint on each side: the span is [joint + (joint - prev) normalised x f x |joint - prev|, joint + (next - joint) normalised x f x |next - joint|].</summary>
        public const float JointSpanFraction = 0.15f;

        /// <summary>Fraction of a joint capsule's span excluded at each end when the capsule radius is measured from the mesh: the vertices at the span ends belong to the whole limb (its sleeve), not to the joint.</summary>
        public const float JointSpanEndExclusion = 0.10f;

        /// <summary>Fraction of the thigh length the pelvis capsule reaches below the hip-joint midpoint: on humanis-default 0.041 m (Hips bone to hip-joint midpoint) + 0.14 x 0.359 m thigh = 0.092 m, the measured crotch height below the Hips bone.</summary>
        public const float PelvisCrotchFraction = 0.14f;

        /// <summary>Half-width of the pelvis measurement band as a fraction of the hip-joint separation: the pelvis capsule radius is the measured radial extent of the Hips-dominant vertices within this band of the midline (the hip sides outside it are the thigh capsules' side).</summary>
        public const float PelvisBandFraction = 0.5f;

        // Which T-001273 proxy groups are active. Measured round 7: the pelvis capsule (radius
        // 0.164 m, the measured pelvis depth) cannot be sized without engulfing the lap / floor
        // wedge (pose_puppet drape lap contact 37.19 -> 6.31 %), and the wrist / palm capsules at
        // their mesh radii inflate the hand base over the R6 hand capsule; only the groups kept
        // below stay within the T-001272 numbers (see the round report).
        public const bool ProxyElbows = false;
        public const bool ProxyWrists = false;
        public const bool ProxyPalms = false;
        public const bool ProxyKnees = false;
        public const bool ProxyPelvis = false;

        /// <summary>T-001283 torso capsule: a Spine -> Chest capsule over the torso/back (the
        /// lying pose_puppet contribution); radius 0 disables it. The T-001280 torso radial p95s
        /// are 0.135 (spine), 0.107 (chest) and 0.130 (upperChest).</summary>
        public const bool ProxyTorso = false;
        public const float TorsoRadiusM = 0f;

        /// <summary>T-001283 pelvis proxy sizing: when true the pelvis capsule uses the measured
        /// p95 radial extent of the pelvis band (0.101 m, T-001280) instead of the outward maximum
        /// (0.164 m) that collapsed the pose_puppet drape (lap 37.19 -> 6.31 %, floor 59.67 ->
        /// 39.69 %, T-001273 round 7).</summary>
        public const bool PelvisProxyP95 = false;

        /// <summary>A waistband vertex carries skin weight on the hips bone (any influence on the Hips bone: the waistband's hips weight is about 0.3 on average, the rest on the skirt chains).</summary>
        public const float WaistbandHipsWeight = 0.01f;

        // --- waistband hold (dynamic pin constraints, the batch a dynamic ObiParticleAttachment adds) ---
        /// <summary>Linear compliance of the waistband pin constraints, metres/newton: the waistband particles keep their inverse mass and are pulled toward their rest offset on the Hips bone by a soft pin constraint (the same ObiPinConstraintsBatch a dynamic ObiParticleAttachment adds with compliance &gt; 0), so a collision projection can push the ring out of a thigh or hand and the pin pulls it back when the limb moves away. 0 would be a hard pin (the particle cannot be pushed at all); larger values are softer.</summary>
        public const float WaistbandPinCompliance = 2.0f;

        /// <summary>Rotational compliance of the waistband pin constraints: 10000 disables orientation pinning (cloth particles have identity orientation).</summary>
        public const float WaistbandPinRotationalCompliance = 10000f;

        // --- mesh-surface penetration measurement ---
        /// <summary>Barycentric subdivisions per source skirt triangle edge: (n + 1)(n + 2) / 2 samples per source triangle (n = 8: 45 samples, 9900 per frame on the 220 source triangles). The lattice points of each source triangle are evaluated on the subdivided cloth surface (the sub-triangle that contains each lattice point), so the sample count, positions and pinned classification stay identical to the coarse-mesh metric and the before/after numbers are comparable.</summary>
        public const int MeshSurfaceSubdivisions = 8;

        // --- cloth mesh subdivision ---
        /// <summary>Uniform barycentric subdivision order of the skirt cloth mesh: every source triangle becomes order^2 = 16 fine triangles with edges 4x shorter (rest edges at most 0.026 m instead of 0.102 m). The coarse 0.102 m edges stretched to 0.11-0.16 m in collision and spanned the hand and forearm capsules while every particle sat at the collider standoff; the rendered triangle surface was up to 0.038 m inside the hand capsule. A fine mesh keeps the rendered surface on the particles.</summary>
        public const int ClothMeshSubdivision = 4;

        // --- T-001289: skin-penetration diagnostic regions ---
        private const int PenetrationRegionCount = 7;
        private const int PenetrationRegionPelvis = 0;
        private const int PenetrationRegionAbdomen = 1;
        private const int PenetrationRegionChest = 2;
        private const int PenetrationRegionUpperLegs = 3;
        private const int PenetrationRegionLowerLegs = 4;
        private const int PenetrationRegionArms = 5;
        private const int PenetrationRegionOther = 6;
        private static readonly string[] PenetrationRegionNames = { "pelvis", "abdomen", "chest", "upper legs", "lower legs", "arms", "other/unclassified" };

        private sealed class BodyCollider
        {
            public string Name;
            public Transform Head;
            public Transform Tail;
            public Transform TailDirection;
            public float FixedTailLength;
            public float TailExtension;
            public float Radius;
            public float HeadFraction;
            public float Thickness;
            public Func<Vector3> HeadPoint;
            public Func<Vector3> TailPoint;
            public bool JointProxy;
            public GameObject Object;
            public CapsuleCollider Capsule;
            public ObiCollider Collider;
            public Vector3 HeadWorld;
            public Vector3 TailWorld;
            public float Length;
        }

        /// <summary>
        /// One primitive of the loaded character collision profile (T-001287): a capsule or
        /// oriented box expressed in the local rest frame of its humanoid bone. The local
        /// geometry is converted once from the glTF bone-local profile coordinates; every frame
        /// the collider transform is set from the bone (never from a hardcoded world position).
        /// </summary>
        private sealed class ProfileCollider
        {
            public string Id;
            public string Region;
            public string Kind;
            public string BoneKey;
            public Transform Bone;
            public CollisionProfilePrimitiveData Data;
            public Vector3 LocalHead;
            public Vector3 LocalTail;
            public Vector3 LocalCenter;
            public Quaternion LocalRotation = Quaternion.identity;
            public Vector3 LocalHalfExtents;
            public float Radius;
            public float Thickness;
            public GameObject Object;
            public CapsuleCollider Capsule;
            public BoxCollider Box;
            public ObiCollider Collider;
            public Vector3 HeadWorld;
            public Vector3 TailWorld;
            public Vector3 CenterWorld;
            public bool Valid;
        }

        private sealed class HandProbe
        {
            public string Name;
            public Transform Wrist;
            public Transform End;
            public Transform Forearm;
            public float Radius;
            public Vector3 HeadWorld;
            public Vector3 TailWorld;
            public float Length;
        }

        /// <summary>One active region-limited sticking constraint (T-001333): the particle, the collider it is held on, the recorded offset in that collider's local space and the frame it activated.</summary>
        private sealed class StuckParticle
        {
            public int Particle;
            public int Collider;
            public Vector3 LocalOffset;
            public int StartFrame;
        }

        private sealed class ObstacleCollider
        {
            public string Name;
            public BoxCollider Source;
            public int VisibleFrom;
            public int VisibleTo;
            public bool AlwaysVisible;
            public bool Active;
            public GameObject Object;
            public BoxCollider Box;
            public ObiCollider Collider;
        }

        private struct GravityProbeResult
        {
            public int particles;
            public int steps;
            public float measuredMps2;
            public float dropM;
            public float expectedDropM;
            public bool ok;
            public string note;
        }

        private readonly SkirtLookup.SkirtInfo _skirt;
        private readonly Mesh _sourceSkirtMesh;
        private readonly Mesh _skirtMesh;
        private readonly int _sourceVertexCount;
        private readonly int[] _sourceTriangles;
        private readonly bool[] _sourceWaistband;
        private readonly bool[] _waistbandRingVertex;
        private readonly bool[] _waistbandPinVertex;
        private readonly int[] _sourceLatticeVertex;
        private readonly int[] _fineTriangles;
        private readonly Vector3[] _fineNormalsLocal;
        private readonly Vector4[] _fineTangents;
        private readonly Vector2[] _fineUv;
        private readonly HashSet<long> _skirtTriangleKeys = new HashSet<long>();
        private readonly GameObject _solverGo;
        private readonly GameObject _clothGo;
        private readonly ObiSolver _solver;
        private readonly ObiSkinnedCloth _cloth;
        private readonly ObiSkinnedClothRenderer _clothRenderer;
        private readonly ObiSkinnedClothBlueprint _blueprint;
        private ObiSkinConstraintsBatch _skinBatch;
        private ObiCollisionMaterial _clothMaterial;
        private ObiCollisionMaterial _bodyMaterial;
        private ObiCollisionMaterial _obstacleMaterial;
        private float _currentSkinRadius = SkinRadiusM;
        private float _skinRadiusRestoreAppliedMin = float.PositiveInfinity;
        private int _skinRadiusRestoreAppliedMinFrame = -1;
        private readonly List<int> _propOverlapFrameList = new List<int>();
        private readonly List<float> _hemMeanLiftByFrame = new List<float>();
        private readonly List<float> _hemMeanRadialChangeByFrame = new List<float>();
        private readonly List<float> _hemMeanDisplacementByFrame = new List<float>();
        private readonly List<float> _hemMaxDisplacementByFrame = new List<float>();
        private readonly List<float> _lapContactByFrame = new List<float>();
        private readonly List<float> _floorContactByFrame = new List<float>();
        private int[] _hemParticles = new int[0];
        private float _hemRingRestHeightMin;
        private float _hemRingRestHeightMax;
        private float _maxCompressionValue = MaxCompression;
        private float _tetherScaleValue = 1f;
        private bool _tethersValue = TethersEnabled;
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
        private readonly int[] _pinIndex;
        private const int PinCollisionCategory = 2;
        private string _pinnedCollisionsSkipped = "none";
        private int _pinCollisionCategory = -1;
        private string _pinCollisionMask = "none";
        private float _pinSkinOffsetMax;
        private int _pinSkinOffsetWorstFrame = -1;
        private int _pinSkinOffsetWorstParticle = -1;
        private double _pinSkinOffsetSum;
        private long _pinSkinOffsetSamples;
        private long _pinRingToBodySamples;
        private long _pinRingToBodyInsideSamples;
        private float _pinRingToBodyWorstInsideDepth;
        private int _pinRingToBodyWorstInsideFrame = -1;
        private int _pinRingToBodyWorstInsideParticle = -1;
        private double _pinRingToBodyDistanceSum;
        private float _pinRingToBodyMaxDistance;
        private int _pinRingToBodyMaxDistanceFrame = -1;
        private GameObject _pinTargetGo;
        private ObiCollider _pinTargetCollider;
        private ObiPinConstraintsBatch _pinBatch;
        private ObiPinConstraintsData _pinData;
        private int _pinBatchIndex = -1;
        private ObiPinConstraintsBatch _stickBatch;
        private int _stickBatchIndex = -1;
        private readonly List<int> _stickRegionColliders = new List<int>();
        private readonly List<StuckParticle> _stuck = new List<StuckParticle>();
        private bool[] _isStuck;
        private int _stickActivations;
        private int _stickReleasesByError;
        private int _stickReleasesByAge;
        private int _stickReleasesByRegion;
        private int _stickMaxActive;
        private int _stickMaxHoldFrames;
        private double _stickHoldSum;
        private long _stickHoldCount;
        private readonly List<int> _stickActiveByFrame = new List<int>();

        // Garment behaviour map (T-001333, experiment A): the per-particle weights and the
        // effective values applied to the constraint batches, plus the report ranges.
        private float[] _behaviourWeight;
        private float[] _behaviourPinWeight;
        private int[] _behaviourPinParticles = new int[0];
        private Vector3[] _behaviourPinOffsets = new Vector3[0];
        private float[] _behaviourPinCompliance = new float[0];
        private float _freeRestHeightMax = float.NaN;
        private double _behaviourWeightSum;
        private float _behaviourMeanWeight;
        private int _behaviourLeashedCount;
        private int _behaviourRampCount;
        private int _behaviourFreeCount;
        private float _behaviourSkinRadiusMin = float.NaN;
        private float _behaviourSkinRadiusMax = float.NaN;
        private float _behaviourSkinComplianceMin = float.NaN;
        private float _behaviourSkinComplianceMax = float.NaN;
        private float _behaviourPinComplianceMin = float.NaN;
        private float _behaviourPinComplianceMax = float.NaN;
        private float _behaviourDistanceSlackMin = float.NaN;
        private float _behaviourDistanceSlackMax = float.NaN;
        private float _behaviourBendComplianceMin = float.NaN;
        private float _behaviourBendComplianceMax = float.NaN;
        private float _behaviourBendMaxBendingMin = float.NaN;
        private float _behaviourBendMaxBendingMax = float.NaN;

        // Constraint diagnostics (T-001333): solver index to local particle index, and the
        // per-group accumulators (indexed by DiagSkin..DiagSticking).
        private int[] _solverToLocal = new int[0];
        private readonly long[] _diagConstraintInstances = new long[DiagGroupCount];
        private readonly long[] _diagActiveConstraintInstances = new long[DiagGroupCount];
        private readonly long[] _diagParticleFrames = new long[DiagGroupCount];
        private readonly long[] _diagActiveParticleFrames = new long[DiagGroupCount];
        private readonly long[] _diagConflictParticleFrames = new long[DiagGroupCount];
        private readonly double[] _diagErrorSum = new double[DiagGroupCount];
        private readonly double[] _diagLambdaAbsSum = new double[DiagGroupCount];
        private readonly long[] _diagLambdaCount = new long[DiagGroupCount];
        private readonly float[] _diagMaxError = new float[DiagGroupCount];
        private readonly float[] _diagMaxLambdaAbs = new float[DiagGroupCount];
        private readonly int[] _diagLastFrameConstraints = new int[DiagGroupCount];
        private int _diagFrames;
        private bool[] _diagActiveFlags;
        private bool[] _diagOverlapFlags;
        private readonly float[] _skirtVertexHipsWeight;
        private readonly List<LimbMeshExtent> _limbExtents = new List<LimbMeshExtent>();
        private int _thighMeshVertices;
        private float _thighMeshRadialMedian;
        private float _thighMeshRadialP95;
        private float _thighMeshRadialMax;
        private float _thighMeshRadialMaxCovered;
        private float _thighMeshTMin;
        private float _thighMeshTMax;
        private float _waistbandRingRadiusMin = float.PositiveInfinity;
        private float _waistbandRingRadiusMedian;
        private float _waistbandRingRadiusMax;
        private float _waistbandThighMin = float.PositiveInfinity;
        private float _waistbandThighMedian;
        private int[] _surfaceTriV0;
        private int[] _surfaceTriV1;
        private int[] _surfaceTriV2;
        private Vector3[] _surfaceBary;
        private bool[] _surfacePinned;
        private int _surfaceSampleCount;
        private Vector3[] _skirtDeformed;
        private long _surfaceSamples;
        private long _surfaceTests;
        private long _surfaceOverlapSamples;
        private long _surfacePinnedSamples;
        private long _surfaceFreeSamples;
        private long _surfaceDeeperThan1cm;
        private long _surfacePinnedDeeperThan1cm;
        private long _surfaceFreeDeeperThan1cm;
        private long _surfaceDeeperThan2cm;
        private int _surfaceOverlapFrames;
        private int _surfaceFirstOverlapFrame = -1;
        private int _surfaceLastOverlapFrame = -1;
        private int _surfaceFreeOverlapFrames;
        private float _surfaceWorstDepth;
        private int _surfaceWorstDepthFrame = -1;
        private int _surfaceWorstDepthSample = -1;
        private int _surfaceWorstDepthCollider = -1;
        private bool _surfaceWorstDepthPinned;
        private float _surfaceWorstFreeDepth;
        private int _surfaceWorstFreeFrame = -1;
        private int _surfaceWorstFreeSample = -1;
        private int _surfaceWorstFreeCollider = -1;
        private float _surfaceWorstPinnedDepth;
        private int _surfaceWorstPinnedFrame = -1;
        private int _surfaceWorstPinnedSample = -1;
        private int _surfaceWorstPinnedCollider = -1;
        private int[] _surfaceByCollider;
        private float[] _surfaceMaxDepthByCollider;
        private float _surfaceMinClearance = float.PositiveInfinity;
        private int _surfaceMinClearanceFrame = -1;
        private int _surfaceMinClearanceCollider = -1;
        private float _waistbandMaxDisplacement;
        private double _waistbandSumDisplacement;
        private long _waistbandDisplacementSamples;

        // --- arm-end per-frame surface measurement ---
        // The four T-001272 arm-end capsules keep their own limb index (leftHand, rightHand,
        // leftForearm, rightForearm), so their frames, samples, depths and runs stay comparable
        // with the earlier rounds; the six T-001273 arm-end proxies (wrist, palm, elbow on each
        // side) are six more limb indices, and the arm-end aggregate covers all ten.
        private const int ArmLimbCount = 10;
        private static readonly string[] ArmLimbNames = { "leftHand", "rightHand", "leftForearm", "rightForearm", "leftWrist", "rightWrist", "leftPalm", "rightPalm", "leftElbow", "rightElbow" };
        private int[] _armLimbOfCollider = new int[0];
        private readonly int[] _armLimbFrames = new int[ArmLimbCount];
        private readonly long[] _armLimbSamples = new long[ArmLimbCount];
        private readonly float[] _armLimbMaxDepth = new float[ArmLimbCount];
        private readonly int[] _armLimbMaxDepthFrame = { -1, -1, -1, -1, -1, -1, -1, -1, -1, -1 };
        private readonly int[] _armLimbRuns = new int[ArmLimbCount];
        private readonly int[] _armLimbLongestRunFrames = new int[ArmLimbCount];
        private readonly int[] _armLimbLongestRunFirstFrame = { -1, -1, -1, -1, -1, -1, -1, -1, -1, -1 };
        private readonly int[] _armLimbLongestRunLastFrame = { -1, -1, -1, -1, -1, -1, -1, -1, -1, -1 };
        private readonly long[] _armLimbLongestRunSamples = new long[ArmLimbCount];
        private readonly float[] _armLimbLongestRunMaxDepth = new float[ArmLimbCount];
        private readonly int[] _armLimbCurrentRunFrames = new int[ArmLimbCount];
        private readonly int[] _armLimbCurrentRunFirstFrame = { -1, -1, -1, -1, -1, -1, -1, -1, -1, -1 };
        private readonly long[] _armLimbCurrentRunSamples = new long[ArmLimbCount];
        private readonly float[] _armLimbCurrentRunMaxDepth = new float[ArmLimbCount];
        private long _surfaceArmOverlapSamples;
        private int _surfaceArmOverlapFrames;
        private int _surfaceArmOverlapFirstFrame = -1;
        private int _surfaceArmOverlapLastFrame = -1;
        private long _surfaceArmDeeperThan1cmSamples;
        private int _surfaceArmDeeperThan1cmFrames;
        private float _surfaceArmWorstDepth;
        private int _surfaceArmWorstDepthFrame = -1;
        private int _surfaceArmWorstDepthLimb = -1;
        private int _surfaceArmRuns;
        private int _surfaceArmLongestRunFrames;
        private int _surfaceArmLongestRunFirstFrame = -1;
        private int _surfaceArmLongestRunLastFrame = -1;
        private long _surfaceArmLongestRunSamples;
        private float _surfaceArmLongestRunMaxDepth;
        private int _surfaceArmCurrentRunFrames;
        private int _surfaceArmCurrentRunFirstFrame = -1;
        private long _surfaceArmCurrentRunSamples;
        private float _surfaceArmCurrentRunMaxDepth;
        private long _surfaceArmSqueezedSamples;
        private int _surfaceArmSqueezedFrames;
        private float _surfaceArmMinEffectiveGap = float.PositiveInfinity;
        private float _maxEdgeStretch = 1f;
        private int _maxEdgeStretchFrame = -1;
        private int _stretchCountOver15AtMax;
        private int _stretchCountOver2AtMax;
        private int _maxStretchVertexA = -1;
        private int _maxStretchVertexB = -1;
        private float _maxStretchRest = 0f;
        private float _maxStretchDeformed = 0f;
        private Vector3 _maxStretchPosA;
        private Vector3 _maxStretchPosB;
        private bool _maxStretchPinnedA;
        private bool _maxStretchPinnedB;
        private string _maxStretchColliderA = string.Empty;
        private string _maxStretchColliderB = string.Empty;
        private float _maxStretchClearanceA;
        private float _maxStretchClearanceB;
        private float _maxDeformedEdge = 0f;
        private int _maxDeformedEdgeFrame = -1;
        private float _restEdgeMaxM;
        private int _surfaceArmMinEffectiveGapFrame = -1;
        private int _surfaceArmMinEffectiveGapLimb = -1;
        private int _surfaceArmMinEffectiveGapCollider = -1;
        private long _surfaceMultiColliderSamples;
        private readonly List<ArmSurfaceFrame> _armSurfaceFrames = new List<ArmSurfaceFrame>();

        private sealed class ArmSurfaceFrame
        {
            public int Frame;
            public int Samples;
            public int PinnedSamples;
            public int FreeSamples;
            public float MaxDepth;
            public int DeepestLimb;
            public int[] LimbSamples = new int[ArmLimbCount];
            public float[] LimbMaxDepth = new float[ArmLimbCount];
            public int DeepestSample = -1;
            public bool DeepestPinned;
            public float DeepestVertexMinAxis;
            public float DeepestVertexMinClearance;
            public float DeepestTriangleMaxEdge;
            public int SqueezedSamples;
            public int SqueezedPinnedSamples;
            public float MinEffectiveGap;
            public int GapLimb;
            public int GapCollider;
        }

        private sealed class LimbMeshExtent
        {
            public string Name;
            public int Vertices;
            public float RadialMedian;
            public float RadialP95;
            public float RadialMax;
            public float RadialMaxHead;
            public float RadialMaxCovered;
            public float TMin;
            public float TMax;
            public float HeadFraction;
            public string Profile;
        }

        /// <summary>One T-001273 joint, palm or pelvis proxy: its name, the measured rest-pose radius and the numbers that produced it (for the report).</summary>
        private sealed class JointProxy
        {
            public string Name;
            public string Axis;
            public float Radius;
            public int Vertices;
            public float RadialMedian;
            public float RadialP95;
            public float RadialMax;
            public float SpanM;
            public bool Created;
            public float ColliderRadius;
        }

        private readonly List<BodyCollider> _colliders = new List<BodyCollider>();
        private readonly List<int> _lapColliders = new List<int>();
        private readonly List<ObstacleCollider> _obstacles = new List<ObstacleCollider>();
        private readonly Transform _chest;
        private long[] _propOverlapsByCollider;
        private long _propOverlapSamples;
        private long _propOverlapFreeSamples;
        private long _propOverlapFreeDeeperThan1mm;
        private long _propOverlapFreeDeeperThan1cm;
        private long _propOverlapPinnedSamples;
        private long _propNearSamples;
        private int _propOverlapFrames;
        private int _propOverlapFirstFrame = -1;
        private int _propOverlapLastFrame = -1;
        private float _worstPropOverlapDepth;
        private int _worstPropOverlapFrame = -1;
        private int _worstPropOverlapParticle = -1;
        private int _worstPropOverlapCollider = -1;
        private float _worstFreePropOverlapDepth;
        private int _worstFreePropOverlapFrame = -1;
        private int _worstFreePropOverlapParticle = -1;
        private int _worstFreePropOverlapCollider = -1;
        private float _worstPinnedPropOverlapDepth;
        private int _worstPinnedPropOverlapFrame = -1;
        private long _nonFiniteSamples;
        private float _minParticleHeight = float.PositiveInfinity;
        private float _maxParticleHeight = float.NegativeInfinity;
        private int _lyingFrames;
        private int _lyingFirstFrame = -1;
        private int _lyingLastFrame = -1;
        private long _drapeSamples;
        private double _drapeHeightSum;
        private double _drapeRigidHeightSum;
        private float _drapeMaxHeight = float.NegativeInfinity;
        private float _drapeMinHeight = float.PositiveInfinity;
        private long _drapeLapContactSamples;
        private long _drapeFloorContactSamples;
        private readonly List<HandProbe> _handProbes = new List<HandProbe>();
        private long _handOverlapSamples;
        private int _handOverlapFrames;
        private int _handOverlapFirstFrame = -1;
        private int _handOverlapLastFrame = -1;
        private long _handOverlapLeftSamples;
        private long _handOverlapRightSamples;
        private long _handOverlapPinnedSamples;
        private long _handOverlapFreeSamples;
        private int _handOverlapFreeFrames;
        private float _worstHandOverlapDepth;
        private int _worstHandOverlapFrame = -1;
        private int _worstHandOverlapParticle = -1;
        private string _worstHandOverlapHand = string.Empty;
        private float _worstFreeHandOverlapDepth;
        private int _worstFreeHandOverlapFrame = -1;
        private int _worstFreeHandOverlapParticle = -1;
        private string _worstFreeHandOverlapHand = string.Empty;
        private GravityProbeResult _gravityProbe;

        // --- T-001273: joint and pelvis proxies, their radius measurements and coverage ---
        private Vector3[] _restWorldVertices;
        private int[] _restDominantBone;
        private readonly List<JointProxy> _jointProxies = new List<JointProxy>();
        private int _proxyCoverageVertices;
        private int _proxyCoverageBefore;
        private int _proxyCoverageAfter;
        private string _proxyCoverageByBone = string.Empty;
        private float[] _proxyAdjacentWorstGap = new float[0];
        private int _proxyAdjacentChecked;
        private int _baseColliderCount;
        private float _proxyMaxAdjacentGap = float.NegativeInfinity;
        private int _proxyMaxAdjacentGapFrame = -1;
        private string _proxyMaxAdjacentGapPair = string.Empty;

        // --- T-001287: character collision profile prototype (bone-local primitives added on top of the base capsules) ---
        private CollisionProfileFile _collisionProfile;
        private string _collisionProfileError = string.Empty;
        private readonly List<ProfileCollider> _profileColliders = new List<ProfileCollider>();
        private long _profileCoverageVertices;
        private long _profileCoverageInsideRadius;
        private long _profileCoverageInsideEffective;
        private string _profileCoverageByPrimitive = string.Empty;
        private string _profileCoverageByRegion = string.Empty;
        private long _profileSurfaceInside;
        private long _profileSurfaceInsidePinned;
        private long _profileSurfaceInsideFree;
        private long _profileSurfaceDeeperThan1cm;
        private long _profileSurfaceSqueezed;
        private float _profileSurfaceWorstDepth;
        private int _profileSurfaceWorstFrame = -1;
        private string _profileSurfaceWorstPrimitive = string.Empty;
        private int _profileSurfaceOverlapFrames;
        private bool _profileFrameAny;
        private long[] _profileSurfaceByPrimitive = new long[0];
        private float[] _profileSurfaceMaxByPrimitive = new float[0];
        private float _profileBaseMinGap = float.PositiveInfinity;
        private int _profileBaseMinGapFrame = -1;
        private string _profileBaseMinGapPair = string.Empty;
        private int _profileBaseOverlapFrames;
        private bool _profileFrameBaseOverlap;
        private int _profileSyncChecks;
        private int _profileSyncStaleReads;
        private float _profileSyncMaxColliderToBone;
        private float _profileSyncMaxPhysicsBoundsToBone;
        private float _profileSyncMaxObiWorldToBone;
        private float _profileSyncMaxObiAabbToBone;
        private Vector3[] _profilePrevCentre = new Vector3[0];
        private bool _profileSyncPrevValid;

        // --- T-001273: animation -> physics synchronisation proof ---
        private int _syncFrames;
        private int _syncChecks;
        private int _syncMovedChecks;
        private int _syncStaleReads;
        private float _syncMaxColliderToBone;
        private int _syncMaxColliderToBoneFrame = -1;
        private float _syncMaxPhysicsBoundsToBone;
        private int _syncMaxPhysicsBoundsToBoneFrame = -1;
        private float _syncMaxObiWorldToBone;
        private int _syncMaxObiWorldToBoneFrame = -1;
        private float _syncMaxObiAabbToBone;
        private int _syncMaxObiAabbToBoneFrame = -1;
        private float _syncMaxMove;
        private int _syncMaxMoveFrame = -1;
        private Vector3[] _syncPrevCentre;
        private bool _syncPrevValid;

        // --- solver cost and fast-hand tunnelling check (T-001274) ---
        private int _solveFrames;
        private double _solveTotalMs;
        private double _solveMinMs = double.PositiveInfinity;
        private int _solveMinMsFrame = -1;
        private double _solveMaxMs;
        private int _solveMaxMsFrame = -1;
        private double _solveWarmupMs;
        private int _solveWarmupStepsMeasured;
        private float _restEdgeMinM;
        private float _restEdgeMedianM;
        private float _armEndMaxFrameMoveM;
        private int _armEndMaxFrameMoveFrame = -1;
        private string _armEndMaxFrameMoveCollider = string.Empty;
        private float _armEndMinClearance = float.PositiveInfinity;
        private int _armEndMinClearanceFrame = -1;
        private string _armEndMinClearanceCollider = string.Empty;
        private int _armContactFrames;
        private int _armContactCurrentRun;
        private int _armContactCurrentFirst = -1;
        private int _armContactLongestRun;
        private int _armContactLongestFirst = -1;
        private int _armContactLongestLast = -1;
        private Vector3[] _sweepPrevHead = new Vector3[0];
        private Vector3[] _sweepPrevTail = new Vector3[0];
        private bool _sweepPrevSet;
        private int _sweepNearFrames;
        private long _sweepEdgeTests;
        private int _sweepCrossings;
        private int _sweepFirstCrossingFrame = -1;
        private string _sweepFirstCrossingCollider = string.Empty;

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
        private long _overlapFreeDeeperThan1mm;
        private long _overlapFreeDeeperThan1cm;
        private long _overlapFreeDeeperThan2cm;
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
        private int _worstFreeOverlapParticle = -1;
        private int _worstFreeOverlapCollider = -1;
        private float _worstPinnedOverlapClearance = float.PositiveInfinity;
        private int _worstPinnedOverlapFrame = -1;
        private int _solverSteps;
        private int _warmupFrames;
        private float _rigidReferenceError = -1f;
        private bool _initialised;
        private bool _disposed;
        private int _selfCollisionParticles;
        private int _particleContacts;
        private int _particleContactFrames;
        private int _particleContactsMax;

        // --- cloth debug visualisation (-vcDebugCloth on) ---
        private bool _debugCloth;
        private float _frameDebugMaxDepth;
        private float _frameDebugMinClearance = float.PositiveInfinity;
        private readonly List<Vector3> _frameMarkerPositions = new List<Vector3>();
        private readonly List<float> _frameMarkerDepths = new List<float>();
        private readonly List<bool> _frameMarkerPinned = new List<bool>();
        private readonly List<Vector3> _frameBodyMarkerPositions = new List<Vector3>();
        private readonly List<float> _frameBodyMarkerDepths = new List<float>();
        private readonly List<bool> _frameBodyMarkerPinned = new List<bool>();
        private SkirtClothDebugFrame _debugFrame;
        private float _debugBestMaxDepth = -1f;
        private float _debugBestMinClearance = float.PositiveInfinity;

        // --- T-001289: skin-penetration spatial and temporal diagnostics ---
        private bool _penetrationDiagnostics;
        private string _characterName = string.Empty;
        private Transform[] _humanoidJointTransforms = new Transform[0];
        private string[] _humanoidJointNames = new string[0];
        private Vector3[] _humanoidJointWorld = new Vector3[0];
        private Dictionary<Transform, int> _humanoidRegionByTransform = new Dictionary<Transform, int>();
        private float[] _bodyVertexRegionWeights = new float[0];
        private int[] _bodyVertexInfluenceCount = new int[0];
        private float[] _bodyVertexDominantWeight = new float[0];
        private int[] _skinTriangleRegion = new int[0];
        private int[] _skinTriangleInfluenceCount = new int[0];
        private float[] _skinTriangleDominantWeight = new float[0];
        private int[] _skinBoundaryEdges = new int[0];
        private int[] _clothBoundaryEdges = new int[0];
        private readonly List<SkinPenetrationSample> _penetrationSamples = new List<SkinPenetrationSample>();
        private readonly List<PenetrationFrameRecord> _penetrationFrameRecords = new List<PenetrationFrameRecord>();
        private readonly List<Vector3> _frameSkinMarkerPositions = new List<Vector3>();
        private readonly List<float> _frameSkinMarkerDepths = new List<float>();
        private readonly List<bool> _frameSkinMarkerPinned = new List<bool>();
        private readonly List<int> _frameSkinMarkerRegions = new List<int>();
        private readonly List<bool> _frameSkinMarkerOutside = new List<bool>();
        private readonly List<Vector3> _frameClothMarkerPositions = new List<Vector3>();
        private readonly List<float> _frameClothMarkerDepths = new List<float>();
        private readonly List<bool> _frameClothMarkerPinned = new List<bool>();
        private float _frameDiagWorstSkinDepth;
        private int _frameDiagWorstSkinSample = -1;
        private int _frameDiagWorstSkinTriangle = -1;

        private struct SkinPenetrationSample
        {
            public int Frame;
            public int Sample;
            public bool Pinned;
            public int Region;
            public int Triangle;
            public float Depth;
            public Vector3 Position;
            public int Capsule;
            public float CapsuleSignedDistance;
            public bool OutsideAllCapsules;
            public int InfluenceCount;
            public float DominantWeight;
            public int Joint;
            public float JointDistance;
        }

        private sealed class PenetrationFrameRecord
        {
            public int Frame;
            public int SkinSamples;
            public int SkinPinnedSamples;
            public int Both;
            public int Neither;
            public int LayerOnly;
            public int WholeSamples;
            public int ClothSamples;
        }

        // --- T-001277: actual body-mesh penetration (separate from the capsule proxy metric) ---
        // The body mesh is the renderer the skirt was cut from (Body: 4 sub-meshes, 10994 triangles)
        // minus the skirt's own 220 triangles: 10774 triangles. Every frame the renderer is baked
        // (BakeMesh, the same call the renderer's snapshot mesh uses) and a bounding-volume
        // hierarchy is built over its world-space triangles. A skirt-surface sample is inside the
        // body mesh when the nearest point on the body mesh has the sample on the inner side of
        // the surface normal there (angle-weighted vertex normals, interpolated at the closest
        // point): depth = distance to the nearest body triangle. The mesh is not watertight (open
        // components: the top's hem 58 boundary edges, the body skin 38), so the sign is a
        // nearest-surface test and is only meaningful next to the surface, which is where a skirt
        // sample is measured; the winding number of the whole mesh is recorded for the worst
        // sample of a frame as an independent check.
        private const int BodyMeshBvhLeafSize = 8;
        private const int BodyMeshRayCount = 24;
        private const float BodyMeshWeldM = 1e-4f;
        private SkinnedMeshRenderer _bodyRenderer;
        private Mesh _bodyBakeMesh;
        private int[] _bodyTriangleVertices;
        private int _bodyTriangleCount;
        private int _bodyVertexCount;
        private float _bodyNormalSign = 1f;
        private Vector3[] _bodyWorld;
        private Vector3[] _bodyRayDirections;
        private Vector3[] _bodyCentroids;
        private int[] _bodyBvhOrder;
        private int[] _bodyBvhNodeStart;
        private int[] _bodyBvhNodeCount;
        private int[] _bodyBvhNodeLeft;
        private int[] _bodyBvhNodeRight;
        private Vector3[] _bodyBvhNodeMin;
        private Vector3[] _bodyBvhNodeMax;
        private readonly int[] _bodyBvhStack = new int[64];
        private BodyBvhAxisComparer[] _bodyBvhAxisComparer;
        private int _bodyBvhNodeTotal;
        private int _bodyMeshWeldedVertices;
        private int _bodyMeshComponents;
        private int _bodyMeshBoundaryEdges;
        private int _bodyMeshNonManifoldEdges;
        private long _bodyMeshSamples;
        private long _bodyMeshInsideSamples;
        private long _bodyMeshInsidePinnedSamples;
        private long _bodyMeshInsideFreeSamples;
        private long _bodyMeshInsideDeeperThan1cm;
        private long _bodyMeshInsidePinnedDeeperThan1cm;
        private long _bodyMeshInsideFreeDeeperThan1cm;
        private long _bodyMeshInsideDeeperThan2cm;
        private int _bodyMeshInsideFrames;
        private int _bodyMeshInsideFirstFrame = -1;
        private int _bodyMeshInsideLastFrame = -1;
        private float _bodyMeshWorstDepth;
        private int _bodyMeshWorstDepthFrame = -1;
        private int _bodyMeshWorstDepthSample = -1;
        private bool _bodyMeshWorstDepthPinned;
        private float _bodyMeshWorstFreeDepth;
        private int _bodyMeshWorstFreeFrame = -1;
        private int _bodyMeshWorstFreeSample = -1;
        private float _bodyMeshWorstPinnedDepth;
        private int _bodyMeshWorstPinnedFrame = -1;
        private int _bodyMeshWorstPinnedSample = -1;
        private float _bodyMeshWorstWinding = float.NaN;
        private int _bodyMeshWorstWindingFrame = -1;
        private readonly List<BodyMeshFrameRecord> _bodyMeshFrames = new List<BodyMeshFrameRecord>();

        // --- T-001288: the body-mesh metric split by layer ---
        // The Body renderer's sub-meshes are classified by material name: the skin layer is every
        // sub-mesh whose material name contains SKIN (the body skin), the clothing layer is every
        // other sub-mesh of the same renderer (the blouse top Tops_01_CLOTH, the shoes
        // Shoes_01_CLOTH and the hair back HairBack_00_HAIR). Skin triangles are stored first in
        // the triangle list, so the whole-mesh vote and winding are the exact sum of the two
        // layer votes and windings and every whole-mesh number above is unchanged. A sample is
        // inside a layer when that layer's own 24-direction vote is above 0.5; depth is the
        // distance to the nearest triangle of the same layer.
        private int _bodySkinTriangleCount;
        private int _bodyClothTriangleCount;
        private int _bodySkinVertexCount;
        private int _bodyClothVertexCount;
        private string _bodySkinMaterialNames = string.Empty;
        private string _bodyClothMaterialNames = string.Empty;
        private long _bodySkinInsideSamples;
        private long _bodySkinInsidePinnedSamples;
        private long _bodySkinInsideFreeSamples;
        private long _bodySkinInsideDeeperThan1cm;
        private long _bodySkinInsidePinnedDeeperThan1cm;
        private long _bodySkinInsideFreeDeeperThan1cm;
        private long _bodySkinInsideDeeperThan2cm;
        private int _bodySkinInsideFrames;
        private int _bodySkinInsideFirstFrame = -1;
        private int _bodySkinInsideLastFrame = -1;
        private float _bodySkinWorstDepth;
        private int _bodySkinWorstDepthFrame = -1;
        private int _bodySkinWorstDepthSample = -1;
        private bool _bodySkinWorstDepthPinned;
        private float _bodySkinWorstFreeDepth;
        private int _bodySkinWorstFreeFrame = -1;
        private int _bodySkinWorstFreeSample = -1;
        private float _bodySkinWorstPinnedDepth;
        private int _bodySkinWorstPinnedFrame = -1;
        private int _bodySkinWorstPinnedSample = -1;
        private float _bodySkinWorstWinding = float.NaN;
        private int _bodySkinWorstWindingFrame = -1;
        private long _bodyClothInsideSamples;
        private long _bodyClothInsidePinnedSamples;
        private long _bodyClothInsideFreeSamples;
        private long _bodyClothInsideDeeperThan1cm;
        private long _bodyClothInsidePinnedDeeperThan1cm;
        private long _bodyClothInsideFreeDeeperThan1cm;
        private long _bodyClothInsideDeeperThan2cm;
        private int _bodyClothInsideFrames;
        private int _bodyClothInsideFirstFrame = -1;
        private int _bodyClothInsideLastFrame = -1;
        private float _bodyClothWorstDepth;
        private int _bodyClothWorstDepthFrame = -1;
        private int _bodyClothWorstDepthSample = -1;
        private bool _bodyClothWorstDepthPinned;
        private float _bodyClothWorstFreeDepth;
        private int _bodyClothWorstFreeFrame = -1;
        private int _bodyClothWorstFreeSample = -1;
        private float _bodyClothWorstPinnedDepth;
        private int _bodyClothWorstPinnedFrame = -1;
        private int _bodyClothWorstPinnedSample = -1;
        private float _bodyClothWorstWinding = float.NaN;
        private int _bodyClothWorstWindingFrame = -1;
        // Samples inside both layer votes (above 0.5 each: inside the body skin and inside the
        // blouse), and whole-mesh-inside samples that neither layer vote counts inside (a
        // fractional sum across the two open layers). The reported counts give the accounting
        // whole = skin + clothing - both + neither - layerOnly, where the residual
        // layerOnly = skin + clothing - both + neither - whole is the samples whose one layer
        // vote is above 0.5 while the whole-mesh sum is not (the other layer's vote is negative:
        // the open blouse bowl seen from outside).
        private long _bodyMeshInsideBothLayersSamples;
        private long _bodyMeshInsideNeitherLayerSamples;
        private long _bodyMeshLayerOnlySamples;

        // Per-frame overlap counters: MeasureMeshSurface fills the proxy ones, Measure fills the
        // particle squeeze, MeasureBodyMesh consumes them for the frame record.
        private int _frameProxyOverlapSamples;
        private int _frameProxyPinnedSamples;
        private float _frameProxyDeepestDepth;
        private int _frameProxyDeepestCollider = -1;
        private int _frameSqueezedSamples;
        private int _frameSqueezedPinnedSamples;
        private int _frameSqueezedParticles;
        private int _frameSqueezedPinnedParticles;

        private sealed class BodyMeshFrameRecord
        {
            public int Frame;
            public int ProxySamples;
            public int ProxyPinnedSamples;
            public float ProxyMaxDepth;
            public int ProxyDeepestCollider = -1;
            public int BodySamples;
            public int BodyPinnedSamples;
            public int BodyFreeSamples;
            public float BodyMaxDepth;
            public int BodyWorstSample = -1;
            public bool BodyWorstPinned;
            public float Winding;
            public float CapsuleIntersection;
            public string CapsuleIntersectionPair = string.Empty;
            public string CapsuleIntersections = string.Empty;
            public float MinEffectiveGap = float.PositiveInfinity;
            public string MinEffectiveGapPair = string.Empty;
            public int SqueezedSamples;
            public int SqueezedPinnedSamples;
            public int SqueezedParticles;
            public int SqueezedPinnedParticles;
            public int SkinSamples;
            public int SkinPinnedSamples;
            public int SkinFreeSamples;
            public float SkinMaxDepth;
            public int SkinWorstSample = -1;
            public float SkinWorstWinding = float.NaN;
            public int ClothSamples;
            public int ClothPinnedSamples;
            public int ClothFreeSamples;
            public float ClothMaxDepth;
            public int ClothWorstSample = -1;
            public float ClothWorstWinding = float.NaN;
            public int SkinClothBothSamples;
            public int SkinClothNeitherSamples;
            public int LayerOnlySamples;
        }

        private sealed class BodyBvhAxisComparer : IComparer<int>
        {
            public Vector3[] Centroids;
            public int Axis;

            public int Compare(int a, int b)
            {
                var ca = Axis == 0 ? Centroids[a].x : (Axis == 1 ? Centroids[a].y : Centroids[a].z);
                var cb = Axis == 0 ? Centroids[b].x : (Axis == 1 ? Centroids[b].y : Centroids[b].z);
                return ca.CompareTo(cb);
            }
        }

        private SkirtClothRig(Vrm10Instance instance, SkirtLookup.SkirtInfo skirt, string characterName, IReadOnlyList<ClothObstacle> obstacles)
        {
            _skirt = skirt;
            _characterName = characterName ?? string.Empty;
            _penetrationDiagnostics = SkirtCloth.PenetrationDiagnostics;
            _skinBones = skirt.renderer.bones;
            InitialiseHumanoidDiagnostics(instance.Humanoid);
            InitialiseBodyMesh();
            _sourceSkirtMesh = SkirtLookup.BuildSkirtMesh(skirt.renderer, skirt);
            _sourceVertexCount = _sourceSkirtMesh.vertexCount;
            _sourceTriangles = _sourceSkirtMesh.triangles;
            _sourceWaistband = ComputeSourceWaistband(_sourceSkirtMesh);
            _skirtMesh = SubdivideSkirtMesh(_sourceSkirtMesh, ClothMeshSubdivision, _sourceWaistband,
                out _waistbandPinVertex, out _waistbandRingVertex, out _sourceLatticeVertex, out _fineTriangles,
                out _fineNormalsLocal, out _fineTangents, out _fineUv);
            _skirtVertices = _skirtMesh.vertices;
            for (var t = 0; t + 2 < _skirt.triangles.Length; t += 3)
            {
                _skirtTriangleKeys.Add(TriangleKey(_skirt.triangles[t], _skirt.triangles[t + 1], _skirt.triangles[t + 2]));
            }

            var sourceWaistbandCount = 0;
            for (var v = 0; v < _sourceWaistband.Length; v++)
            {
                if (_sourceWaistband[v])
                {
                    sourceWaistbandCount++;
                }
            }

            var ringPinCount = 0;
            for (var v = 0; v < _waistbandPinVertex.Length; v++)
            {
                if (_waistbandPinVertex[v])
                {
                    ringPinCount++;
                }
            }

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH cloth mesh: source {0} vertices / {1} triangles subdivided by order {2} to {3} vertices / {4} triangles (edges 4x shorter at rest); {5} source waistband vertices, {6} ring vertices pinned",
                _sourceVertexCount,
                _sourceTriangles.Length / 3,
                ClothMeshSubdivision,
                _skirtVertices.Length,
                _fineTriangles.Length / 3,
                sourceWaistbandCount,
                ringPinCount));

            _hips = instance.Humanoid.GetBoneTransform(HumanBodyBones.Hips);
            if (_hips == null)
            {
                throw new InvalidOperationException("the loaded rig has no humanoid hips bone");
            }

            _chest = instance.Humanoid.GetBoneTransform(HumanBodyBones.Chest)
                     ?? instance.Humanoid.GetBoneTransform(HumanBodyBones.UpperChest)
                     ?? instance.Humanoid.GetBoneTransform(HumanBodyBones.Spine);

            _solverGo = new GameObject("ObiSkirtClothSolver");
            _solver = _solverGo.AddComponent<ObiSolver>();
            _solver.simulateWhenInvisible = true;
            _solver.substeps = Substeps / ContactPasses;
            _solver.gravity = new Vector3(0f, GravityY, 0f);
            _solver.parameters.damping = SolverDamping;
            _solver.distanceConstraintParameters.iterations = DistanceIterations;
            _solver.bendingConstraintParameters.iterations = BendingIterations;
            _solver.skinConstraintParameters.iterations = SkinIterations;
            _solver.collisionConstraintParameters.iterations = CollisionIterations;
            // Surface-collision sweep (T-001285): the solver's Frank-Wolfe iteration count and
            // tolerance (Obi's defaults 8 / 0.005 m; only read when surfaceCollisions is on).
            _solver.parameters.surfaceCollisionIterations = SkirtCloth.SurfaceCollisionIterations;
            _solver.parameters.surfaceCollisionTolerance = SkirtCloth.SurfaceCollisionTolerance;
            // Depenetration and collision-margin sweep (T-001286): the solver's one-step
            // depenetration velocity cap and contact-generation margin (the rig's defaults
            // 10 m/s / 0.02 m = Obi's defaults; set explicitly so the reported values come from
            // the path that runs).
            _solver.parameters.maxDepenetration = SkirtCloth.MaxDepenetration;
            _solver.parameters.collisionMargin = SkirtCloth.CollisionMargin;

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
            // A thin collision radius: the default is half the shortest neighbour edge (about 0.023 m).
            if (ParticleCollisionRadiusM > 0f && _blueprint.principalRadii != null)
            {
                for (var i = 0; i < _blueprint.principalRadii.Length; i++)
                {
                    _blueprint.principalRadii[i] = Vector3.one * ParticleCollisionRadiusM;
                }
            }

            var distanceConstraints = _blueprint.GetConstraintsByType(Oni.ConstraintType.Distance) as ObiConstraints<ObiDistanceConstraintsBatch>;
            var distanceConstraintCount = 0;
            if (distanceConstraints != null)
            {
                for (var b = 0; b < distanceConstraints.batchCount; b++)
                {
                    distanceConstraintCount += distanceConstraints.batches[b].activeConstraintCount;
                }
            }

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH blueprint: {0} particles, {1} distance constraints in {2} batches, {3} triangles, {4} vertices",
                _blueprint.positions != null ? _blueprint.positions.Length : 0,
                distanceConstraintCount,
                distanceConstraints != null ? distanceConstraints.batchCount : 0,
                _fineTriangles.Length / 3,
                _skirtVertices.Length));

            // Surface-collision sweep (T-001285): ObiSkinnedClothBlueprint.Initialize generates
            // deformableTriangles but never calls CreateSimplices (the plain ObiClothBlueprint
            // does), so blueprint.triangles stays null and PushSimplices would add zero
            // simplices even with surfaceCollisions on. The topology is the same, so the
            // simplex list is exactly the deformable triangle list; set it before the actor is
            // attached to the blueprint. Off leaves the blueprint untouched (triangles null).
            if (SkirtCloth.SurfaceCollisions && _blueprint.triangles == null)
            {
                _blueprint.triangles = (int[])_blueprint.deformableTriangles.Clone();
            }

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
            _maxCompressionValue = float.IsNaN(SkirtCloth.MaxCompressionOverride) ? MaxCompression : SkirtCloth.MaxCompressionOverride;
            _tetherScaleValue = SkirtCloth.TetherScale > 0f ? SkirtCloth.TetherScale : 1f;
            _tethersValue = SkirtCloth.TetherScale > 0f || TethersEnabled;
            _cloth.maxCompression = _maxCompressionValue;
            _cloth.bendConstraintsEnabled = true;
            _cloth.bendCompliance = BendComplianceValue;
            _cloth.maxBending = MaxBendingValue;
            _cloth.aerodynamicsEnabled = true;
            _cloth.drag = Drag;
            _cloth.lift = Lift;
            _cloth.tetherConstraintsEnabled = _tethersValue;
            if (SkirtCloth.TetherScale > 0f)
            {
                _cloth.tetherScale = SkirtCloth.TetherScale;
            }
            // Obi's ObiActor.SetSelfCollisions only writes the solver phases when
            // Application.isPlaying, so in this batch-mode edit-mode session the SelfCollide flag
            // is set on the particles' phases by hand further down (after _solverIndex is built).
            _cloth.selfCollisions = SkirtCloth.SelfCollisions;
            // Surface-collision sweep (T-001285): set once the actor is loaded (isLoaded is
            // checked above), so ObiActor.surfaceCollisions marks solver.dirtySimplices with the
            // blueprint's simplex types (point + triangle for cloth); the first StartSimulation's
            // PushSimplices then rebuilds the simplex list and solver.simplexCounts (1,848 point
            // simplices -> 3,520 triangle simplices). The property is the only way to enable it
            // for skinned cloth in 7.2 (no inspector checkbox).
            _cloth.surfaceCollisions = SkirtCloth.SurfaceCollisions;
            _solver.particleCollisionConstraintParameters.iterations = ParticleCollisionIterations;

            // Cloth friction material (T-001332 sweep): the rig has no collision material anywhere,
            // so every cloth contact combines to Obi's zero-friction default struct. A material
            // here applies to all of the cloth's contacts (body capsules and floor alike).
            ApplyClothCollisionMaterial();

            var skinConstraints = _blueprint.GetConstraintsByType(Oni.ConstraintType.Skin) as ObiConstraints<ObiSkinConstraintsBatch>;
            if (skinConstraints == null || skinConstraints.batchCount == 0)
            {
                throw new InvalidOperationException("the skirt blueprint has no skin constraints");
            }

            _skinBatch = skinConstraints.batches[0];
            for (var i = 0; i < _skinBatch.activeConstraintCount; i++)
            {
                _skinBatch.skinRadiiBackstop[i * 3] = SkinRadiusValue;
                _skinBatch.skinRadiiBackstop[i * 3 + 1] = SkinBackstopRadiusM;
                _skinBatch.skinRadiiBackstop[i * 3 + 2] = 0f;
                _skinBatch.skinCompliance[i] = SkinComplianceValue;
            }

            _currentSkinRadius = SkinRadiusValue;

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

            // Solver index -> local particle index map for the constraint diagnostics.
            var maxSolverIndex = 0;
            for (var i = 0; i < _particleCount; i++)
            {
                if (_solverIndex[i] > maxSolverIndex)
                {
                    maxSolverIndex = _solverIndex[i];
                }
            }

            _solverToLocal = new int[maxSolverIndex + 1];
            for (var i = 0; i < _solverToLocal.Length; i++)
            {
                _solverToLocal[i] = -1;
            }

            for (var i = 0; i < _particleCount; i++)
            {
                _solverToLocal[_solverIndex[i]] = i;
            }

            _isStuck = new bool[_particleCount];

            // Self collision (-vcClothSelfCollisions on): the particle grid of Obi's burst solver
            // rejects every same-group pair unless both particles carry the SelfCollide phase
            // flag; ObiActor.SetSelfCollisions is gated on Application.isPlaying, so the flag is
            // written here directly. The count is reported (selfCollisionParticles) so an
            // enabled-but-inert measurement is visible.
            _selfCollisionParticles = 0;
            if (SkirtCloth.SelfCollisions)
            {
                for (var i = 0; i < _particleCount; i++)
                {
                    var solverIndex = _solverIndex[i];
                    _solver.phases[solverIndex] = _solver.phases[solverIndex] | (int)ObiUtils.ParticleFlags.SelfCollide;
                    _selfCollisionParticles++;
                }
            }

            _debugCloth = SkirtCloth.DebugCloth;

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

            _bindPoses = _skirtMesh.bindposes;
            _boneDeform = new Matrix4x4[_skinBones.Length];

            // --- the waistband particles (soft hold: dynamic pin constraints on the Hips bone) ---
            // The pin set is the subdivided waistband ring: every fine vertex whose contributing
            // source vertices are all waistband vertices (the 33 source ring vertices and the
            // lattice points along the ring edges). Vertices below the ring are not pinned even
            // though their interpolated hips weight is non-zero.
            var boneWeights = _skirtMesh.boneWeights;
            var waistband = _waistbandPinVertex;
            _skirtVertexHipsWeight = new float[_skirtVertices.Length];
            for (var v = 0; v < waistband.Length; v++)
            {
                var w = boneWeights[v];
                _skirtVertexHipsWeight[v] = HipsWeight(w.boneIndex0, w.weight0) + HipsWeight(w.boneIndex1, w.weight1)
                                   + HipsWeight(w.boneIndex2, w.weight2) + HipsWeight(w.boneIndex3, w.weight3);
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
            _pinIndex = new int[_particleCount];
            for (var i = 0; i < _particleCount; i++)
            {
                _pinIndex[i] = -1;
            }

            for (var k = 0; k < _pinParticles.Length; k++)
            {
                _isPinned[_pinParticles[k]] = true;
                _pinIndex[_pinParticles[k]] = k;
            }

            _pinOffsets = new Vector3[_pinParticles.Length];
            var hipsToLocal = _hips.worldToLocalMatrix;
            for (var k = 0; k < _pinParticles.Length; k++)
            {
                // the rig is created at the model's rest pose, at the solver's origin (the sequence
                // renderer loads the fixture at position zero, identity rotation): the rest position is world.
                _pinOffsets[k] = hipsToLocal.MultiplyPoint3x4(_restPosition[_pinParticles[k]]);
            }

            // Hem ring: the lowest 15% of the free particles in rest height. Its lift above the rigid
            // skinned hem and its radial pull toward the hips axis are the rolled-in-hem signature.
            var freeRestHeightMin = float.PositiveInfinity;
            var freeRestHeightMax = float.NegativeInfinity;
            for (var i = 0; i < _particleCount; i++)
            {
                if (_isPinned[i])
                {
                    continue;
                }

                freeRestHeightMin = Mathf.Min(freeRestHeightMin, _restPosition[i].y);
                freeRestHeightMax = Mathf.Max(freeRestHeightMax, _restPosition[i].y);
            }

            _hemRingRestHeightMin = freeRestHeightMin;
            _hemRingRestHeightMax = freeRestHeightMin + 0.15f * (freeRestHeightMax - freeRestHeightMin);
            _freeRestHeightMax = freeRestHeightMax;
            var hemList = new List<int>();
            for (var i = 0; i < _particleCount; i++)
            {
                if (!_isPinned[i] && _restPosition[i].y <= _hemRingRestHeightMax)
                {
                    hemList.Add(i);
                }
            }

            _hemParticles = hemList.ToArray();
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH hem ring: {0} free particles in the lowest 15% of the rest skirt height (rest height {1:0.000}..{2:0.000} m, free range {3:0.000}..{4:0.000} m)",
                _hemParticles.Length,
                _hemRingRestHeightMin,
                _hemRingRestHeightMax,
                freeRestHeightMin,
                freeRestHeightMax));

            // --- limb mesh extents at rest (dominant-weight vertices) and the waistband ring radius ---
            MeasureLimbMeshExtents(instance.Humanoid, _waistbandRingVertex);

            // --- body colliders ---
            var humanoid = instance.Humanoid;
            AddCollider("hips", humanoid.GetBoneTransform(HumanBodyBones.Hips), humanoid.GetBoneTransform(HumanBodyBones.Spine), HipsColliderRadius, 0f);
            AddCollider("leftUpperLeg", humanoid.GetBoneTransform(HumanBodyBones.LeftUpperLeg), humanoid.GetBoneTransform(HumanBodyBones.LeftLowerLeg), UpperLegRadiusM, UpperLegHeadFraction, null, 0f, ThighColliderThicknessM);
            AddCollider("rightUpperLeg", humanoid.GetBoneTransform(HumanBodyBones.RightUpperLeg), humanoid.GetBoneTransform(HumanBodyBones.RightLowerLeg), UpperLegRadiusM, UpperLegHeadFraction, null, 0f, ThighColliderThicknessM);
            AddCollider("leftLowerLeg", humanoid.GetBoneTransform(HumanBodyBones.LeftLowerLeg), humanoid.GetBoneTransform(HumanBodyBones.LeftFoot), LowerLegColliderRadius, 0f, null, 0f, LowerLegColliderThicknessM);
            AddCollider("rightLowerLeg", humanoid.GetBoneTransform(HumanBodyBones.RightLowerLeg), humanoid.GetBoneTransform(HumanBodyBones.RightFoot), LowerLegColliderRadius, 0f, null, 0f, LowerLegColliderThicknessM);
            AddCollider("leftUpperArm", humanoid.GetBoneTransform(HumanBodyBones.LeftUpperArm), humanoid.GetBoneTransform(HumanBodyBones.LeftLowerArm), UpperArmRadiusM, 0f, null, 0f, UpperArmColliderThicknessM);
            AddCollider("rightUpperArm", humanoid.GetBoneTransform(HumanBodyBones.RightUpperArm), humanoid.GetBoneTransform(HumanBodyBones.RightLowerArm), UpperArmRadiusM, 0f, null, 0f, UpperArmColliderThicknessM);
            AddCollider("leftForearm", humanoid.GetBoneTransform(HumanBodyBones.LeftLowerArm), humanoid.GetBoneTransform(HumanBodyBones.LeftHand), ForearmRadiusM, 0f, null, 0f, ForearmColliderThicknessM);
            AddCollider("rightForearm", humanoid.GetBoneTransform(HumanBodyBones.RightLowerArm), humanoid.GetBoneTransform(HumanBodyBones.RightHand), ForearmRadiusM, 0f, null, 0f, ForearmColliderThicknessM);
            AddHandCollider("leftHand", humanoid.GetBoneTransform(HumanBodyBones.LeftHand), humanoid.GetBoneTransform(HumanBodyBones.LeftMiddleProximal), humanoid.GetBoneTransform(HumanBodyBones.LeftLowerArm));
            AddHandCollider("rightHand", humanoid.GetBoneTransform(HumanBodyBones.RightHand), humanoid.GetBoneTransform(HumanBodyBones.RightMiddleProximal), humanoid.GetBoneTransform(HumanBodyBones.RightLowerArm));
            AddTorsoCollider(humanoid);
            ApplyPinCollisionFilter();
            _baseColliderCount = _colliders.Count;
            AddJointProxies(humanoid);
            AddCollisionProfile(humanoid);
            ApplyBodyCollisionMaterial();
            _profileSurfaceByPrimitive = new long[_profileColliders.Count];
            _profileSurfaceMaxByPrimitive = new float[_profileColliders.Count];
            _profilePrevCentre = new Vector3[_profileColliders.Count];
            MeasureProfileCoverage(humanoid);
            _overlapsByCollider = new int[_colliders.Count];
            _armLimbOfCollider = new int[_colliders.Count];
            _syncPrevCentre = new Vector3[_colliders.Count];
            _sweepPrevHead = new Vector3[_colliders.Count];
            _sweepPrevTail = new Vector3[_colliders.Count];
            for (var c = 0; c < _colliders.Count; c++)
            {
                _armLimbOfCollider[c] = Array.IndexOf(ArmLimbNames, _colliders[c].Name);
            }

            MeasureProxyCoverage(humanoid);

            BuildSurfaceSamples();
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH collider thicknesses: {0}",
                ColliderThicknessText()));

            // The two thigh capsules are the lap-contact reference of the drape measurement.
            for (var c = 0; c < _colliders.Count; c++)
            {
                if (_colliders[c].Name == "leftUpperLeg" || _colliders[c].Name == "rightUpperLeg")
                {
                    _lapColliders.Add(c);
                }
            }

            // Prop boxes and the floor: Obi box colliders mirroring the scene's BoxColliders.
            if (obstacles != null)
            {
                for (var o = 0; o < obstacles.Count; o++)
                {
                    AddObstacle(obstacles[o]);
                }
            }

            _propOverlapsByCollider = new long[_obstacles.Count];
            ApplyObstacleCollisionMaterial();

            AddHandProbe("leftHand", humanoid.GetBoneTransform(HumanBodyBones.LeftHand), humanoid.GetBoneTransform(HumanBodyBones.LeftMiddleProximal), humanoid.GetBoneTransform(HumanBodyBones.LeftLowerArm));
            AddHandProbe("rightHand", humanoid.GetBoneTransform(HumanBodyBones.RightHand), humanoid.GetBoneTransform(HumanBodyBones.RightMiddleProximal), humanoid.GetBoneTransform(HumanBodyBones.RightLowerArm));

            // --- the waistband hold: a dynamic pin constraint batch on the Hips bone ---
            // The same ObiPinConstraintsBatch a dynamic ObiParticleAttachment adds (linear
            // compliance > 0, rotational compliance 10000 = off), created directly because the
            // attachment's edit-mode lifecycle is not driven in a batch-mode session. The pin
            // target is an ObiCollider on a transform that follows the Hips bone; the pin job
            // reads its transform from the collider world every substep. The waistband particles
            // keep their inverse mass, so the collision projection (applied after the pin
            // constraint in every substep) can push the ring out of a thigh or a hand, and the
            // pin pulls it back to the hips when the limb moves away.
            ComputeStickRegionColliders();
            ApplyBehaviourMapWeights();
            CreateWaistbandPin();

            _rigidReferenceError = MeasureRigidReference();

            var mappingMax = 0f;
            var mappingMismatch = 0;
            for (var v = 0; v < _skirtVertices.Length; v++)
            {
                var start = _vertexOffset[v];
                var end = _vertexOffset[v + 1];
                var best = float.PositiveInfinity;
                for (var k = start; k < end; k++)
                {
                    var particle = _vertexParticle[k];
                    if (particle < 0 || particle >= _particleCount)
                    {
                        continue;
                    }

                    best = Mathf.Min(best, Vector3.Distance(_skirtVertices[v], _restPosition[particle]));
                }

                if (best > 0.002f)
                {
                    mappingMismatch++;
                }

                mappingMax = Mathf.Max(mappingMax, best);
            }

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH skin map check: {0} vertices, max distance from a vertex to its particle rest position {1:0.0000} m, vertices farther than 2 mm {2}",
                _skirtVertices.Length,
                mappingMax,
                mappingMismatch));

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH rig: {0} vertices, {1} triangles, {2} particles, {10} waistband vertices, {3} pinned particles, {4} colliders, renderer {5}, skin map {6} vertex influences / {7} particle bone influences, bind poses {8}, rigid reference error {9:0.000000} m",
                _skirtVertices.Length,
                _fineTriangles.Length / 3,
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
        public static ISkirtClothRig Create(Vrm10Instance instance, SkinnedMeshRenderer[] renderers, string characterName, IReadOnlyList<ClothObstacle> obstacles)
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

            return new SkirtClothRig(instance, skirt, characterName, obstacles);
        }

        private float HipsWeight(int boneIndex, float weight)
        {
            if (weight <= 0f || boneIndex < 0 || boneIndex >= _skinBones.Length || _skinBones[boneIndex] == null)
            {
                return 0f;
            }

            return _skinBones[boneIndex].name.IndexOf("Hips", StringComparison.OrdinalIgnoreCase) >= 0 ? weight : 0f;
        }

        /// <summary>Hips capsule radius: the sweep override (-vcHipsRadius) when set, else HipsRadiusM.</summary>
        private float HipsColliderRadius => SkirtCloth.HipsRadiusOverride > 0f ? SkirtCloth.HipsRadiusOverride : HipsRadiusM;

        /// <summary>Lower-leg capsule radius: the sweep override (-vcLowerLegRadius) when set, else LowerLegRadiusM.</summary>
        private float LowerLegColliderRadius => SkirtCloth.LowerLegRadiusOverride > 0f ? SkirtCloth.LowerLegRadiusOverride : LowerLegRadiusM;

        /// <summary>Hand capsule extension past its current end: the sweep override (-vcHandCapsuleExtension), metres; 0 keeps the current end.</summary>
        private static float HandCapsuleExtensionM => SkirtCloth.HandCapsuleExtensionM > 0f ? SkirtCloth.HandCapsuleExtensionM : 0f;

        /// <summary>Linear pin compliance: the sweep override (-vcWaistbandPinCompliance) when set, else WaistbandPinCompliance.</summary>
        private static float PinCompliance => float.IsNaN(SkirtCloth.WaistbandPinComplianceOverride) ? WaistbandPinCompliance : SkirtCloth.WaistbandPinComplianceOverride;

        /// <summary>The name of a PinCollisionFilter mode, as the report and the log print it.</summary>
        private static string PinCollisionFilterText(PinCollisionFilter mode)
        {
            switch (mode)
            {
                case PinCollisionFilter.Hips: return "hips";
                case PinCollisionFilter.HipsThighs: return "hips-thighs";
                case PinCollisionFilter.All: return "all";
                default: return "off";
            }
        }

        /// <summary>True when the pin collision filter mode excludes the collider named from contacts with the pinned waistband particles.</summary>
        private static bool PinCollisionFilterApplies(PinCollisionFilter mode, string name)
        {
            if (mode == PinCollisionFilter.Off)
            {
                return false;
            }

            if (mode == PinCollisionFilter.All || name == "hips")
            {
                return true;
            }

            return mode == PinCollisionFilter.HipsThighs && (name == "leftUpperLeg" || name == "rightUpperLeg");
        }

        /// <summary>
        /// T-001284 pin collision filter (-vcPinCollisionFilter): gives the pinned waistband particles
        /// their own Obi collision category and drops that category from the masks of the body
        /// capsules the mode names, so those colliders generate no contacts with the pin ring (the
        /// manual's advice for an attachment inside a collider). Obi tests a category/mask pair per
        /// simplex and per collider: a contact is created only when (simplex category &amp; collider
        /// mask) and (simplex mask &amp; collider category) are both non-zero (BurstColliderWorld).
        /// The cloth's particles are category 1 and its colliders category 0 by default; the pinned
        /// particles move to category 2 (mask 0xffff unchanged) and the named colliders lose bit 2
        /// from their mask (0xffff -> 0xfffb, category 0 unchanged). The measurement is geometric
        /// and still reports the pinned overlaps; what changes is whether the solver creates a
        /// contact for them.
        /// </summary>
        private void ApplyPinCollisionFilter()
        {
            var mode = SkirtCloth.PinCollisionFilterMode;
            if (mode == PinCollisionFilter.Off)
            {
                return;
            }

            var colliderMask = ObiUtils.CollideWithEverything & ~(1 << PinCollisionCategory);
            _pinCollisionCategory = PinCollisionCategory;
            for (var k = 0; k < _pinParticles.Length; k++)
            {
                var solverIndex = _solverIndex[_pinParticles[k]];
                _solver.filters[solverIndex] = ObiUtils.MakeFilter(ObiUtils.CollideWithEverything, PinCollisionCategory);
            }

            var skipped = new List<string>();
            for (var c = 0; c < _colliders.Count; c++)
            {
                var collider = _colliders[c];
                if (!PinCollisionFilterApplies(mode, collider.Name))
                {
                    continue;
                }

                collider.Collider.Filter = ObiUtils.MakeFilter(colliderMask, 0);
                skipped.Add(collider.Name);
            }

            _pinnedCollisionsSkipped = skipped.Count > 0 ? string.Join(", ", skipped) : "none";
            _pinCollisionMask = string.Format(
                CultureInfo.InvariantCulture,
                "pinned particles: category {0} (bit {1}), mask 0x{2:x4}; skipped colliders: mask 0x{3:x4}, category {4} (bit {5})",
                PinCollisionCategory,
                PinCollisionCategory,
                ObiUtils.CollideWithEverything,
                colliderMask,
                0,
                0);
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH pin collision filter: {0}; {1} pinned particles moved to collision category {2}; pinned collisions skipped against {3} ({4} colliders); {5}",
                PinCollisionFilterText(mode),
                _pinParticles.Length,
                PinCollisionCategory,
                _pinnedCollisionsSkipped,
                skipped.Count,
                _pinCollisionMask));
        }

        /// <summary>Torso capsule radius: the sweep override (-vcTorsoProxy) when set, else the compiled-in default (0 when off).</summary>
        private float TorsoColliderRadius => float.IsNaN(SkirtCloth.TorsoProxyRadius) ? (ProxyTorso ? TorsoRadiusM : 0f) : SkirtCloth.TorsoProxyRadius;

        /// <summary>The report suffix for the torso capsule when it is active.</summary>
        private string TorsoColliderText()
        {
            var radius = TorsoColliderRadius;
            return radius > 0f
                ? string.Format(CultureInfo.InvariantCulture, ", torso {0:0.000} (Spine -> Chest, thickness {1:0.000})", radius, ColliderThicknessM)
                : string.Empty;
        }

        /// <summary>Adds the T-001283 torso capsule: Spine -> Chest at the configured radius, when active.</summary>
        private void AddTorsoCollider(Humanoid humanoid)
        {
            var radius = TorsoColliderRadius;
            if (radius <= 0f)
            {
                return;
            }

            var spine = humanoid.GetBoneTransform(HumanBodyBones.Spine);
            var chest = humanoid.GetBoneTransform(HumanBodyBones.Chest);
            if (chest == null)
            {
                chest = humanoid.GetBoneTransform(HumanBodyBones.UpperChest);
            }

            if (spine == null || chest == null)
            {
                Console.WriteLine("SKIRT-CLOTH collider torso skipped: the humanoid spine/chest bones were not found");
                return;
            }

            AddCollider("torso", spine, chest, radius, 0f);
        }

        private static Transform ProfileBone(Humanoid humanoid, string key)
        {
            if (humanoid == null || !CollisionProfileUnity.TryBone(key, out var bone))
            {
                return null;
            }

            return humanoid.GetBoneTransform(bone);
        }

        private void MeasureProfileCoverage(Humanoid humanoid)
        {
            _profileCoverageVertices = 0;
            _profileCoverageInsideRadius = 0;
            _profileCoverageInsideEffective = 0;
            _profileCoverageByPrimitive = string.Empty;
            _profileCoverageByRegion = string.Empty;
            if (_profileColliders.Count == 0 || _restWorldVertices == null || _restDominantBone == null || humanoid == null)
            {
                return;
            }

            var insideRadius = new int[_profileColliders.Count];
            var insideEffective = new int[_profileColliders.Count];
            var regionTransforms = new Dictionary<Transform, string>();
            void AddRegion(string region, params HumanBodyBones[] bones)
            {
                foreach (var bone in bones)
                {
                    var transform = humanoid.GetBoneTransform(bone);
                    if (transform != null)
                    {
                        regionTransforms[transform] = region;
                    }
                }
            }

            AddRegion("pelvis", HumanBodyBones.Hips);
            AddRegion("torso", HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest);
            AddRegion("upperArm", HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm);
            AddRegion("lowerArm", HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm);
            AddRegion("upperLeg", HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg);
            AddRegion("lowerLeg", HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg);
            var regions = new Dictionary<string, long[]>();
            for (var v = 0; v < _restWorldVertices.Length; v++)
            {
                var world = _restWorldVertices[v];
                var anyRadius = false;
                var anyEffective = false;
                for (var i = 0; i < _profileColliders.Count; i++)
                {
                    var primitive = _profileColliders[i];
                    if (!primitive.Valid) continue;
                    var dRadius = ProfileSignedDistance(primitive, world, false);
                    var dEffective = ProfileSignedDistance(primitive, world, true);
                    if (dRadius <= 0f)
                    {
                        anyRadius = true;
                        insideRadius[i]++;
                    }

                    if (dEffective <= 0f)
                    {
                        anyEffective = true;
                        insideEffective[i]++;
                    }
                }

                _profileCoverageVertices++;
                if (anyRadius) _profileCoverageInsideRadius++;
                if (anyEffective) _profileCoverageInsideEffective++;
                var dominant = _restDominantBone[v];
                if (dominant >= 0 && dominant < _skinBones.Length && _skinBones[dominant] != null
                    && regionTransforms.TryGetValue(_skinBones[dominant], out var region))
                {
                    if (!regions.TryGetValue(region, out var counts))
                    {
                        counts = new long[3];
                        regions[region] = counts;
                    }

                    counts[0]++;
                    if (anyRadius) counts[1]++;
                    if (anyEffective) counts[2]++;
                }
            }

            var primitiveParts = new List<string>();
            for (var i = 0; i < _profileColliders.Count; i++)
            {
                primitiveParts.Add(_profileColliders[i].Id + " " + insideRadius[i] + "/" + insideEffective[i]);
            }

            _profileCoverageByPrimitive = string.Join(", ", primitiveParts);
            var regionParts = new List<string>();
            foreach (var pair in regions)
            {
                regionParts.Add(pair.Key + " " + pair.Value[1] + " radius / " + pair.Value[2] + " effective of " + pair.Value[0]);
            }

            _profileCoverageByRegion = string.Join(", ", regionParts);
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH collision profile coverage: {0} body vertices at rest, {1} inside the profile geometric surface, {2} inside the effective surface; by region: {3}; by primitive: {4}",
                _profileCoverageVertices,
                _profileCoverageInsideRadius,
                _profileCoverageInsideEffective,
                _profileCoverageByRegion,
                _profileCoverageByPrimitive));
        }

        private void MeasureProfileBaseOverlap(int frame)
        {
            if (_profileColliders.Count == 0)
            {
                return;
            }

            _profileFrameBaseOverlap = false;
            for (var i = 0; i < _profileColliders.Count; i++)
            {
                var p = _profileColliders[i];
                if (!p.Valid) continue;
                for (var c = 0; c < _colliders.Count; c++)
                {
                    var baseCollider = _colliders[c];
                    if (baseCollider.Length < 1e-5f) continue;
                    float gap;
                    if (p.Kind == "capsule")
                    {
                        var axis = SegmentSegmentDistance(p.HeadWorld, p.TailWorld, baseCollider.HeadWorld, baseCollider.TailWorld);
                        gap = axis - (p.Radius + p.Thickness) - (baseCollider.Radius + baseCollider.Thickness);
                    }
                    else
                    {
                        var best = float.PositiveInfinity;
                        const int samples = 16;
                        for (var s = 0; s <= samples; s++)
                        {
                            var point = Vector3.Lerp(baseCollider.HeadWorld, baseCollider.TailWorld, (float)s / samples);
                            var d = ProfileSignedDistance(p, point, true);
                            if (d < best) best = d;
                        }

                        gap = best - (baseCollider.Radius + baseCollider.Thickness);
                    }

                    if (gap < _profileBaseMinGap)
                    {
                        _profileBaseMinGap = gap;
                        _profileBaseMinGapFrame = frame;
                        _profileBaseMinGapPair = p.Id + "/" + baseCollider.Name;
                    }

                    if (gap < 0f)
                    {
                        _profileFrameBaseOverlap = true;
                    }
                }
            }

            if (_profileFrameBaseOverlap)
            {
                _profileBaseOverlapFrames++;
            }
        }

        private void AddCollisionProfile(Humanoid humanoid)
        {
            _collisionProfile = null;
            _collisionProfileError = string.Empty;
            var path = SkirtCloth.CollisionProfilePath;
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            _collisionProfile = CollisionProfileUnity.Load(path, out _collisionProfileError);
            if (_collisionProfile == null)
            {
                Console.WriteLine("SKIRT-CLOTH collision profile: " + _collisionProfileError);
                return;
            }

            var selection = SkirtCloth.CollisionProfileSelection;
            var geometry = new List<string>();
            var loaded = _collisionProfile.primitives != null ? _collisionProfile.primitives.Length : 0;
            if (_collisionProfile.primitives != null)
            {
                foreach (var primitive in _collisionProfile.primitives)
                {
                    if (!CollisionProfileUnity.IsSelected(primitive, selection))
                    {
                        continue;
                    }

                    if (primitive.kind != "capsule" && primitive.kind != "box")
                    {
                        Console.WriteLine("SKIRT-CLOTH collision profile: primitive " + primitive.id + " skipped: kind '" + primitive.kind + "' is not supported by the local Obi adapter (" + CollisionProfileUnity.SupportedKinds + ")");
                        continue;
                    }

                    var bone = ProfileBone(humanoid, primitive.bone);
                    if (bone == null)
                    {
                        Console.WriteLine("SKIRT-CLOTH collision profile: primitive " + primitive.id + " skipped: bone '" + primitive.bone + "' was not found");
                        continue;
                    }

                    var go = new GameObject("SkirtProfileCollider_" + primitive.id);
                    go.transform.SetParent(_solverGo.transform, false);
                    var profile = new ProfileCollider
                    {
                        Id = primitive.id,
                        Region = primitive.region,
                        Kind = primitive.kind,
                        BoneKey = primitive.bone,
                        Bone = bone,
                        Data = primitive,
                        Thickness = primitive.thickness,
                        Object = go,
                        Valid = true,
                    };
                    if (primitive.kind == "capsule")
                    {
                        if (!CollisionProfileUnity.GetCapsuleLocal(primitive, out profile.LocalHead, out profile.LocalTail, out profile.Radius, out _))
                        {
                            UnityEngine.Object.DestroyImmediate(go);
                            continue;
                        }

                        profile.Capsule = go.AddComponent<CapsuleCollider>();
                        profile.Capsule.direction = 1;
                        profile.Capsule.radius = profile.Radius;
                        profile.Capsule.height = 2f * profile.Radius;
                        profile.Capsule.isTrigger = false;
                    }
                    else
                    {
                        if (!CollisionProfileUnity.GetBoxLocal(primitive, out profile.LocalCenter, out profile.LocalRotation, out profile.LocalHalfExtents, out _))
                        {
                            UnityEngine.Object.DestroyImmediate(go);
                            continue;
                        }

                        profile.Box = go.AddComponent<BoxCollider>();
                        profile.Box.center = Vector3.zero;
                        profile.Box.size = profile.LocalHalfExtents * 2f;
                        profile.Box.isTrigger = false;
                    }

                    profile.Collider = go.AddComponent<ObiCollider>();
                    if (profile.Thickness > 0f)
                    {
                        profile.Collider.Thickness = profile.Thickness;
                    }

                    var handle = profile.Collider.Handle;
                    profile.Collider.ForceUpdate();
                    _profileColliders.Add(profile);
                    geometry.Add(CollisionProfileUnity.PrimitiveText(primitive));
                }
            }

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH collision profile: {0} ({1}), schema {2}, {3} loaded, {4} enabled by '{5}': {6}",
                path,
                _collisionProfile.character != null ? _collisionProfile.character.fixture : "unknown",
                _collisionProfile.schema,
                loaded,
                _profileColliders.Count,
                selection,
                geometry.Count > 0 ? string.Join("; ", geometry) : "none"));
        }

        private void UpdateProfileColliders()
        {
            for (var i = 0; i < _profileColliders.Count; i++)
            {
                var p = _profileColliders[i];
                if (!p.Valid || p.Object == null || p.Bone == null)
                {
                    continue;
                }

                if (p.Kind == "capsule")
                {
                    var head = p.Bone.TransformPoint(p.LocalHead);
                    var tail = p.Bone.TransformPoint(p.LocalTail);
                    p.HeadWorld = head;
                    p.TailWorld = tail;
                    p.CenterWorld = (head + tail) * 0.5f;
                    var direction = tail - head;
                    var length = direction.magnitude;
                    if (p.Capsule != null)
                    {
                        p.Capsule.height = length + 2f * p.Radius;
                    }

                    p.Object.transform.SetPositionAndRotation(p.CenterWorld, length > 1e-5f ? Quaternion.FromToRotation(Vector3.up, direction / length) : Quaternion.identity);
                }
                else
                {
                    p.CenterWorld = p.Bone.TransformPoint(p.LocalCenter);
                    var rotation = p.Bone.rotation * p.LocalRotation;
                    p.HeadWorld = p.CenterWorld;
                    p.TailWorld = p.CenterWorld;
                    if (p.Box != null)
                    {
                        p.Box.size = p.LocalHalfExtents * 2f;
                    }

                    p.Object.transform.SetPositionAndRotation(p.CenterWorld, rotation);
                }
            }
        }

        private static float BoxSignedDistanceLocal(Vector3 point, Vector3 halfExtents)
        {
            var qx = Mathf.Abs(point.x) - halfExtents.x;
            var qy = Mathf.Abs(point.y) - halfExtents.y;
            var qz = Mathf.Abs(point.z) - halfExtents.z;
            var outside = new Vector3(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f), Mathf.Max(qz, 0f)).magnitude;
            var inside = Mathf.Min(Mathf.Max(qx, Mathf.Max(qy, qz)), 0f);
            return outside + inside;
        }

        private float ProfileSignedDistance(ProfileCollider p, Vector3 worldPoint, bool effective)
        {
            if (p.Bone == null)
            {
                return float.PositiveInfinity;
            }

            var local = p.Bone.InverseTransformPoint(worldPoint);
            var thickness = effective ? p.Thickness : 0f;
            if (p.Kind == "capsule")
            {
                return CollisionProfileUnity.PointSegmentDistance(local, p.LocalHead, p.LocalTail) - (p.Radius + thickness);
            }

            if (p.Kind == "box")
            {
                var boxLocal = Quaternion.Inverse(p.LocalRotation) * (local - p.LocalCenter);
                return BoxSignedDistanceLocal(boxLocal, p.LocalHalfExtents) - thickness;
            }

            return float.PositiveInfinity;
        }

        /// <summary>Cloth friction material (T-001332 sweep): an ObiCollisionMaterial with the swept static/dynamic friction and adhesion put on the cloth actor, so every cloth contact uses it (the colliders carry no material of their own). Does nothing when the sweep sets none of the friction options.</summary>
        private void ApplyClothCollisionMaterial()
        {
            var staticFriction = ClothStaticFrictionValue;
            var dynamicFriction = ClothDynamicFrictionValue;
            if (float.IsNaN(staticFriction) && float.IsNaN(dynamicFriction) && SkirtCloth.ClothStickiness <= 0f && SkirtCloth.ClothStickDistance <= 0f)
            {
                return;
            }

            var material = ScriptableObject.CreateInstance<ObiCollisionMaterial>();
            material.name = "SkirtClothFriction";
            material.staticFriction = float.IsNaN(staticFriction) ? 0f : staticFriction;
            material.dynamicFriction = float.IsNaN(dynamicFriction) ? 0f : dynamicFriction;
            material.stickiness = SkirtCloth.ClothStickiness;
            material.stickDistance = SkirtCloth.ClothStickDistance;
            material.UpdateMaterial();
            _clothMaterial = material;
            _cloth.collisionMaterial = material;
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH cloth collision material: static friction {0:0.###}, dynamic friction {1:0.###}, stickiness {2:0.###} over {3:0.###} m",
                material.staticFriction,
                material.dynamicFriction,
                material.stickiness,
                material.stickDistance));
        }

        /// <summary>Body capsule friction material (T-001332 sweep): the same material put on every body collider (the cloth and the floor obstacle keep their zero-friction default), so a cloth-body contact combines to this material and a cloth-floor contact stays frictionless. Does nothing when -vcBodyFriction is not given.</summary>
        private void ApplyBodyCollisionMaterial()
        {
            if (float.IsNaN(SkirtCloth.BodyFrictionOverride))
            {
                return;
            }

            var material = ScriptableObject.CreateInstance<ObiCollisionMaterial>();
            material.name = "SkirtBodyFriction";
            material.staticFriction = SkirtCloth.BodyFrictionOverride;
            material.dynamicFriction = SkirtCloth.BodyFrictionOverride;
            material.UpdateMaterial();
            _bodyMaterial = material;
            for (var i = 0; i < _colliders.Count; i++)
            {
                _colliders[i].Collider.CollisionMaterial = material;
            }

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH body collision material: static/dynamic friction {0:0.###} on {1} colliders",
                SkirtCloth.BodyFrictionOverride,
                _colliders.Count));
        }

        /// <summary>Obstacle friction material (T-001333, experiment B): an ObiCollisionMaterial with the -vcObstacleFriction value put on the floor and prop obstacle colliders only, so cloth-floor contacts can be measured apart from cloth-body contacts. Does nothing when -vcObstacleFriction is not given.</summary>
        private void ApplyObstacleCollisionMaterial()
        {
            if (float.IsNaN(SkirtCloth.ObstacleFrictionOverride))
            {
                return;
            }

            var material = ScriptableObject.CreateInstance<ObiCollisionMaterial>();
            material.name = "SkirtObstacleFriction";
            material.staticFriction = SkirtCloth.ObstacleFrictionOverride;
            material.dynamicFriction = SkirtCloth.ObstacleFrictionOverride;
            material.UpdateMaterial();
            _obstacleMaterial = material;
            for (var o = 0; o < _obstacles.Count; o++)
            {
                if (_obstacles[o].Collider != null)
                {
                    _obstacles[o].Collider.CollisionMaterial = material;
                }
            }

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH obstacle collision material: static/dynamic friction {0:0.###} on {1} obstacle colliders",
                SkirtCloth.ObstacleFrictionOverride,
                _obstacles.Count));
        }

        /// <summary>Collects the collider indices of the four limb capsules of the sticking region: the two upper-leg (thigh) and the two lower-leg (knee collar) capsules.</summary>
        private void ComputeStickRegionColliders()
        {
            _stickRegionColliders.Clear();
            for (var c = 0; c < _colliders.Count; c++)
            {
                var name = _colliders[c].Name;
                if (name == "leftUpperLeg" || name == "rightUpperLeg" || name == "leftLowerLeg" || name == "rightLowerLeg")
                {
                    _stickRegionColliders.Add(c);
                }
            }
        }

        private static float SmoothStep01(float value)
        {
            var t = Mathf.Clamp01(value);
            return t * t * (3f - 2f * t);
        }

        /// <summary>Applies the garment behaviour map weights (T-001333, experiment A): for every particle the rest-height fraction h (0 hem, 1 skirt top) gives a leash weight w (1 in the leashed hip / upper-thigh band, ramping to 0 in the free lower skirt / hem) and a pin weight (1 at the waistband ring, ramping down over the soft-pin band below it). The constraint semantics are per constraint: skin leash radius and compliance from w (the waistband ring is excluded from the leash because the pin holds it), pin linear compliance from the pin weight (PinCompliance / weight^2, with a soft-pin constraint for every particle above the minimum weight), distance compression slack from w (leashed edges hold their rest length, free edges keep the baseline slack) and bending compliance / max bending from w (leashed stiffer, free baseline). The skin batch is updated here; the distance and bending values are written to the solver's merged batches after the first solver step (ApplyBehaviourMapToSolverBatches), because the solver's merge re-creates those two groups from the actor-wide properties.</summary>
        private void ApplyBehaviourMapWeights()
        {
            var mode = SkirtCloth.BehaviourMapMode;
            if (string.IsNullOrEmpty(mode) || string.Equals(mode, "off", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var minY = _hemRingRestHeightMin;
            var maxY = _freeRestHeightMax;
            if (float.IsNaN(maxY) || maxY - minY < 1e-4f)
            {
                Console.WriteLine("SKIRT-CLOTH behaviour map skipped: the skirt rest height range is empty");
                return;
            }

            var step = string.Equals(mode, "step", StringComparison.OrdinalIgnoreCase);
            _behaviourWeight = new float[_particleCount];
            _behaviourPinWeight = new float[_particleCount];
            _behaviourWeightSum = 0.0;
            _behaviourLeashedCount = 0;
            _behaviourRampCount = 0;
            _behaviourFreeCount = 0;
            for (var i = 0; i < _particleCount; i++)
            {
                var h = Mathf.Clamp01((_restPosition[i].y - minY) / (maxY - minY));
                var w = step
                    ? (h >= BehaviourLeashMidValue ? 1f : 0f)
                    : SmoothStep01((h - BehaviourLeashBottomValue) / (BehaviourLeashTopValue - BehaviourLeashBottomValue));
                _behaviourWeight[i] = w;
                _behaviourWeightSum += w;
                if (w >= 0.999f)
                {
                    _behaviourLeashedCount++;
                }
                else if (w <= 0.001f)
                {
                    _behaviourFreeCount++;
                }
                else
                {
                    _behaviourRampCount++;
                }

                float pinWeight;
                if (_isPinned[i])
                {
                    pinWeight = 1f;
                }
                else if (BehaviourPinBottomValue >= 1f)
                {
                    pinWeight = 0f;
                }
                else if (step)
                {
                    pinWeight = h >= BehaviourPinMidValue ? 1f : 0f;
                }
                else
                {
                    pinWeight = SmoothStep01((h - BehaviourPinBottomValue) / (1f - BehaviourPinBottomValue));
                }

                _behaviourPinWeight[i] = pinWeight;
            }

            _behaviourMeanWeight = (float)(_behaviourWeightSum / Math.Max(1, _particleCount));

            var freeRadius = SkinRadiusValue;
            var leashCompliance = BehaviourLeashComplianceValue;
            var leashRadius = BehaviourLeashRadiusValue;
            var freeCompliance = float.IsNaN(SkirtCloth.SkinComplianceOverride) ? SkinCompliance : Mathf.Max(SkirtCloth.SkinComplianceOverride, leashCompliance);
            _behaviourSkinRadiusMin = float.PositiveInfinity;
            _behaviourSkinRadiusMax = 0f;
            _behaviourSkinComplianceMin = float.PositiveInfinity;
            _behaviourSkinComplianceMax = 0f;
            if (_skinBatch != null)
            {
                for (var i = 0; i < _skinBatch.activeConstraintCount; i++)
                {
                    var particle = _skinBatch.particleIndices[i];
                    if (particle < 0 || particle >= _particleCount)
                    {
                        continue;
                    }

                    var wSkin = _isPinned[particle] ? 0f : _behaviourWeight[particle];
                    var radius = Mathf.Lerp(freeRadius, leashRadius, wSkin);
                    var compliance = leashCompliance > 0f && freeCompliance > 0f
                        ? freeCompliance * Mathf.Pow(leashCompliance / freeCompliance, wSkin)
                        : Mathf.Lerp(freeCompliance, leashCompliance, wSkin);
                    _skinBatch.skinRadiiBackstop[i * 3] = radius;
                    _skinBatch.skinRadiiBackstop[i * 3 + 1] = SkinBackstopRadiusM;
                    _skinBatch.skinRadiiBackstop[i * 3 + 2] = 0f;
                    _skinBatch.skinCompliance[i] = compliance;
                    _behaviourSkinRadiusMin = Mathf.Min(_behaviourSkinRadiusMin, radius);
                    _behaviourSkinRadiusMax = Mathf.Max(_behaviourSkinRadiusMax, radius);
                    _behaviourSkinComplianceMin = Mathf.Min(_behaviourSkinComplianceMin, compliance);
                    _behaviourSkinComplianceMax = Mathf.Max(_behaviourSkinComplianceMax, compliance);
                }

                if (float.IsInfinity(_behaviourSkinRadiusMin))
                {
                    _behaviourSkinRadiusMin = freeRadius;
                    _behaviourSkinRadiusMax = freeRadius;
                    _behaviourSkinComplianceMin = freeCompliance;
                    _behaviourSkinComplianceMax = freeCompliance;
                }

                _cloth.SetConstraintsDirty(Oni.ConstraintType.Skin);
            }

            var pinParticles = new List<int>();
            var pinCompliance = new List<float>();
            _behaviourPinComplianceMin = float.PositiveInfinity;
            _behaviourPinComplianceMax = 0f;
            for (var i = 0; i < _particleCount; i++)
            {
                if (_isPinned[i] || _behaviourPinWeight[i] < BehaviourPinMinWeight)
                {
                    continue;
                }

                var compliance = PinCompliance / Mathf.Max(_behaviourPinWeight[i] * _behaviourPinWeight[i], 1e-4f);
                pinParticles.Add(i);
                pinCompliance.Add(compliance);
                _behaviourPinComplianceMin = Mathf.Min(_behaviourPinComplianceMin, compliance);
                _behaviourPinComplianceMax = Mathf.Max(_behaviourPinComplianceMax, compliance);
            }

            _behaviourPinParticles = pinParticles.ToArray();
            _behaviourPinCompliance = pinCompliance.ToArray();
            _behaviourPinOffsets = new Vector3[_behaviourPinParticles.Length];
            if (float.IsInfinity(_behaviourPinComplianceMin))
            {
                _behaviourPinComplianceMin = PinCompliance;
                _behaviourPinComplianceMax = PinCompliance;
            }
            else
            {
                _behaviourPinComplianceMin = Mathf.Min(_behaviourPinComplianceMin, PinCompliance);
                _behaviourPinComplianceMax = Mathf.Max(_behaviourPinComplianceMax, PinCompliance);
            }

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH behaviour map: mode {0}, rest height {1:0.000}..{2:0.000} m, leash band {3:0.00}..{4:0.00} (step {5:0.00}), pin band above {6:0.00}; particles leashed/ramp/free {7}/{8}/{9}, mean weight {10:0.000}; soft pins {11} (compliance {12:0.00}..{13:0.00}); skin radius {14:0.000}..{15:0.000} m, skin compliance {16:0.000000}..{17:0.000000}",
                mode,
                minY,
                maxY,
                BehaviourLeashBottomValue,
                BehaviourLeashTopValue,
                BehaviourLeashMidValue,
                BehaviourPinBottomValue,
                _behaviourLeashedCount,
                _behaviourRampCount,
                _behaviourFreeCount,
                _behaviourMeanWeight,
                _behaviourPinParticles.Length,
                _behaviourPinComplianceMin,
                _behaviourPinComplianceMax,
                _behaviourSkinRadiusMin,
                _behaviourSkinRadiusMax,
                _behaviourSkinComplianceMin,
                _behaviourSkinComplianceMax));
        }

        /// <summary>Writes the behaviour map's per-constraint distance and bending values into the solver's merged batches (T-001333, experiment A). The solver's merge rebuilds those two groups from the actor-wide stretch / compression / bending properties and ignores the blueprint's per-constraint values, so the per-edge and per-triple weights are written to the solver-level batches after the first solver step; they persist as long as the distance or bending group is not marked dirty again. Distance: compression slack = (1 - mean weight of the edge's two particles) x rest length x maxCompression (leashed edges hold their rest length, free edges keep the baseline slack); stretch compliance stays 0. Bending: compliance and max bending interpolate from the baseline at weight 0 to the stiffer leashed values at weight 1.</summary>
        private void ApplyBehaviourMapToSolverBatches()
        {
            var mode = SkirtCloth.BehaviourMapMode;
            if (string.IsNullOrEmpty(mode) || string.Equals(mode, "off", StringComparison.OrdinalIgnoreCase) || _behaviourWeight == null)
            {
                return;
            }

            var distanceData = _solver.GetConstraintsByType(Oni.ConstraintType.Distance) as ObiConstraints<ObiDistanceConstraintsBatch>;
            if (distanceData != null)
            {
                _behaviourDistanceSlackMin = float.PositiveInfinity;
                _behaviourDistanceSlackMax = 0f;
                for (var b = 0; b < distanceData.batchCount; b++)
                {
                    var batch = distanceData.batches[b];
                    if (batch == null)
                    {
                        continue;
                    }

                    var n = batch.activeConstraintCount;
                    for (var i = 0; i < n; i++)
                    {
                        var s1 = batch.particleIndices[i * 2];
                        var s2 = batch.particleIndices[i * 2 + 1];
                        var p1 = s1 >= 0 && s1 < _solverToLocal.Length ? _solverToLocal[s1] : -1;
                        var p2 = s2 >= 0 && s2 < _solverToLocal.Length ? _solverToLocal[s2] : -1;
                        if (p1 < 0 || p2 < 0)
                        {
                            continue;
                        }

                        var wd = 0.5f * (_behaviourWeight[p1] + _behaviourWeight[p2]);
                        var slack = (1f - wd * (1f - BehaviourDistanceMinSlackValue)) * batch.restLengths[i] * _maxCompressionValue;
                        batch.stiffnesses[i] = new Vector2(StretchCompliance, slack);
                        _behaviourDistanceSlackMin = Mathf.Min(_behaviourDistanceSlackMin, slack);
                        _behaviourDistanceSlackMax = Mathf.Max(_behaviourDistanceSlackMax, slack);
                    }
                }

                if (float.IsInfinity(_behaviourDistanceSlackMin))
                {
                    _behaviourDistanceSlackMin = 0f;
                }
            }

            var bendData = _solver.GetConstraintsByType(Oni.ConstraintType.Bending) as ObiConstraints<ObiBendConstraintsBatch>;
            if (bendData != null)
            {
                _behaviourBendComplianceMin = float.PositiveInfinity;
                _behaviourBendComplianceMax = 0f;
                _behaviourBendMaxBendingMin = float.PositiveInfinity;
                _behaviourBendMaxBendingMax = 0f;
                for (var b = 0; b < bendData.batchCount; b++)
                {
                    var batch = bendData.batches[b];
                    if (batch == null)
                    {
                        continue;
                    }

                    var n = batch.activeConstraintCount;
                    for (var i = 0; i < n; i++)
                    {
                        var p1 = _solverToLocal[batch.particleIndices[i * 3]];
                        var p2 = _solverToLocal[batch.particleIndices[i * 3 + 1]];
                        var p3 = _solverToLocal[batch.particleIndices[i * 3 + 2]];
                        var wb = (_behaviourWeight[p1] + _behaviourWeight[p2] + _behaviourWeight[p3]) / 3f;
                        var compliance = Mathf.Lerp(BendComplianceValue, BehaviourLeashBendComplianceValue, wb);
                        var maxBending = Mathf.Lerp(MaxBendingValue, BehaviourLeashMaxBendingValue, wb);
                        batch.bendingStiffnesses[i] = new Vector2(maxBending, compliance);
                        _behaviourBendComplianceMin = Mathf.Min(_behaviourBendComplianceMin, compliance);
                        _behaviourBendComplianceMax = Mathf.Max(_behaviourBendComplianceMax, compliance);
                        _behaviourBendMaxBendingMin = Mathf.Min(_behaviourBendMaxBendingMin, maxBending);
                        _behaviourBendMaxBendingMax = Mathf.Max(_behaviourBendMaxBendingMax, maxBending);
                    }
                }

                if (float.IsInfinity(_behaviourBendComplianceMin))
                {
                    _behaviourBendComplianceMin = 0f;
                    _behaviourBendMaxBendingMin = 0f;
                }
            }

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH behaviour map solver batches: distance slack {0:0.0000}..{1:0.0000} m, bend compliance {2:0.00000}..{3:0.00000}, max bending {4:0.0000}..{5:0.0000}; per-constraint distance/bending weights written to the solver's merged batches after the first step",
                _behaviourDistanceSlackMin,
                _behaviourDistanceSlackMax,
                _behaviourBendComplianceMin,
                _behaviourBendComplianceMax,
                _behaviourBendMaxBendingMin,
                _behaviourBendMaxBendingMax));
        }

        /// <summary>Current world position of a cloth particle (solver space equals world: the solver transform is the identity).</summary>
        private Vector3 SolverPosition(int particle)
        {
            var p = _solver.positions[_solverIndex[particle]];
            return new Vector3(p.x, p.y, p.z);
        }

        /// <summary>Axis parameter, radial up component and collision clearance of a point against a body capsule (clearance = distance to the axis minus capsule radius minus particle radius); returns true when the point is inside the capsule's sticky axial band (thigh band for the upper-leg capsules, knee collar band for the lower-leg capsules).</summary>
        private static bool StickRegionGeometry(BodyCollider collider, string name, Vector3 point, float particleRadius, out float t, out float topFacing, out float clearance)
        {
            t = 0f;
            topFacing = 0f;
            clearance = float.PositiveInfinity;
            var axis = collider.TailWorld - collider.HeadWorld;
            var length = axis.magnitude;
            if (length < 1e-5f)
            {
                return false;
            }

            var dir = axis / length;
            var along = Vector3.Dot(point - collider.HeadWorld, dir);
            t = along / length;
            var nearest = collider.HeadWorld + dir * Mathf.Clamp(along, 0f, length);
            var radial = point - nearest;
            var distance = radial.magnitude;
            clearance = distance - (collider.Radius + particleRadius);
            topFacing = distance > 1e-5f ? radial.y / distance : 0f;
            var isThigh = name == "leftUpperLeg" || name == "rightUpperLeg";
            return isThigh
                ? t >= StickThighTMin && t <= StickThighTMax
                : t >= StickKneeTMin && t <= StickKneeTMax;
        }

        /// <summary>Region-limited sticking constraint update (T-001333, experiment C): activates a positional pin on every free particle that comes within the 1 cm contact band of the top-facing thigh or knee collar region of the limb capsules (offset recorded in the capsule transform's own frame, so the point follows the limb), and releases a stuck particle when it is pulled more than StickReleaseM from its recorded target or (with -vcStickMaxFrames > 0) held longer than that many frames. Runs before the frame's solver step, after the colliders moved to this frame's bones; activation reads the previous step's positions and release reads the current position against the current collider transform.</summary>
        private void UpdateRegionSticking(int frame)
        {
            if (!SkirtCloth.RegionSticking)
            {
                _stickActiveByFrame.Add(0);
                return;
            }

            var dirty = false;
            for (var k = _stuck.Count - 1; k >= 0; k--)
            {
                var s = _stuck[k];
                var collider = _colliders[s.Collider];
                var target = collider.Object.transform.TransformPoint(s.LocalOffset);
                var error = Vector3.Distance(SolverPosition(s.Particle), target);
                var release = false;
                if (error > SkirtCloth.StickReleaseM)
                {
                    release = true;
                    _stickReleasesByError++;
                }
                else if (SkirtCloth.StickMaxFrames > 0 && frame - s.StartFrame >= SkirtCloth.StickMaxFrames)
                {
                    release = true;
                    _stickReleasesByAge++;
                }
                else
                {
                    // The sticky region is the top-facing band of the limb capsule: when the limb
                    // rotates so the held point no longer faces up (standing up, lying), or leaves
                    // the axial band, the sticking constraint releases (T-001333: without this
                    // rule a held particle was carried through the whole clip, mean hold 54 and
                    // max 316 frames).
                    var inBand = StickRegionGeometry(collider, collider.Name, SolverPosition(s.Particle), _particleRadius[s.Particle], out _, out var heldTopFacing, out _);
                    if (!inBand || heldTopFacing < StickTopFacing)
                    {
                        release = true;
                        _stickReleasesByRegion++;
                    }
                }

                if (release)
                {
                    _isStuck[s.Particle] = false;
                    _stuck.RemoveAt(k);
                    var held = frame - s.StartFrame;
                    _stickHoldSum += held;
                    _stickHoldCount++;
                    if (held > _stickMaxHoldFrames)
                    {
                        _stickMaxHoldFrames = held;
                    }

                    dirty = true;
                }
            }

            for (var i = 0; i < _particleCount; i++)
            {
                if (_isPinned[i] || _isStuck[i])
                {
                    continue;
                }

                var point = SolverPosition(i);
                var bestCollider = -1;
                var bestClearance = float.PositiveInfinity;
                for (var r = 0; r < _stickRegionColliders.Count; r++)
                {
                    var c = _stickRegionColliders[r];
                    var collider = _colliders[c];
                    if (collider.Length < 1e-5f)
                    {
                        continue;
                    }

                    if (!StickRegionGeometry(collider, collider.Name, point, _particleRadius[i], out _, out var topFacing, out var clearance))
                    {
                        continue;
                    }

                    if (topFacing < StickTopFacing || clearance > StickActivationBandM)
                    {
                        continue;
                    }

                    if (clearance < bestClearance)
                    {
                        bestClearance = clearance;
                        bestCollider = c;
                    }
                }

                if (bestCollider < 0)
                {
                    continue;
                }

                var targetCollider = _colliders[bestCollider];
                var localOffset = targetCollider.Object.transform.InverseTransformPoint(point);
                _stuck.Add(new StuckParticle
                {
                    Particle = i,
                    Collider = bestCollider,
                    LocalOffset = localOffset,
                    StartFrame = frame,
                });
                _isStuck[i] = true;
                _stickActivations++;
                dirty = true;
            }

            if (_stuck.Count > _stickMaxActive)
            {
                _stickMaxActive = _stuck.Count;
            }

            _stickActiveByFrame.Add(_stuck.Count);
            if (dirty)
            {
                RebuildStickBatch();
            }
        }

        /// <summary>Rebuilds the sticking pin batch from the active set and marks the pin constraints dirty (the solver merges the batch on the next step). The batch is created and appended to the actor's pin constraints on first use.</summary>
        private void RebuildStickBatch()
        {
            if (_pinData == null)
            {
                return;
            }

            if (_stickBatch == null)
            {
                _stickBatch = new ObiPinConstraintsBatch(_pinData);
                _pinData.AddBatch(_stickBatch);
                _stickBatchIndex = _pinData.batches.IndexOf(_stickBatch);
            }

            _stickBatch.Clear();
            for (var k = 0; k < _stuck.Count; k++)
            {
                var s = _stuck[k];
                var collider = _colliders[s.Collider];
                _stickBatch.AddConstraint(
                    _solverIndex[s.Particle],
                    collider.Collider,
                    s.LocalOffset,
                    Quaternion.identity,
                    SkirtCloth.StickCompliance,
                    WaistbandPinRotationalCompliance,
                    false);
                _stickBatch.activeConstraintCount++;
            }

            _cloth.SetConstraintsDirty(Oni.ConstraintType.Pin);
        }

        /// <summary>Constraint diagnostics (T-001333): measured after every clip step over the five constraint groups. Per group: active constraint ratio (violation > epsilon), active particle ratio, maximum and mean violation in metres, solver lambda magnitude read back from the solver's merged constraint batch after the step, and the constraint conflict share (the group is active on a particle whose particle sphere overlaps a body capsule). Read-only: it changes no constraint and no solver value.</summary>
        private void MeasureConstraintDiagnostics(int frame)
        {
            if (_diagActiveFlags == null || _diagActiveFlags.Length != _particleCount)
            {
                _diagActiveFlags = new bool[_particleCount];
                _diagOverlapFlags = new bool[_particleCount];
            }

            _diagFrames++;
            for (var g = 0; g < DiagGroupCount; g++)
            {
                _diagParticleFrames[g] += _particleCount;
            }

            for (var i = 0; i < _particleCount; i++)
            {
                var p = SolverPosition(i);
                var overlap = false;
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
                        overlap = true;
                        break;
                    }
                }

                _diagOverlapFlags[i] = overlap;
            }

            // --- skin ---
            Array.Clear(_diagActiveFlags, 0, _particleCount);
            var skinData = _solver.GetConstraintsByType(Oni.ConstraintType.Skin) as ObiConstraints<ObiSkinConstraintsBatch>;
            var skinCount = 0;
            if (skinData != null)
            {
                for (var b = 0; b < skinData.batchCount; b++)
                {
                    var batch = skinData.batches[b];
                    if (batch == null)
                    {
                        continue;
                    }

                    var n = batch.activeConstraintCount;
                    skinCount += n;
                    for (var i = 0; i < n; i++)
                    {
                        var solverIndex = batch.particleIndices[i];
                        var local = solverIndex >= 0 && solverIndex < _solverToLocal.Length ? _solverToLocal[solverIndex] : -1;
                        if (local < 0)
                        {
                            continue;
                        }

                        var pos = _solver.positions[solverIndex];
                        var skinPoint = batch.skinPoints[i];
                        var dx = pos.x - skinPoint.x;
                        var dy = pos.y - skinPoint.y;
                        var dz = pos.z - skinPoint.z;
                        var d = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
                        var radius = batch.skinRadiiBackstop[i * 3];
                        var error = Mathf.Max(0f, d - radius);
                        AccumulateConstraintDiagnostic(DiagSkin, error, i < batch.lambdas.count ? batch.lambdas[i] : float.NaN, local);
                    }
                }
            }

            _diagLastFrameConstraints[DiagSkin] = skinCount;
            FinishDiagnosticGroup(DiagSkin);

            // --- pin (waistband ring + optional soft-pin band) ---
            Array.Clear(_diagActiveFlags, 0, _particleCount);
            var pinCount = 0;
            if (_pinTargetGo != null)
            {
                for (var k = 0; k < _pinParticles.Length; k++)
                {
                    var particle = _pinParticles[k];
                    var target = _pinTargetGo.transform.TransformPoint(_pinOffsets[k]);
                    var error = Vector3.Distance(SolverPosition(particle), target);
                    AccumulateConstraintDiagnostic(DiagPin, error, float.NaN, particle, _solver.invMasses[_solverIndex[particle]]);
                    pinCount++;
                }

                for (var k = 0; k < _behaviourPinParticles.Length; k++)
                {
                    var particle = _behaviourPinParticles[k];
                    var target = _pinTargetGo.transform.TransformPoint(_behaviourPinOffsets[k]);
                    var error = Vector3.Distance(SolverPosition(particle), target);
                    AccumulateConstraintDiagnostic(DiagPin, error, float.NaN, particle, _solver.invMasses[_solverIndex[particle]]);
                    pinCount++;
                }
            }

            var pinData = _solver.GetConstraintsByType(Oni.ConstraintType.Pin) as ObiConstraints<ObiPinConstraintsBatch>;
            AccumulatePinLambdas(pinData, _pinBatchIndex, DiagPin);
            _diagLastFrameConstraints[DiagPin] = pinCount;
            FinishDiagnosticGroup(DiagPin);

            // --- distance ---
            Array.Clear(_diagActiveFlags, 0, _particleCount);
            var distanceCount = 0;
            var distanceData = _solver.GetConstraintsByType(Oni.ConstraintType.Distance) as ObiConstraints<ObiDistanceConstraintsBatch>;
            if (distanceData != null)
            {
                for (var b = 0; b < distanceData.batchCount; b++)
                {
                    var batch = distanceData.batches[b];
                    if (batch == null)
                    {
                        continue;
                    }

                    var n = batch.activeConstraintCount;
                    distanceCount += n;
                    if (batch.particleIndices == null || batch.particleIndices.count < n * 2)
                    {
                        continue;
                    }

                    for (var i = 0; i < n; i++)
                    {
                        var s1 = batch.particleIndices[i * 2];
                        var s2 = batch.particleIndices[i * 2 + 1];
                        var p1 = s1 >= 0 && s1 < _solverToLocal.Length ? _solverToLocal[s1] : -1;
                        var p2 = s2 >= 0 && s2 < _solverToLocal.Length ? _solverToLocal[s2] : -1;
                        if (p1 < 0 || p2 < 0)
                        {
                            continue;
                        }

                        var d = Vector3.Distance(SolverPosition(p1), SolverPosition(p2));
                        var constraint = d - batch.restLengths[i];
                        var slack = batch.stiffnesses[i].y;
                        var violation = constraint - Mathf.Max(Mathf.Min(constraint, 0f), -slack);
                        var absViolation = Mathf.Abs(violation);
                        AccumulateConstraintDiagnostic(DiagDistance, absViolation, i < batch.lambdas.count ? batch.lambdas[i] : float.NaN, p1, 0.5f * (_solver.invMasses[s1] + _solver.invMasses[s2]));
                        if (absViolation > ConstraintDiagnosticEpsilonM)
                        {
                            _diagActiveFlags[p2] = true;
                        }
                    }
                }
            }

            _diagLastFrameConstraints[DiagDistance] = distanceCount;
            FinishDiagnosticGroup(DiagDistance);

            // --- bend ---
            Array.Clear(_diagActiveFlags, 0, _particleCount);
            var bendCount = 0;
            var bendData = _solver.GetConstraintsByType(Oni.ConstraintType.Bending) as ObiConstraints<ObiBendConstraintsBatch>;
            if (bendData != null)
            {
                for (var b = 0; b < bendData.batchCount; b++)
                {
                    var batch = bendData.batches[b];
                    if (batch == null)
                    {
                        continue;
                    }

                    var n = batch.activeConstraintCount;
                    bendCount += n;
                    if (batch.particleIndices == null || batch.particleIndices.count < n * 3)
                    {
                        continue;
                    }

                    for (var i = 0; i < n; i++)
                    {
                        var p1 = _solverToLocal[batch.particleIndices[i * 3]];
                        var p2 = _solverToLocal[batch.particleIndices[i * 3 + 1]];
                        var p3 = _solverToLocal[batch.particleIndices[i * 3 + 2]];
                        var pos1 = SolverPosition(p1);
                        var pos2 = SolverPosition(p2);
                        var pos3 = SolverPosition(p3);
                        var centroid = (pos1 + pos2 + pos3) / 3f;
                        var bend = Vector3.Distance(pos3, centroid);
                        var constraint = bend - batch.restBends[i];
                        var allowed = batch.bendingStiffnesses[i].x;
                        var violation = Mathf.Max(0f, constraint - allowed) + Mathf.Min(0f, constraint + allowed);
                        var absViolation = Mathf.Abs(violation);
                        AccumulateConstraintDiagnostic(DiagBend, absViolation, i < batch.lambdas.count ? batch.lambdas[i] : float.NaN, p1, (_solver.invMasses[_solverIndex[p1]] + _solver.invMasses[_solverIndex[p2]] + _solver.invMasses[_solverIndex[p3]]) / 3f);
                        if (absViolation > ConstraintDiagnosticEpsilonM)
                        {
                            _diagActiveFlags[p2] = true;
                            _diagActiveFlags[p3] = true;
                        }
                    }
                }
            }

            _diagLastFrameConstraints[DiagBend] = bendCount;
            FinishDiagnosticGroup(DiagBend);

            // --- sticking ---
            Array.Clear(_diagActiveFlags, 0, _particleCount);
            var stickCount = 0;
            for (var k = 0; k < _stuck.Count; k++)
            {
                var s = _stuck[k];
                var collider = _colliders[s.Collider];
                var target = collider.Object.transform.TransformPoint(s.LocalOffset);
                var error = Vector3.Distance(SolverPosition(s.Particle), target);
                AccumulateConstraintDiagnostic(DiagSticking, error, float.NaN, s.Particle, _solver.invMasses[_solverIndex[s.Particle]]);
                stickCount++;
            }

            AccumulatePinLambdas(pinData, _stickBatchIndex, DiagSticking);
            _diagLastFrameConstraints[DiagSticking] = stickCount;
            FinishDiagnosticGroup(DiagSticking);
        }

        private void AccumulateConstraintDiagnostic(int group, float error, float lambda, int localParticle, float correctionScale = 1f)
        {
            _diagConstraintInstances[group]++;
            _diagErrorSum[group] += error;
            if (error > _diagMaxError[group])
            {
                _diagMaxError[group] = error;
            }

            if (error > ConstraintDiagnosticEpsilonM)
            {
                _diagActiveConstraintInstances[group]++;
                if (localParticle >= 0 && localParticle < _particleCount)
                {
                    _diagActiveFlags[localParticle] = true;
                }
            }

            if (!float.IsNaN(lambda))
            {
                var magnitude = Mathf.Abs(lambda) * correctionScale;
                _diagLambdaAbsSum[group] += magnitude;
                _diagLambdaCount[group]++;
                if (magnitude > _diagMaxLambdaAbs[group])
                {
                    _diagMaxLambdaAbs[group] = magnitude;
                }
            }
        }

        private void AccumulatePinLambdas(ObiConstraints<ObiPinConstraintsBatch> pinData, int batchIndex, int group)
        {
            if (pinData == null || batchIndex < 0 || batchIndex >= pinData.batchCount)
            {
                return;
            }

            var batch = pinData.batches[batchIndex];
            if (batch == null || batch.lambdas == null)
            {
                return;
            }

            var n = batch.activeConstraintCount;
            var lambdaFloats = batch.lambdas.count;
            for (var i = 0; i < n && i * 4 + 3 < lambdaFloats; i++)
            {
                var solverIndex = batch.particleIndices[i];
                if (solverIndex < 0 || solverIndex >= _solver.invMasses.count)
                {
                    continue;
                }

                var magnitude = Mathf.Abs(batch.lambdas[i * 4 + 3]) * _solver.invMasses[solverIndex];
                _diagLambdaAbsSum[group] += magnitude;
                _diagLambdaCount[group]++;
                if (magnitude > _diagMaxLambdaAbs[group])
                {
                    _diagMaxLambdaAbs[group] = magnitude;
                }
            }
        }

        private void FinishDiagnosticGroup(int group)
        {
            for (var i = 0; i < _particleCount; i++)
            {
                if (_diagActiveFlags[i])
                {
                    _diagActiveParticleFrames[group]++;
                    if (_diagOverlapFlags[i])
                    {
                        _diagConflictParticleFrames[group]++;
                    }
                }
            }
        }

        private ConstraintGroupDiagnostics BuildConstraintGroupDiagnostics(int group)
        {
            var evaluations = _diagConstraintInstances[group];
            var active = _diagActiveConstraintInstances[group];
            var particleFrames = _diagParticleFrames[group];
            return new ConstraintGroupDiagnostics
            {
                group = DiagGroupNames[group],
                lastFrameConstraints = _diagLastFrameConstraints[group],
                constraintEvaluations = evaluations,
                activeConstraintEvaluations = active,
                activeConstraintRatio = evaluations > 0 ? active / (float)evaluations : float.NaN,
                particleFrames = particleFrames,
                activeParticleFrames = _diagActiveParticleFrames[group],
                activeParticleRatio = particleFrames > 0 ? _diagActiveParticleFrames[group] / (float)particleFrames : float.NaN,
                maxErrorM = _diagMaxError[group],
                meanErrorM = evaluations > 0 ? (float)(_diagErrorSum[group] / evaluations) : float.NaN,
                lambdaSamples = _diagLambdaCount[group],
                correctionMean = _diagLambdaCount[group] > 0 ? (float)(_diagLambdaAbsSum[group] / _diagLambdaCount[group]) : float.NaN,
                correctionMax = _diagLambdaCount[group] > 0 ? _diagMaxLambdaAbs[group] : float.NaN,
                conflictParticleFrames = _diagConflictParticleFrames[group],
                conflictRatio = particleFrames > 0 ? _diagConflictParticleFrames[group] / (float)particleFrames : float.NaN,
            };
        }

        private static string BehaviourModeText()
        {
            var mode = SkirtCloth.BehaviourMapMode;
            if (string.IsNullOrEmpty(mode))
            {
                return "off";
            }

            return mode.Trim().ToLowerInvariant();
        }

        private ConstraintDiagnosticsReport BuildConstraintDiagnosticsReport()
        {
            return new ConstraintDiagnosticsReport
            {
                method = "measured after every clip step over the active solver constraints: error = the constraint's violation in metres beyond its allowed band (skin: max(0, |p - skinned| - radius); pin: |p - target|; distance: |(d - rest) beyond the compression slack|; bend: |bend - restBend| beyond maxBending); active = error > 1e-4 m; active particle ratio = particle-frame samples with an active incident constraint / all particle-frame samples; correction = the per-particle position correction in metres the frame's solver multiplier represents (|lambda| for the skin constraint; |lambda| x inverse mass for pin, sticking, distance and bend, the mass-weighted groups); conflict = particle-frame samples where the group is active on a particle whose particle sphere overlaps a body capsule / all particle-frame samples; sticking uses its own pin batch and counts zero when the sticking switch is off",
                epsilonM = ConstraintDiagnosticEpsilonM,
                frames = _diagFrames,
                particles = _particleCount,
                skin = BuildConstraintGroupDiagnostics(DiagSkin),
                pin = BuildConstraintGroupDiagnostics(DiagPin),
                distance = BuildConstraintGroupDiagnostics(DiagDistance),
                bend = BuildConstraintGroupDiagnostics(DiagBend),
                sticking = BuildConstraintGroupDiagnostics(DiagSticking),
            };
        }

        private void AddCollider(string name, Transform head, Transform tail, float radius, float headFraction, Transform tailDirection = null, float fixedTailLength = 0f, float thickness = ColliderThicknessM, float tailExtension = 0f)
        {
            if (head == null || (tail == null && fixedTailLength <= 0f))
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
            if (thickness > 0f)
            {
                collider.Thickness = thickness;
            }
            // Touch the handle so the collider data exists even if Unity does not call OnEnable on
            // the component in a batch-mode edit-mode session, and keep it in the update block.
            var handle = collider.Handle;
            collider.ForceUpdate();
            _colliders.Add(new BodyCollider
            {
                Name = name,
                Head = head,
                Tail = tail,
                TailDirection = tailDirection,
                FixedTailLength = fixedTailLength,
                TailExtension = tailExtension,
                Radius = radius,
                HeadFraction = headFraction,
                Thickness = thickness,
                Object = go,
                Capsule = capsule,
                Collider = collider,
            });
        }

        /// <summary>Adds the hand capsule: wrist to the middle-finger proximal bone, else a fixed length along the forearm direction.</summary>
        private void AddHandCollider(string name, Transform wrist, Transform end, Transform forearm)
        {
            if (wrist == null)
            {
                Console.WriteLine("SKIRT-CLOTH collider " + name + " skipped: the humanoid bone was not found");
                return;
            }

            AddCollider(name, wrist, end, HandRadiusM, 0f, forearm, end == null ? HandFallbackLength(wrist, forearm) : 0f, HandColliderThicknessM, HandCapsuleExtensionM);
        }

        /// <summary>Hand capsule length when the humanoid has no middle-finger proximal bone: HandFallbackLengthFraction x the forearm bone length (0 when the forearm bone is missing too).</summary>
        private static float HandFallbackLength(Transform wrist, Transform forearm)
        {
            return wrist != null && forearm != null
                ? HandFallbackLengthFraction * Vector3.Distance(wrist.position, forearm.position)
                : 0f;
        }

        // --- T-001273 joint, palm and pelvis proxies ---
        /// <summary>Direction from one point to another, or the fallback when they coincide.</summary>
        private static Vector3 SafeDirection(Vector3 from, Vector3 to, Vector3 fallback)
        {
            var d = to - from;
            return d.sqrMagnitude > 1e-10f ? d.normalized : fallback;
        }

        /// <summary>Head of a joint capsule: JointSpanFraction of the previous bone's length back from the joint along that bone.</summary>
        private static Vector3 JointSpanHead(Transform joint, Transform prev)
        {
            var head = joint.position;
            var back = prev.position;
            return head + SafeDirection(head, back, Vector3.up) * (JointSpanFraction * Vector3.Distance(head, back));
        }

        /// <summary>Tail of a joint capsule: JointSpanFraction of the next bone's length forward from the joint along that bone.</summary>
        private static Vector3 JointSpanTail(Transform joint, Func<Vector3> next)
        {
            var head = joint.position;
            var end = next();
            return head + SafeDirection(head, end, Vector3.up) * (JointSpanFraction * Vector3.Distance(head, end));
        }

        /// <summary>Tail of the pelvis capsule: PelvisCrotchFraction x the thigh length below the hip-joint midpoint (the crotch).</summary>
        private static Vector3 PelvisTail(Transform hips, Transform leftUpperLeg, Transform rightUpperLeg, Transform leftLowerLeg)
        {
            var hipMid = (leftUpperLeg.position + rightUpperLeg.position) * 0.5f;
            var thighLength = leftLowerLeg != null ? Vector3.Distance(leftUpperLeg.position, leftLowerLeg.position) : 0f;
            var down = hips != null && (hipMid - hips.position).sqrMagnitude > 1e-10f ? (hipMid - hips.position).normalized : Vector3.down;
            return hipMid + down * (PelvisCrotchFraction * thighLength);
        }

        /// <summary>
        /// T-001273 joint, palm and pelvis proxies: a wrist, palm (knuckle bar) and elbow capsule on
        /// each arm, a knee capsule on each leg and one pelvis capsule between the Hips bone and the
        /// crotch. Every axis is built from bone transforms and bone-length fractions and every
        /// radius is measured from the character's own mesh at rest (dominant-weight vertices around
        /// the capsule's own axis), so the set follows the character's proportions; each capsule is
        /// longer than the gap between its neighbours, so adjacent proxies overlap.
        /// </summary>
        private void AddJointProxies(Humanoid humanoid)
        {
            var hips = humanoid.GetBoneTransform(HumanBodyBones.Hips);
            var leftUpperLeg = humanoid.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var rightUpperLeg = humanoid.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            var leftLowerLeg = humanoid.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            var rightLowerLeg = humanoid.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            var leftFoot = humanoid.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rightFoot = humanoid.GetBoneTransform(HumanBodyBones.RightFoot);
            var leftUpperArm = humanoid.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var rightUpperArm = humanoid.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var leftLowerArm = humanoid.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var rightLowerArm = humanoid.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var leftHand = humanoid.GetBoneTransform(HumanBodyBones.LeftHand);
            var rightHand = humanoid.GetBoneTransform(HumanBodyBones.RightHand);
            var leftMiddle = humanoid.GetBoneTransform(HumanBodyBones.LeftMiddleProximal);
            var rightMiddle = humanoid.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            var leftIndex = humanoid.GetBoneTransform(HumanBodyBones.LeftIndexProximal);
            var rightIndex = humanoid.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            var leftRing = humanoid.GetBoneTransform(HumanBodyBones.LeftRingProximal);
            var rightRing = humanoid.GetBoneTransform(HumanBodyBones.RightRingProximal);
            var leftLittle = humanoid.GetBoneTransform(HumanBodyBones.LeftLittleProximal);
            var rightLittle = humanoid.GetBoneTransform(HumanBodyBones.RightLittleProximal);

            // Arms: the elbow spans the elbow joint 0.15 of the upper arm and 0.15 of the forearm
            // either side; the wrist spans the wrist joint 0.15 of the forearm and 0.15 of the hand
            // either side (the hand's end is its measured wrist-to-middle-finger length).
            AddJointCollider("leftElbow", leftLowerArm, leftUpperArm, () => leftHand.position, new[] { leftUpperArm, leftLowerArm },
                "elbow joint (LowerArm), 0.15 of the upper arm before and 0.15 of the forearm after it", ProxyElbows);
            AddJointCollider("rightElbow", rightLowerArm, rightUpperArm, () => rightHand.position, new[] { rightUpperArm, rightLowerArm },
                "elbow joint (LowerArm), 0.15 of the upper arm before and 0.15 of the forearm after it", ProxyElbows);
            AddJointCollider("leftWrist", leftHand, leftLowerArm, HandEndPoint(leftHand, leftMiddle, leftLowerArm), new[] { leftLowerArm, leftHand },
                "wrist joint (Hand), 0.15 of the forearm before and 0.15 of the hand after it", ProxyWrists);
            AddJointCollider("rightWrist", rightHand, rightLowerArm, HandEndPoint(rightHand, rightMiddle, rightLowerArm), new[] { rightLowerArm, rightHand },
                "wrist joint (Hand), 0.15 of the forearm before and 0.15 of the hand after it", ProxyWrists);
            AddPalmCollider("leftPalm", leftIndex, leftMiddle, leftRing, leftLittle, leftHand, ProxyPalms);
            AddPalmCollider("rightPalm", rightIndex, rightMiddle, rightRing, rightLittle, rightHand, ProxyPalms);

            // Legs: the knee spans the knee joint 0.15 of the thigh above and 0.15 of the shin below.
            AddJointCollider("leftKnee", leftLowerLeg, leftUpperLeg, () => leftFoot.position, new[] { leftUpperLeg, leftLowerLeg },
                "knee joint (LowerLeg), 0.15 of the thigh before and 0.15 of the shin after it", ProxyKnees);
            AddJointCollider("rightKnee", rightLowerLeg, rightUpperLeg, () => rightFoot.position, new[] { rightUpperLeg, rightLowerLeg },
                "knee joint (LowerLeg), 0.15 of the thigh before and 0.15 of the shin after it", ProxyKnees);

            var pelvisOverride = SkirtCloth.PelvisProxyRadius;
            if (float.IsNaN(pelvisOverride))
            {
                AddPelvisCollider(hips, leftUpperLeg, rightUpperLeg, leftLowerLeg, ProxyPelvis, PelvisProxyP95, 0f);
            }
            else
            {
                AddPelvisCollider(hips, leftUpperLeg, rightUpperLeg, leftLowerLeg,
                    pelvisOverride != 0f, pelvisOverride < 0f, pelvisOverride > 0f ? pelvisOverride : 0f);
            }

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH joint proxies: {0} measured, {1} created as capsules ({2})",
                _jointProxies.Count,
                JointProxyCreatedText(),
                ProxyRadiiText()));
        }

        /// <summary>The hand's end point for the wrist capsule: the middle-finger proximal bone, else the measured hand length along the forearm.</summary>
        private static Func<Vector3> HandEndPoint(Transform hand, Transform middle, Transform forearm)
        {
            if (middle != null)
            {
                return () => middle.position;
            }

            return () =>
            {
                var direction = forearm != null ? SafeDirection(forearm.position, hand.position, hand.up) : hand.up;
                return hand.position + direction * HandFallbackLength(hand, forearm);
            };
        }

        /// <summary>Adds one joint-span capsule (elbow, wrist or knee) with a mesh-measured radius.</summary>
        private void AddJointCollider(string name, Transform joint, Transform prev, Func<Vector3> next, Transform[] measureBones, string axis, bool create)
        {
            if (joint == null || prev == null)
            {
                Console.WriteLine("SKIRT-CLOTH collider " + name + " skipped: the humanoid bone was not found");
                return;
            }

            var head = JointSpanHead(joint, prev);
            var tail = JointSpanTail(joint, next);
            var radius = MeasureProxyRadius(name, measureBones, head, tail, JointSpanEndExclusion, 1f - JointSpanEndExclusion, null,
                out var vertices, out var median, out var p95);
            if (radius <= 0f)
            {
                Console.WriteLine("SKIRT-CLOTH collider " + name + " skipped: no mesh vertices near the joint to measure");
                return;
            }

            if (create)
            {
                AddPointCollider(name, joint, () => JointSpanHead(joint, prev), () => JointSpanTail(joint, next), radius, ColliderThicknessM);
            }

            RecordJointProxy(name, axis, radius, vertices, median, p95, Vector3.Distance(head, tail), create);
        }

        /// <summary>Adds the palm (knuckle bar) capsule across the four finger-proximal bones, with a mesh-measured radius.</summary>
        private void AddPalmCollider(string name, Transform index, Transform middle, Transform ring, Transform little, Transform hand, bool create)
        {
            if (index == null || little == null)
            {
                Console.WriteLine("SKIRT-CLOTH collider " + name + " skipped: the humanoid finger bones were not found");
                return;
            }

            var head = index.position;
            var tail = little.position;
            var radius = MeasureProxyRadius(name, new[] { index, middle, ring, little }, head, tail, -9f, 9f, null,
                out var vertices, out var median, out var p95);
            if (radius <= 0f)
            {
                Console.WriteLine("SKIRT-CLOTH collider " + name + " skipped: no finger mesh vertices to measure");
                return;
            }

            if (create)
            {
                AddPointCollider(name, hand, () => index.position, () => little.position, radius, ColliderThicknessM);
            }

            RecordJointProxy(name, "knuckle bar across the palm: IndexProximal to LittleProximal (the four proximal finger bones' vertices)", radius, vertices, median, p95, Vector3.Distance(head, tail), create);
        }

        /// <summary>Adds the pelvis capsule: from the Hips bone down to the crotch, radius measured over the central band of the pelvis mesh. useP95 takes the band's p95 radial extent instead of the outward maximum; a forcedRadius above 0 overrides both.</summary>
        private void AddPelvisCollider(Transform hips, Transform leftUpperLeg, Transform rightUpperLeg, Transform leftLowerLeg, bool create, bool useP95, float forcedRadius)
        {
            if (hips == null || leftUpperLeg == null || rightUpperLeg == null || leftLowerLeg == null)
            {
                Console.WriteLine("SKIRT-CLOTH collider pelvis skipped: the humanoid pelvis bones were not found");
                return;
            }

            var head = hips.position;
            var tail = PelvisTail(hips, leftUpperLeg, rightUpperLeg, leftLowerLeg);
            var hipMid = (leftUpperLeg.position + rightUpperLeg.position) * 0.5f;
            var lateral = SafeDirection(rightUpperLeg.position, leftUpperLeg.position, Vector3.right);
            var band = PelvisBandFraction * Vector3.Distance(leftUpperLeg.position, rightUpperLeg.position) * 0.5f;
            Func<Vector3, bool> filter = p => Mathf.Abs(Vector3.Dot(p - hipMid, lateral)) <= band;
            var measured = MeasureProxyRadius("pelvis", new[] { hips }, head, tail, 0f, 1f, filter,
                out var vertices, out var median, out var p95);
            if (measured <= 0f)
            {
                Console.WriteLine("SKIRT-CLOTH collider pelvis skipped: no Hips mesh vertices in the pelvis band");
                return;
            }

            var radius = forcedRadius > 0f ? forcedRadius : (useP95 ? p95 : measured);
            if (create)
            {
                AddPointCollider("pelvis", hips, () => hips.position, () => PelvisTail(hips, leftUpperLeg, rightUpperLeg, leftLowerLeg), radius, ColliderThicknessM);
            }

            RecordJointProxy("pelvis", "Hips bone to the crotch (0.14 of the thigh length below the hip-joint midpoint); radius over the Hips-dominant vertices within half a hip-joint separation of the midline", measured, vertices, median, p95, Vector3.Distance(head, tail), create, radius);
        }

        private void RecordJointProxy(string name, string axis, float radius, int vertices, float median, float p95, float span, bool created, float colliderRadius = 0f)
        {
            _jointProxies.Add(new JointProxy
            {
                Name = name,
                Axis = axis,
                Radius = radius,
                Vertices = vertices,
                RadialMedian = median,
                RadialP95 = p95,
                RadialMax = radius,
                SpanM = span,
                Created = created,
                ColliderRadius = created ? (colliderRadius > 0f ? colliderRadius : radius) : 0f,
            });
        }

        /// <summary>Names of the T-001273 proxies that are active capsules (e.g. "elbows, knees") and their count.</summary>
        private string JointProxyCreatedText()
        {
            var parts = new List<string>();
            for (var i = 0; i < _jointProxies.Count; i++)
            {
                if (_jointProxies[i].Created)
                {
                    parts.Add(_jointProxies[i].Name);
                }
            }

            return parts.Count + (parts.Count > 0 ? " (" + string.Join(", ", parts) + ")" : string.Empty);
        }

        /// <summary>Number of the measured T-001273 proxies that are created as capsules.</summary>
        private int JointProxyCreatedCount()
        {
            var count = 0;
            for (var i = 0; i < _jointProxies.Count; i++)
            {
                if (_jointProxies[i].Created)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// Measured radial extent of the character's mesh around one proxy axis at rest: the
        /// distance to the segment a-b of the dominant-weight vertices of the given bones (optionally
        /// filtered) whose projection t along a -> b lies in [tMin, tMax]. Returns the maximum (the
        /// radius the proxy takes) and reports the vertex count, median and p95.
        /// </summary>
        private float MeasureProxyRadius(string label, Transform[] bones, Vector3 a, Vector3 b, float tMin, float tMax, Func<Vector3, bool> filter, out int count, out float median, out float p95)
        {
            count = 0;
            median = 0f;
            p95 = 0f;
            if (_restWorldVertices == null || _restDominantBone == null)
            {
                return 0f;
            }

            var ab = b - a;
            var lengthSq = ab.sqrMagnitude;
            if (lengthSq < 1e-12f)
            {
                return 0f;
            }

            var indices = new List<int>();
            for (var i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null)
                {
                    continue;
                }

                var index = Array.IndexOf(_skinBones, bones[i]);
                if (index >= 0 && !indices.Contains(index))
                {
                    indices.Add(index);
                }
            }

            var values = new List<float>();
            for (var v = 0; v < _restWorldVertices.Length; v++)
            {
                if (!indices.Contains(_restDominantBone[v]))
                {
                    continue;
                }

                var p = _restWorldVertices[v];
                if (filter != null && !filter(p))
                {
                    continue;
                }

                var t = Vector3.Dot(p - a, ab) / lengthSq;
                if (t < tMin || t > tMax)
                {
                    continue;
                }

                values.Add(DistanceToSegment(p, a, b));
            }

            if (values.Count == 0)
            {
                return 0f;
            }

            values.Sort();
            count = values.Count;
            median = values[values.Count / 2];
            p95 = values[Mathf.Clamp(Mathf.CeilToInt(0.95f * values.Count) - 1, 0, values.Count - 1)];
            var max = values[values.Count - 1];
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH proxy measure {0}: {1} vertices, radial median {2:0.000} p95 {3:0.000} max {4:0.000} m",
                label, count, median, p95, max));
            return max;
        }

        /// <summary>Adds a capsule whose world endpoints are computed by delegates every frame (a joint-span, palm or pelvis proxy).</summary>
        private void AddPointCollider(string name, Transform anchor, Func<Vector3> headPoint, Func<Vector3> tailPoint, float radius, float thickness)
        {
            var go = new GameObject("SkirtCollider_" + name);
            go.transform.SetParent(_solverGo.transform, false);
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.radius = radius;
            capsule.height = 2f * radius;
            capsule.isTrigger = false;
            var collider = go.AddComponent<ObiCollider>();
            if (thickness > 0f)
            {
                collider.Thickness = thickness;
            }

            var handle = collider.Handle;
            collider.ForceUpdate();
            _colliders.Add(new BodyCollider
            {
                Name = name,
                Head = anchor,
                Radius = radius,
                Thickness = thickness,
                HeadPoint = headPoint,
                TailPoint = tailPoint,
                JointProxy = true,
                Object = go,
                Capsule = capsule,
                Collider = collider,
            });
        }

        private void AddHandProbe(string name, Transform wrist, Transform end, Transform forearm)
        {
            if (wrist == null)
            {
                Console.WriteLine("SKIRT-CLOTH hand probe " + name + " skipped: the humanoid hand bone was not found");
                return;
            }

            _handProbes.Add(new HandProbe
            {
                Name = name,
                Wrist = wrist,
                End = end,
                Forearm = forearm,
                Radius = HandRadiusM,
            });
        }

        /// <summary>Places the hand-probe capsules from the humanoid bones (wrist to the middle-finger proximal bone, else a fixed length along the forearm direction).</summary>
        private void UpdateHandProbes()
        {
            for (var i = 0; i < _handProbes.Count; i++)
            {
                var probe = _handProbes[i];
                var head = probe.Wrist.position;
                Vector3 tail;
                if (probe.End != null)
                {
                    tail = probe.End.position;
                }
                else
                {
                    var direction = probe.Forearm != null ? head - probe.Forearm.position : probe.Wrist.up;
                    if (direction.sqrMagnitude < 1e-10f)
                    {
                        direction = probe.Wrist.up;
                    }

                    tail = head + direction.normalized * HandFallbackLength(probe.Wrist, probe.Forearm);
                }

                if (HandCapsuleExtensionM > 0f)
                {
                    tail += SafeDirection(head, tail, Vector3.up) * HandCapsuleExtensionM;
                }

                probe.HeadWorld = head;
                probe.TailWorld = tail;
                probe.Length = Vector3.Distance(head, tail);
            }
        }

        /// <summary>
        /// Creates the Obi box collider of one scene obstacle (a prop box or the floor). The
        /// collider lives on its own always-active object at the scene root; its transform, box
        /// centre and box size are copied from the scene's BoxCollider every frame before the
        /// collider world update while the obstacle is active, and the box is parked far below the
        /// floor while it is not. The object is never deactivated, so the ObiCollider handle stays
        /// registered in a batch-mode edit-mode session.
        /// </summary>
        private void AddObstacle(ClothObstacle obstacle)
        {
            if (obstacle == null || obstacle.Box == null)
            {
                Console.WriteLine("SKIRT-CLOTH obstacle skipped: no BoxCollider");
                return;
            }

            var source = obstacle.Box;
            var go = new GameObject("SkirtObstacle_" + obstacle.Name);
            go.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            go.transform.localScale = source.transform.lossyScale;
            var box = go.AddComponent<BoxCollider>();
            box.center = source.center;
            box.size = source.size;
            box.isTrigger = false;
            var collider = go.AddComponent<ObiCollider>();
            if (ColliderThicknessM > 0f)
            {
                collider.Thickness = ColliderThicknessM;
            }
            // Touch the handle so the collider data exists even if Unity does not call OnEnable on
            // the component in a batch-mode edit-mode session, and keep it in the update block.
            var handle = collider.Handle;
            collider.ForceUpdate();
            _obstacles.Add(new ObstacleCollider
            {
                Name = obstacle.Name,
                Source = source,
                VisibleFrom = obstacle.VisibleFrom,
                VisibleTo = obstacle.VisibleTo,
                AlwaysVisible = obstacle.AlwaysVisible,
                Object = go,
                Box = box,
                Collider = collider,
            });
        }

        /// <summary>Moves every obstacle's box to its scene BoxCollider while active, or parks it far below the floor when its frame range excludes the frame.</summary>
        private void UpdateObstacles(int frame)
        {
            for (var i = 0; i < _obstacles.Count; i++)
            {
                var obstacle = _obstacles[i];
                obstacle.Active = obstacle.AlwaysVisible || (frame >= obstacle.VisibleFrom && frame <= obstacle.VisibleTo);
                var source = obstacle.Source;
                if (obstacle.Active && source != null)
                {
                    obstacle.Object.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                    obstacle.Object.transform.localScale = source.transform.lossyScale;
                    obstacle.Box.center = source.center;
                    obstacle.Box.size = source.size;
                }
                else
                {
                    obstacle.Object.transform.SetPositionAndRotation(new Vector3(0f, ObstacleParkedY, 0f), Quaternion.identity);
                }
            }
        }

        /// <summary>
        /// Signed distance from a world point to a box collider in world metres: positive outside,
        /// negative inside (the distance to the nearest face). The box's local axes are orthogonal
        /// and its lossy scale is per-axis, so the local coordinate difference multiplied by the
        /// axis scale is the world distance along that axis.
        /// </summary>
        private static float SignedDistanceToBox(Vector3 point, BoxCollider box)
        {
            var transform = box.transform;
            var local = transform.InverseTransformPoint(point) - box.center;
            var half = box.size * 0.5f;
            var scale = transform.lossyScale;
            var ex = (Mathf.Abs(local.x) - half.x) * Mathf.Abs(scale.x);
            var ey = (Mathf.Abs(local.y) - half.y) * Mathf.Abs(scale.y);
            var ez = (Mathf.Abs(local.z) - half.z) * Mathf.Abs(scale.z);
            var ox = Mathf.Max(ex, 0f);
            var oy = Mathf.Max(ey, 0f);
            var oz = Mathf.Max(ez, 0f);
            var outside = new Vector3(ox, oy, oz).magnitude;
            if (outside > 0f)
            {
                return outside;
            }

            // Inside: the distance to the nearest face.
            return Mathf.Max(ex, Mathf.Max(ey, ez));
        }

        /// <summary>
        /// Measures the solver's gravity acting on a free particle: a 4-particle quad cloth on a
        /// temporary solver with the same gravity, every constraint and aerodynamics off and
        /// damping 0, stepped for one second (30 steps of 1/30 s, 4 substeps each). Under Obi's
        /// symplectic-Euler integration the end velocity is g * t and the drop is
        /// g * dt^2 * n(n+1)/2. The probe objects are destroyed immediately.
        /// </summary>
        private static GravityProbeResult MeasureGravityFreeFall()
        {
            const int probeSteps = 30;
            var result = new GravityProbeResult { steps = probeSteps, ok = false };
            GameObject solverGo = null;
            GameObject clothGo = null;
            Mesh mesh = null;
            ObiClothBlueprint blueprint = null;
            try
            {
                mesh = new Mesh { name = "ObiGravityProbeQuad" };
                mesh.vertices = new[]
                {
                    new Vector3(-0.05f, 1f, -0.05f),
                    new Vector3(0.05f, 1f, -0.05f),
                    new Vector3(0.05f, 1f, 0.05f),
                    new Vector3(-0.05f, 1f, 0.05f),
                };
                mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                mesh.RecalculateNormals();

                solverGo = new GameObject("ObiGravityProbeSolver");
                var solver = solverGo.AddComponent<ObiSolver>();
                solver.simulateWhenInvisible = true;
                solver.substeps = Substeps;
                solver.gravity = new Vector3(0f, GravityY, 0f);
                solver.parameters.damping = 0f;
                // Sleeping off: with 12 substeps the per-substep gravity velocity (9.81 / 360 = 0.027 m/s)
                // has a kinetic energy (v^2 / 2 = 0.00037) below Obi's default sleep threshold (0.0005),
                // so a sleeping test particle would be held at its previous position forever.
                solver.parameters.sleepThreshold = 0f;
                solver.distanceConstraintParameters.iterations = 1;
                solver.bendingConstraintParameters.iterations = 1;
                solver.collisionConstraintParameters.iterations = 1;
                solver.collisionConstraintParameters.enabled = false;
                solver.particleCollisionConstraintParameters.enabled = false;

                clothGo = new GameObject("ObiGravityProbeCloth");
                clothGo.transform.SetParent(solverGo.transform, false);
                var cloth = clothGo.AddComponent<ObiCloth>();
                blueprint = ScriptableObject.CreateInstance<ObiClothBlueprint>();
                blueprint.name = "ObiGravityProbeBlueprint";
                blueprint.inputMesh = mesh;
                blueprint.scale = Vector3.one;
                blueprint.rotation = Quaternion.identity;
                blueprint.vertexWeldDistance = 0.0001f;
                blueprint.minimumParticleSize = 0f;
                blueprint.GenerateImmediate();
                cloth.clothBlueprint = blueprint;

                var burstColliderWorld = UnityEngine.Object.FindAnyObjectByType<BurstColliderWorld>();
                var colliderWorld = ObiColliderWorld.GetInstance();
                if (burstColliderWorld != null && (colliderWorld.implementations == null || !colliderWorld.implementations.Contains(burstColliderWorld)))
                {
                    burstColliderWorld.Awake();
                }

                colliderWorld.SetDirty();
                colliderWorld.UpdateWorld(0f);

                cloth.distanceConstraintsEnabled = false;
                cloth.bendConstraintsEnabled = false;
                cloth.aerodynamicsEnabled = false;
                cloth.volumeConstraintsEnabled = false;
                cloth.tetherConstraintsEnabled = false;
                cloth.selfCollisions = false;

                result.particles = cloth.particleCount;
                if (!cloth.isLoaded || result.particles == 0)
                {
                    result.note = "probe did not load";
                    return result;
                }

                var index = cloth.solverIndices[0];
                var start = solver.positions[index];
                for (var i = 0; i < probeSteps; i++)
                {
                    solver.StartSimulation(StepSeconds, 1);
                    solver.CompleteSimulation();
                }

                var end = solver.positions[index];
                var velocity = solver.velocities[index];
                var totalTime = probeSteps * StepSeconds;
                var n = probeSteps * Substeps;
                var dt = StepSeconds / Substeps;
                result.measuredMps2 = -velocity.y / totalTime;
                result.dropM = start.y - end.y;
                result.expectedDropM = -GravityY * dt * dt * (n * (n + 1)) * 0.5f;
                result.ok = true;
                result.note = "ok";
                return result;
            }
            catch (Exception exception)
            {
                result.note = "probe failed: " + exception.Message;
                return result;
            }
            finally
            {
                if (clothGo != null) UnityEngine.Object.DestroyImmediate(clothGo);
                if (solverGo != null) UnityEngine.Object.DestroyImmediate(solverGo);
                if (blueprint != null) UnityEngine.Object.DestroyImmediate(blueprint);
                if (mesh != null) UnityEngine.Object.DestroyImmediate(mesh);
            }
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

        private void UpdateColliders(int frame)
        {
            // The waistband pin target follows the Hips bone: the pin constraints read its
            // collider transform from the collider world every substep.
            if (_pinTargetGo != null && _hips != null)
            {
                _pinTargetGo.transform.SetPositionAndRotation(_hips.position, _hips.rotation);
                _pinTargetGo.transform.localScale = _hips.lossyScale;
            }

            UpdateHandProbes();
            UpdateObstacles(frame);
            for (var i = 0; i < _colliders.Count; i++)
            {
                var c = _colliders[i];
                ResolveColliderEndpoints(c, out var head, out var tail);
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

                var armLimb = _armLimbOfCollider[i];
                if (armLimb >= 0 && armLimb < ArmEndColliderCount && _sweepPrevSet)
                {
                    var move = Mathf.Max(Vector3.Distance(c.HeadWorld, _sweepPrevHead[i]), Vector3.Distance(c.TailWorld, _sweepPrevTail[i]));
                    if (move > _armEndMaxFrameMoveM)
                    {
                        _armEndMaxFrameMoveM = move;
                        _armEndMaxFrameMoveFrame = frame;
                        _armEndMaxFrameMoveCollider = c.Name;
                    }
                }
            }

            UpdateProfileColliders();

            // Unity's physics engine does not tick in a batch-mode edit-mode session, so the
            // CapsuleCollider bounds the shape tracker reads are stale (they stayed at the
            // creation pose, centred on the origin) unless the transform changes are synced to
            // physics first: without this the collider AABBs never follow the bones and the
            // broadphase finds no contacts at all.
            //
            // T-001273 animation -> physics order, every frame: the clip pose has been applied to
            // the humanoid bones (Harness.ApplyFrame), the skeleton transforms are final, this loop
            // sets every collider transform from those bones, Physics.SyncTransforms() syncs the
            // Unity physics shapes (CapsuleCollider.bounds, which the Obi shape tracker reads),
            // the collider world update copies the shapes and transforms into the buffers the
            // solver reads, and only then does Step() start the solve. MeasureColliderSync re-reads
            // all three copies after the update and proves they hold this frame's bones.
            Physics.SyncTransforms();

            var colliderWorld = ObiColliderWorld.GetInstance();
            colliderWorld.SetDirty();
            colliderWorld.UpdateWorld(StepSeconds);

            MeasureColliderSync(frame, colliderWorld);
            MeasureProfileBaseOverlap(frame);
        }

        /// <summary>
        /// World endpoints of one body capsule for the current pose: the bone positions for a bone
        /// segment (with the upper-leg head fraction), or the explicit delegates of a T-001273
        /// joint-span, palm (knuckle bar) or pelvis proxy. UpdateColliders places the capsule from
        /// these endpoints and the synchronisation proof re-reads them from the bones after the
        /// collider world update.
        /// </summary>
        private static void ResolveColliderEndpoints(BodyCollider c, out Vector3 head, out Vector3 tail)
        {
            if (c.HeadPoint != null)
            {
                head = c.HeadPoint();
            }
            else
            {
                head = c.Head.position;
            }

            if (c.TailPoint != null)
            {
                tail = c.TailPoint();
            }
            else if (c.Tail != null)
            {
                tail = c.Tail.position;
            }
            else
            {
                var fallbackDirection = c.TailDirection != null ? head - c.TailDirection.position : c.Head.up;
                if (fallbackDirection.sqrMagnitude < 1e-10f)
                {
                    fallbackDirection = c.Head.up;
                }

                tail = head + fallbackDirection.normalized * c.FixedTailLength;
            }

            if (c.TailExtension > 0f)
            {
                tail += SafeDirection(head, tail, Vector3.up) * c.TailExtension;
            }

            if (c.HeadFraction > 0f)
            {
                head = Vector3.Lerp(head, tail, c.HeadFraction);
            }
        }

        /// <summary>
        /// The animation -> physics synchronisation proof (T-001273): after the collider world
        /// update, re-reads the endpoints from the bones and compares the capsule's three copies -
        /// its Unity transform, its Unity physics shape (CapsuleCollider.bounds, which only holds
        /// this frame's pose when Physics.SyncTransforms() has run) and the Obi collider world's
        /// copy (colliderTransforms / colliderAabbs, the data the solver reads) - against the
        /// centre the bones give in this same frame. It also compares against the previous frame's
        /// bone centre: a read-back that equals the previous frame while the bone moved is counted
        /// as a stale read (expect 0 on every clip).
        /// </summary>
        private void MeasureColliderSync(int frame, ObiColliderWorld world)
        {
            _syncFrames++;
            for (var i = 0; i < _colliders.Count; i++)
            {
                var c = _colliders[i];
                if (c.Object == null || c.Capsule == null || c.Collider == null)
                {
                    continue;
                }

                ResolveColliderEndpoints(c, out var head, out var tail);
                if (Vector3.Distance(head, tail) < 1e-5f)
                {
                    continue;
                }

                var centre = (head + tail) * 0.5f;
                _syncChecks++;

                var transformCentre = c.Object.transform.position;
                var dTransform = Vector3.Distance(transformCentre, centre);
                if (dTransform > _syncMaxColliderToBone)
                {
                    _syncMaxColliderToBone = dTransform;
                    _syncMaxColliderToBoneFrame = frame;
                }

                var boundsCentre = c.Capsule.bounds.center;
                var dBounds = Vector3.Distance(boundsCentre, centre);
                if (dBounds > _syncMaxPhysicsBoundsToBone)
                {
                    _syncMaxPhysicsBoundsToBone = dBounds;
                    _syncMaxPhysicsBoundsToBoneFrame = frame;
                }

                var handle = c.Collider.Handle;
                var obiCentre = Vector3.zero;
                var obiAabbCentre = Vector3.zero;
                if (handle != null && handle.index >= 0 && world.colliderTransforms != null && world.colliderAabbs != null)
                {
                    var translation = world.colliderTransforms[handle.index].translation;
                    obiCentre = new Vector3(translation.x, translation.y, translation.z);
                    var aabb = world.colliderAabbs[handle.index].center;
                    obiAabbCentre = new Vector3(aabb.x, aabb.y, aabb.z);
                    var dObi = Vector3.Distance(obiCentre, centre);
                    if (dObi > _syncMaxObiWorldToBone)
                    {
                        _syncMaxObiWorldToBone = dObi;
                        _syncMaxObiWorldToBoneFrame = frame;
                    }

                    var dAabb = Vector3.Distance(obiAabbCentre, centre);
                    if (dAabb > _syncMaxObiAabbToBone)
                    {
                        _syncMaxObiAabbToBone = dAabb;
                        _syncMaxObiAabbToBoneFrame = frame;
                    }
                }

                if (_syncPrevValid)
                {
                    var previous = _syncPrevCentre[i];
                    var boneMove = Vector3.Distance(centre, previous);
                    if (boneMove > SyncMoveEpsilonM)
                    {
                        _syncMovedChecks++;
                        if (boneMove > _syncMaxMove)
                        {
                            _syncMaxMove = boneMove;
                            _syncMaxMoveFrame = frame;
                        }

                        // A stale copy would still hold the previous frame's bone centre while
                        // the bone itself has moved: count it.
                        if (Vector3.Distance(obiCentre, previous) < SyncStaleEpsilonM
                            || Vector3.Distance(boundsCentre, previous) < SyncStaleEpsilonM)
                        {
                            _syncStaleReads++;
                        }
                    }
                }

                _syncPrevCentre[i] = centre;
            }

            for (var i = 0; i < _profileColliders.Count; i++)
            {
                var p = _profileColliders[i];
                if (!p.Valid || p.Object == null || p.Collider == null || p.Bone == null)
                {
                    continue;
                }

                Vector3 centre;
                if (p.Kind == "capsule")
                {
                    var head = p.Bone.TransformPoint(p.LocalHead);
                    var tail = p.Bone.TransformPoint(p.LocalTail);
                    if (Vector3.Distance(head, tail) < 1e-5f)
                    {
                        continue;
                    }

                    centre = (head + tail) * 0.5f;
                }
                else
                {
                    centre = p.Bone.TransformPoint(p.LocalCenter);
                }

                _syncChecks++;
                _profileSyncChecks++;
                var dTransform = Vector3.Distance(p.Object.transform.position, centre);
                if (dTransform > _syncMaxColliderToBone)
                {
                    _syncMaxColliderToBone = dTransform;
                    _syncMaxColliderToBoneFrame = frame;
                }

                if (dTransform > _profileSyncMaxColliderToBone) _profileSyncMaxColliderToBone = dTransform;
                var boundsCentre = p.Kind == "capsule" ? p.Capsule.bounds.center : p.Box.bounds.center;
                var dBounds = Vector3.Distance(boundsCentre, centre);
                if (dBounds > _syncMaxPhysicsBoundsToBone)
                {
                    _syncMaxPhysicsBoundsToBone = dBounds;
                    _syncMaxPhysicsBoundsToBoneFrame = frame;
                }

                if (dBounds > _profileSyncMaxPhysicsBoundsToBone) _profileSyncMaxPhysicsBoundsToBone = dBounds;
                var handle = p.Collider.Handle;
                var obiCentre = Vector3.zero;
                if (handle != null && handle.index >= 0 && world.colliderTransforms != null && world.colliderAabbs != null)
                {
                    var translation = world.colliderTransforms[handle.index].translation;
                    obiCentre = new Vector3(translation.x, translation.y, translation.z);
                    var aabb = world.colliderAabbs[handle.index].center;
                    var obiAabbCentre = new Vector3(aabb.x, aabb.y, aabb.z);
                    var dObi = Vector3.Distance(obiCentre, centre);
                    if (dObi > _syncMaxObiWorldToBone)
                    {
                        _syncMaxObiWorldToBone = dObi;
                        _syncMaxObiWorldToBoneFrame = frame;
                    }

                    if (dObi > _profileSyncMaxObiWorldToBone) _profileSyncMaxObiWorldToBone = dObi;
                    var dAabb = Vector3.Distance(obiAabbCentre, centre);
                    if (dAabb > _syncMaxObiAabbToBone)
                    {
                        _syncMaxObiAabbToBone = dAabb;
                        _syncMaxObiAabbToBoneFrame = frame;
                    }

                    if (dAabb > _profileSyncMaxObiAabbToBone) _profileSyncMaxObiAabbToBone = dAabb;
                }

                if (_profileSyncPrevValid)
                {
                    var previous = _profilePrevCentre[i];
                    var boneMove = Vector3.Distance(centre, previous);
                    if (boneMove > SyncMoveEpsilonM)
                    {
                        _syncMovedChecks++;
                        if (boneMove > _syncMaxMove)
                        {
                            _syncMaxMove = boneMove;
                            _syncMaxMoveFrame = frame;
                        }

                        if (Vector3.Distance(obiCentre, previous) < SyncStaleEpsilonM
                            || Vector3.Distance(boundsCentre, previous) < SyncStaleEpsilonM)
                        {
                            _syncStaleReads++;
                            _profileSyncStaleReads++;
                        }
                    }
                }

                _profilePrevCentre[i] = centre;
            }

            _profileSyncPrevValid = true;
            _syncPrevValid = true;
        }

        private void InitialiseParticles()
        {
            UpdateBoneDeform();
            for (var i = 0; i < _particleCount; i++)
            {
                var target = RigidTarget(i);
                // A particle that starts below the floor plane (the seated pose's rigid skinned hem
                // reaches 0.18 m below it) would sit inside the 0.2 m thick floor box below its
                // mid-plane and be pushed out of its bottom face during the first steps; start it on
                // the floor plane (particle radius + collider thickness) instead.
                var floorStandoff = ParticleCollisionRadiusM + ColliderThicknessM;
                if (target.y < floorStandoff)
                {
                    target.y = floorStandoff;
                }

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
            var warmupStart = Stopwatch.GetTimestamp();
            for (var i = 0; i < WarmupSteps; i++)
            {
                for (var pass = 0; pass < ContactPasses; pass++)
                {
                    _solver.StartSimulation(StepSeconds / ContactPasses, 1);
                    _solver.CompleteSimulation();
                }

                if (i == 0)
                {
                    // T-001333 behaviour map: the solver's merge re-creates the distance and
                    // bending groups from the actor-wide properties, so the per-constraint weights
                    // are written to the solver's merged batches after the first step.
                    ApplyBehaviourMapToSolverBatches();
                }

                _solverSteps += Substeps;
            }

            _solveWarmupMs = (Stopwatch.GetTimestamp() - warmupStart) * 1000.0 / Stopwatch.Frequency;
            _solveWarmupStepsMeasured = WarmupSteps;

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

        /// <summary>
        /// Skin-constraint radius of the scheduled post-obstacle restore for one clip frame:
        /// SkinRadiusM outside the window, a triangular ramp from SkinRadiusM down to
        /// SkirtCloth.SkinRadiusRestoreMinM at the window's midpoint and back to SkinRadiusM over
        /// SkirtCloth.SkinRadiusRestoreFrames frames. The global SkinRadiusM is never changed, so a
        /// clip with no window (the lying drape) keeps the loose radius.
        /// </summary>
        private float SkinRadiusForFrame(int frame)
        {
            var frames = SkirtCloth.SkinRadiusRestoreFrames;
            var start = SkirtCloth.SkinRadiusRestoreStart;
            if (frames <= 0 || start < 0 || frame < start || frame >= start + frames)
            {
                return SkinRadiusValue;
            }

            var t = frames > 1 ? (frame - start) / (float)(frames - 1) : 0.5f;
            var phase = 1f - Mathf.Abs(2f * t - 1f);
            var eased = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * phase);
            return Mathf.Lerp(SkinRadiusValue, SkirtCloth.SkinRadiusRestoreMinM, eased);
        }

        /// <summary>
        /// Applies the frame's skin-constraint radius to the blueprint's skin batch when it differs
        /// from the current value and marks the skin constraints dirty so the solver rebuilds them
        /// on the next StartSimulation (PushConstraints re-reads batch.skinRadiiBackstop).
        /// </summary>
        private void ApplySkinRadius(int frame)
        {
            if (_skinBatch == null)
            {
                return;
            }

            // The behaviour map (T-001333) sets a per-particle skin radius and compliance once in
            // ApplyBehaviourMapWeights; the global radius sweep (and the restore window) would
            // overwrite it, so the two are not combined.
            if (!string.IsNullOrEmpty(SkirtCloth.BehaviourMapMode) && !string.Equals(SkirtCloth.BehaviourMapMode, "off", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var radius = SkinRadiusForFrame(frame);
            var frames = SkirtCloth.SkinRadiusRestoreFrames;
            var start = SkirtCloth.SkinRadiusRestoreStart;
            if (frames > 0 && start >= 0 && frame >= start && frame < start + frames && radius < _skinRadiusRestoreAppliedMin)
            {
                _skinRadiusRestoreAppliedMin = radius;
                _skinRadiusRestoreAppliedMinFrame = frame;
            }

            if (Mathf.Abs(radius - _currentSkinRadius) < 1e-6f)
            {
                return;
            }

            for (var i = 0; i < _skinBatch.activeConstraintCount; i++)
            {
                _skinBatch.skinRadiiBackstop[i * 3] = radius;
            }

            _cloth.SetConstraintsDirty(Oni.ConstraintType.Skin);
            _currentSkinRadius = radius;
        }

        /// <summary>Advances the cloth one fixed clip step and records the frame's measurements.</summary>
        public void Step(int frame)
        {
            if (_disposed)
            {
                return;
            }

            ApplySkinRadius(frame);
            UpdateColliders(frame);
            if (!_initialised)
            {
                InitialiseParticles();
                if (WarmupSteps > 0)
                {
                    WarmUp();
                }

                _initialised = true;
                ReportClearance("settled");
            }

            UpdateRegionSticking(frame);

            var solveStart = Stopwatch.GetTimestamp();
            for (var pass = 0; pass < ContactPasses; pass++)
            {
                _solver.StartSimulation(StepSeconds / ContactPasses, 1);
                _solver.CompleteSimulation();
            }

            RecordSolveTime(frame, (Stopwatch.GetTimestamp() - solveStart) * 1000.0 / Stopwatch.Frequency);
            _solverSteps += Substeps;

            // Particle-particle contacts of the step (self collision): the burst solver's
            // particle grid only creates them for pairs whose phases both carry SelfCollide.
            _particleContacts = _solver.particleContactCount;
            if (_particleContacts > 0)
            {
                _particleContactFrames++;
                if (_particleContacts > _particleContactsMax)
                {
                    _particleContactsMax = _particleContacts;
                }
            }

            Measure(frame);
        }

        /// <summary>Records the wall time of one cloth solve (StartSimulation + CompleteSimulation) for the cost report.</summary>
        private void RecordSolveTime(int frame, double milliseconds)
        {
            _solveFrames++;
            _solveTotalMs += milliseconds;
            if (milliseconds < _solveMinMs)
            {
                _solveMinMs = milliseconds;
                _solveMinMsFrame = frame;
            }

            if (milliseconds > _solveMaxMs)
            {
                _solveMaxMs = milliseconds;
                _solveMaxMsFrame = frame;
            }
        }

        /// <summary>Records the hem ring's mean lift above the rigid skinned hem, its mean radial change toward the hips vertical axis and its displacement from the skinned hem each frame (positive lift = hem above its skinned height; negative radial change = pulled inward).</summary>
        private void MeasureHem(int frame)
        {
            if (_hemParticles.Length == 0)
            {
                return;
            }

            var hipsPosition = _hips.position;
            var liftSum = 0f;
            var radialSum = 0f;
            var displacementSum = 0f;
            var displacementMax = 0f;
            for (var k = 0; k < _hemParticles.Length; k++)
            {
                var i = _hemParticles[k];
                var pos = _solver.positions[_solverIndex[i]];
                var p = new Vector3(pos.x, pos.y, pos.z);
                var rigid = RigidTarget(i);
                liftSum += p.y - rigid.y;
                var radius = new Vector2(p.x - hipsPosition.x, p.z - hipsPosition.z).magnitude;
                var rigidRadius = new Vector2(rigid.x - hipsPosition.x, rigid.z - hipsPosition.z).magnitude;
                radialSum += radius - rigidRadius;
                var displacement = Vector3.Distance(p, rigid);
                displacementSum += displacement;
                if (displacement > displacementMax)
                {
                    displacementMax = displacement;
                }
            }

            _hemMeanLiftByFrame.Add(liftSum / _hemParticles.Length);
            _hemMeanRadialChangeByFrame.Add(radialSum / _hemParticles.Length);
            _hemMeanDisplacementByFrame.Add(displacementSum / _hemParticles.Length);
            _hemMaxDisplacementByFrame.Add(displacementMax);
        }

        private void Measure(int frame)
        {
            UpdateBoneDeform();
            var frameOverlap = false;
            var frameHandOverlap = false;
            var frameFreeHandOverlap = false;
            var framePropOverlap = false;
            var frameLapContact = 0;
            var frameFloorContact = 0;
            var frameFreeParticles = 0;
            _frameSqueezedParticles = 0;
            _frameSqueezedPinnedParticles = 0;
            var hipsHeight = _hips.position.y;
            var chestHeight = _chest != null ? _chest.position.y : hipsHeight;
            var lying = hipsHeight < LyingHeightM && chestHeight < LyingHeightM;
            if (lying)
            {
                _lyingFrames++;
                if (_lyingFirstFrame < 0)
                {
                    _lyingFirstFrame = frame;
                }

                _lyingLastFrame = frame;
            }

            MeasureHem(frame);
            for (var i = 0; i < _particleCount; i++)
            {
                var pos = _solver.positions[_solverIndex[i]];
                var p = new Vector3(pos.x, pos.y, pos.z);
                if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z)
                    || float.IsInfinity(p.x) || float.IsInfinity(p.y) || float.IsInfinity(p.z))
                {
                    _nonFiniteSamples++;
                    continue;
                }

                _minParticleHeight = Mathf.Min(_minParticleHeight, p.y);
                _maxParticleHeight = Mathf.Max(_maxParticleHeight, p.y);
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

                if (_isPinned[i])
                {
                    _waistbandDisplacementSamples++;
                    _waistbandSumDisplacement += displacement;
                    if (displacement > _waistbandMaxDisplacement)
                    {
                        _waistbandMaxDisplacement = displacement;
                    }

                    // T-001284 skin-relative pin offset: the pin target (the rest ring carried
                    // rigidly by the Hips bone) against the posed skinned (rigid) skirt position
                    // of the same particle, measured every frame. Measured, not changed: the pin
                    // still holds the Hips-relative rest offset.
                    var pinIndex = _pinIndex[i];
                    if (pinIndex >= 0 && _pinTargetGo != null)
                    {
                        var pinTarget = _pinTargetGo.transform.TransformPoint(_pinOffsets[pinIndex]);
                        var pinSkinOffset = Vector3.Distance(pinTarget, rigid);
                        _pinSkinOffsetSamples++;
                        _pinSkinOffsetSum += pinSkinOffset;
                        if (pinSkinOffset > _pinSkinOffsetMax)
                        {
                            _pinSkinOffsetMax = pinSkinOffset;
                            _pinSkinOffsetWorstFrame = frame;
                            _pinSkinOffsetWorstParticle = i;
                        }
                    }
                }

                var overlapColliders = 0;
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
                        overlapColliders++;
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
                            if (clearance <= -0.001f) _overlapFreeDeeperThan1mm++;
                            if (clearance <= -0.01f) _overlapFreeDeeperThan1cm++;
                            if (clearance <= -0.02f) _overlapFreeDeeperThan2cm++;
                            if (clearance < _worstFreeOverlapClearance)
                            {
                                _worstFreeOverlapClearance = clearance;
                                _worstFreeOverlapFrame = frame;
                                _worstFreeOverlapParticle = i;
                                _worstFreeOverlapCollider = c;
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

                if (overlapColliders >= 2)
                {
                    _frameSqueezedParticles++;
                    if (_isPinned[i])
                    {
                        _frameSqueezedPinnedParticles++;
                    }
                }

                for (var h = 0; h < _handProbes.Count; h++)
                {
                    var probe = _handProbes[h];
                    var handDistance = probe.Length < 1e-5f
                        ? Vector3.Distance(p, probe.HeadWorld)
                        : DistanceToSegment(p, probe.HeadWorld, probe.TailWorld);
                    var depth = probe.Radius - handDistance;
                    if (depth > 0f)
                    {
                        _handOverlapSamples++;
                        if (probe.Name.StartsWith("left", StringComparison.Ordinal))
                        {
                            _handOverlapLeftSamples++;
                        }
                        else
                        {
                            _handOverlapRightSamples++;
                        }

                        if (_isPinned[i])
                        {
                            _handOverlapPinnedSamples++;
                        }
                        else
                        {
                            _handOverlapFreeSamples++;
                            frameFreeHandOverlap = true;
                            if (depth > _worstFreeHandOverlapDepth)
                            {
                                _worstFreeHandOverlapDepth = depth;
                                _worstFreeHandOverlapFrame = frame;
                                _worstFreeHandOverlapParticle = i;
                                _worstFreeHandOverlapHand = probe.Name;
                            }
                        }

                        if (depth > _worstHandOverlapDepth)
                        {
                            _worstHandOverlapDepth = depth;
                            _worstHandOverlapFrame = frame;
                            _worstHandOverlapParticle = i;
                            _worstHandOverlapHand = probe.Name;
                        }

                        frameHandOverlap = true;
                    }
                }

                // Prop and floor obstacles: the particle sphere against the obstacle box
                // (clearance = signed distance to the box minus the particle radius; negative =
                // overlap, depth = -clearance).
                for (var o = 0; o < _obstacles.Count; o++)
                {
                    var obstacle = _obstacles[o];
                    if (!obstacle.Active)
                    {
                        continue;
                    }

                    var signedDistance = SignedDistanceToBox(p, obstacle.Box);
                    var clearance = signedDistance - _particleRadius[i];
                    if (clearance <= PropNearThresholdM)
                    {
                        _propNearSamples++;
                    }

                    if (clearance < 0f)
                    {
                        _propOverlapSamples++;
                        _propOverlapsByCollider[o]++;
                        if (_isPinned[i])
                        {
                            _propOverlapPinnedSamples++;
                            if (-clearance > _worstPinnedPropOverlapDepth)
                            {
                                _worstPinnedPropOverlapDepth = -clearance;
                                _worstPinnedPropOverlapFrame = frame;
                            }
                        }
                        else
                        {
                            _propOverlapFreeSamples++;
                            if (clearance <= -0.001f) _propOverlapFreeDeeperThan1mm++;
                            if (clearance <= -0.01f) _propOverlapFreeDeeperThan1cm++;
                            if (-clearance > _worstFreePropOverlapDepth)
                            {
                                _worstFreePropOverlapDepth = -clearance;
                                _worstFreePropOverlapFrame = frame;
                                _worstFreePropOverlapParticle = i;
                                _worstFreePropOverlapCollider = o;
                            }
                        }

                        framePropOverlap = true;
                        var depth = -clearance;
                        if (depth > _worstPropOverlapDepth)
                        {
                            _worstPropOverlapDepth = depth;
                            _worstPropOverlapFrame = frame;
                            _worstPropOverlapParticle = i;
                            _worstPropOverlapCollider = o;
                        }
                    }
                }

                if (!_isPinned[i])
                {
                    var lapDistance = float.PositiveInfinity;
                    for (var l = 0; l < _lapColliders.Count; l++)
                    {
                        var thigh = _colliders[_lapColliders[l]];
                        if (thigh.Length < 1e-5f)
                        {
                            continue;
                        }

                        var distance = DistanceToSegment(p, thigh.HeadWorld, thigh.TailWorld) - (thigh.Radius + _particleRadius[i]);
                        if (distance < lapDistance)
                        {
                            lapDistance = distance;
                        }
                    }

                    frameFreeParticles++;
                    if (lapDistance <= LapContactThresholdM)
                    {
                        frameLapContact++;
                    }

                    if (Mathf.Abs(p.y - _particleRadius[i]) <= FloorContactThresholdM)
                    {
                        frameFloorContact++;
                    }
                }

                // Drape measurement over the clip's lying frames: every free particle's height
                // above the floor, its height against its rigid skinned height, lap contact (the
                // particle centre within 1 cm of a thigh capsule surface) and floor contact (the
                // particle sphere within 1 cm of the floor plane y = 0).
                if (lying && !_isPinned[i])
                {
                    var height = p.y;
                    _drapeSamples++;
                    _drapeHeightSum += height;
                    _drapeRigidHeightSum += rigid.y;
                    if (height > _drapeMaxHeight)
                    {
                        _drapeMaxHeight = height;
                    }

                    if (height < _drapeMinHeight)
                    {
                        _drapeMinHeight = height;
                    }

                    var lapDistance = float.PositiveInfinity;
                    for (var l = 0; l < _lapColliders.Count; l++)
                    {
                        var thigh = _colliders[_lapColliders[l]];
                        if (thigh.Length < 1e-5f)
                        {
                            continue;
                        }

                        var distance = DistanceToSegment(p, thigh.HeadWorld, thigh.TailWorld) - (thigh.Radius + _particleRadius[i]);
                        if (distance < lapDistance)
                        {
                            lapDistance = distance;
                        }
                    }

                    if (lapDistance <= LapContactThresholdM)
                    {
                        _drapeLapContactSamples++;
                    }

                    if (Mathf.Abs(height - _particleRadius[i]) <= FloorContactThresholdM)
                    {
                        _drapeFloorContactSamples++;
                    }
                }
            }

            _lapContactByFrame.Add(frameFreeParticles > 0 ? frameLapContact / (float)frameFreeParticles : 0f);
            _floorContactByFrame.Add(frameFreeParticles > 0 ? frameFloorContact / (float)frameFreeParticles : 0f);
            if (framePropOverlap)
            {
                _propOverlapFrames++;
                _propOverlapFrameList.Add(frame);
                if (_propOverlapFirstFrame < 0)
                {
                    _propOverlapFirstFrame = frame;
                }

                _propOverlapLastFrame = frame;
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

            if (frameHandOverlap)
            {
                _handOverlapFrames++;
                if (_handOverlapFirstFrame < 0)
                {
                    _handOverlapFirstFrame = frame;
                }

                _handOverlapLastFrame = frame;
            }

            if (frameFreeHandOverlap)
            {
                _handOverlapFreeFrames++;
            }

            MeasureConstraintDiagnostics(frame);
            MeasureMeshSurface(frame);
            MeasureBodyMesh(frame);
            MeasureAdjacentProxyGaps(frame);
            MeasureArmSweep(frame);
            for (var i = 0; i < _colliders.Count; i++)
            {
                _sweepPrevHead[i] = _colliders[i].HeadWorld;
                _sweepPrevTail[i] = _colliders[i].TailWorld;
            }

            _sweepPrevSet = true;
        }

        /// <summary>
        /// Fast-hand tunnelling check (T-001274): the swept-segment / edge test of the four arm-end
        /// capsules (hands and forearms) between frames. On a frame where an arm-end capsule axis
        /// passes within <see cref="ArmSweepNearM"/> of a cloth vertex, the capsule axis swept from
        /// its previous frame's segment (H0-T0) to this frame's segment (H1-T1) forms a quad
        /// (two triangles); every fine cloth triangle edge is tested for a segment-triangle
        /// intersection with it. Since the rig moves a collider once per clip frame (before the 12
        /// fixed substeps), the frame-to-frame sweep is the motion a substep could carry; a hit
        /// means the capsule axis swept across a cloth edge between two frames.
        /// </summary>
        private void MeasureArmSweep(int frame)
        {
            if (!_sweepPrevSet || _fineTriangles == null || _skirtDeformed == null)
            {
                return;
            }

            var frameNear = false;
            for (var i = 0; i < _colliders.Count; i++)
            {
                var armLimb = _armLimbOfCollider[i];
                if (armLimb < 0 || armLimb >= ArmEndColliderCount)
                {
                    continue;
                }

                var c = _colliders[i];
                if (c.Length < 1e-5f)
                {
                    continue;
                }

                var head0 = _sweepPrevHead[i];
                var tail0 = _sweepPrevTail[i];
                var head1 = c.HeadWorld;
                var tail1 = c.TailWorld;
                var isNear = false;
                for (var v = 0; v < _skirtDeformed.Length; v++)
                {
                    if (DistanceToSegment(_skirtDeformed[v], head1, tail1) <= ArmSweepNearM)
                    {
                        isNear = true;
                        break;
                    }
                }

                if (!isNear)
                {
                    continue;
                }

                frameNear = true;
                for (var t = 0; t + 2 < _fineTriangles.Length; t += 3)
                {
                    var a = _skirtDeformed[_fineTriangles[t]];
                    var b = _skirtDeformed[_fineTriangles[t + 1]];
                    var d = _skirtDeformed[_fineTriangles[t + 2]];
                    var crossed = false;
                    if (SegmentCrossesTriangle(a, b, head0, tail0, head1)
                        || SegmentCrossesTriangle(b, d, head0, tail0, head1)
                        || SegmentCrossesTriangle(d, a, head0, tail0, head1))
                    {
                        crossed = true;
                    }

                    if (SegmentCrossesTriangle(a, b, tail0, tail1, head1)
                        || SegmentCrossesTriangle(b, d, tail0, tail1, head1)
                        || SegmentCrossesTriangle(d, a, tail0, tail1, head1))
                    {
                        crossed = true;
                    }

                    _sweepEdgeTests += 6;
                    if (crossed)
                    {
                        _sweepCrossings++;
                        if (_sweepFirstCrossingFrame < 0)
                        {
                            _sweepFirstCrossingFrame = frame;
                            _sweepFirstCrossingCollider = c.Name;
                        }
                    }
                }
            }

            if (frameNear)
            {
                _sweepNearFrames++;
            }
        }

        /// <summary>Moller-Trumbore segment (P0-P1) against triangle (V0,V1,V2): true when the segment crosses the triangle.</summary>
        private static bool SegmentCrossesTriangle(Vector3 p0, Vector3 p1, Vector3 v0, Vector3 v1, Vector3 v2)
        {
            var dir = p1 - p0;
            var e1 = v1 - v0;
            var e2 = v2 - v0;
            var pvec = Vector3.Cross(dir, e2);
            var det = Vector3.Dot(e1, pvec);
            if (Mathf.Abs(det) < 1e-9f)
            {
                return false;
            }

            var inv = 1f / det;
            var tvec = p0 - v0;
            var u = Vector3.Dot(tvec, pvec) * inv;
            if (u < 0f || u > 1f)
            {
                return false;
            }

            var qvec = Vector3.Cross(tvec, e1);
            var v = Vector3.Dot(dir, qvec) * inv;
            if (v < 0f || u + v > 1f)
            {
                return false;
            }

            var t = Vector3.Dot(e2, qvec) * inv;
            return t >= 0f && t <= 1f;
        }

        private void CreateWaistbandPin()
        {
            _pinTargetGo = new GameObject("SkirtPinTarget");
            _pinTargetGo.transform.SetParent(_solverGo.transform, false);
            _pinTargetGo.transform.SetPositionAndRotation(_hips.position, _hips.rotation);
            _pinTargetGo.transform.localScale = _hips.lossyScale;
            var sphere = _pinTargetGo.AddComponent<SphereCollider>();
            sphere.radius = 0.001f;
            sphere.isTrigger = false;
            _pinTargetCollider = _pinTargetGo.AddComponent<ObiCollider>();
            _pinTargetCollider.Thickness = 0f;
            var handle = _pinTargetCollider.Handle;
            _pinTargetCollider.ForceUpdate();

            var pins = _cloth.GetConstraintsByType(Oni.ConstraintType.Pin) as ObiPinConstraintsData;
            if (pins == null)
            {
                throw new InvalidOperationException("the Obi skirt cloth actor has no pin constraints data");
            }

            _pinData = pins;
            _pinBatch = new ObiPinConstraintsBatch(pins);
            var targetToLocal = _pinTargetGo.transform.worldToLocalMatrix;
            for (var k = 0; k < _pinParticles.Length; k++)
            {
                var particle = _pinParticles[k];
                var offset = targetToLocal.MultiplyPoint3x4(_restPosition[particle]);
                // the same offset the measurement reads back (T-001284 skin-relative pin offset)
                _pinOffsets[k] = offset;
                _pinBatch.AddConstraint(
                    _solverIndex[particle],
                    _pinTargetCollider,
                    offset,
                    Quaternion.identity,
                    PinCompliance,
                    WaistbandPinRotationalCompliance,
                    false);
                _pinBatch.activeConstraintCount++;
            }

            // Behaviour-map soft-pin band (T-001333, experiment A): the particles above the
            // minimum pin weight just below the waistband ring get a softer pin on the same Hips
            // target, compliance PinCompliance / weight^2 (weight 1 at the ring, fading to inert
            // at the minimum weight). Off when the map is off (the array is empty).
            for (var k = 0; k < _behaviourPinParticles.Length; k++)
            {
                var particle = _behaviourPinParticles[k];
                var offset = targetToLocal.MultiplyPoint3x4(_restPosition[particle]);
                _behaviourPinOffsets[k] = offset;
                _pinBatch.AddConstraint(
                    _solverIndex[particle],
                    _pinTargetCollider,
                    offset,
                    Quaternion.identity,
                    _behaviourPinCompliance[k],
                    WaistbandPinRotationalCompliance,
                    false);
                _pinBatch.activeConstraintCount++;
            }

            pins.AddBatch(_pinBatch);
            _pinBatchIndex = pins.batches.IndexOf(_pinBatch);
            _cloth.SetConstraintsDirty(Oni.ConstraintType.Pin);

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH waistband hold: {0} dynamic pin constraints on the Hips bone ({1} ring + {2} behaviour-map soft pins), linear compliance {3:0.000}, rotational compliance {4:0.0} (off), particles keep their inverse mass (mean {5:0.0})",
                _pinBatch.activeConstraintCount,
                _pinParticles.Length,
                _behaviourPinParticles.Length,
                PinCompliance,
                WaistbandPinRotationalCompliance,
                MeanWaistbandInverseMass()));
        }

        private float MeanWaistbandInverseMass()
        {
            if (_pinParticles.Length == 0)
            {
                return 0f;
            }

            var sum = 0f;
            for (var k = 0; k < _pinParticles.Length; k++)
            {
                sum += _solver.invMasses[_solverIndex[_pinParticles[k]]];
            }

            return sum / _pinParticles.Length;
        }

        /// <summary>
        /// Measures the limb mesh at rest: for every limb bone, the vertices whose dominant skin
        /// weight is that bone (the way the forearm and hand radii were measured), their radial
        /// distance to the bone segment (median, p95, max), the axial parameter range and the
        /// radial max in 0.1 bins along the segment. The two thigh extents are also pooled into
        /// the thighMesh* fields. The waistband ring radius around the hips capsule axis is
        /// measured from the waistband vertices.
        /// </summary>
        private void MeasureLimbMeshExtents(Humanoid humanoid, bool[] waistband)
        {
            var sourceMesh = _skirt.renderer.sharedMesh;
            if (sourceMesh == null || humanoid == null)
            {
                return;
            }

            var vertices = sourceMesh.vertices;
            var weights = sourceMesh.boneWeights;
            var localToWorld = _skirt.renderer.transform.localToWorldMatrix;
            var world = new Vector3[vertices.Length];
            for (var v = 0; v < vertices.Length; v++)
            {
                world[v] = localToWorld.MultiplyPoint3x4(vertices[v]);
            }

            var dominant = new int[vertices.Length];
            for (var v = 0; v < vertices.Length; v++)
            {
                var w = weights[v];
                var best = -1;
                var bestWeight = 0f;
                if (w.weight0 > bestWeight) { bestWeight = w.weight0; best = w.boneIndex0; }
                if (w.weight1 > bestWeight) { bestWeight = w.weight1; best = w.boneIndex1; }
                if (w.weight2 > bestWeight) { bestWeight = w.weight2; best = w.boneIndex2; }
                if (w.weight3 > bestWeight) { bestWeight = w.weight3; best = w.boneIndex3; }
                dominant[v] = best;
            }

            // Kept for the T-001273 joint, palm and pelvis proxy measurement and the coverage check.
            _restWorldVertices = world;
            _restDominantBone = dominant;

            var hips = humanoid.GetBoneTransform(HumanBodyBones.Hips);
            var spine = humanoid.GetBoneTransform(HumanBodyBones.Spine);
            var leftUpperLeg = humanoid.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var rightUpperLeg = humanoid.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            var leftLowerLeg = humanoid.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            var rightLowerLeg = humanoid.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            var leftFoot = humanoid.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rightFoot = humanoid.GetBoneTransform(HumanBodyBones.RightFoot);
            var leftUpperArm = humanoid.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var rightUpperArm = humanoid.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var leftLowerArm = humanoid.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            var rightLowerArm = humanoid.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var leftHand = humanoid.GetBoneTransform(HumanBodyBones.LeftHand);
            var rightHand = humanoid.GetBoneTransform(HumanBodyBones.RightHand);

            AddLimbExtent("hips", hips, spine != null ? spine.position : Vector3.zero, spine != null, 0f, world, dominant);
            var thighPool = new List<float>();
            var leftThigh = AddLimbExtent("leftUpperLeg", leftUpperLeg, leftLowerLeg != null ? leftLowerLeg.position : Vector3.zero, leftLowerLeg != null, UpperLegHeadFraction, world, dominant, thighPool);
            var rightThigh = AddLimbExtent("rightUpperLeg", rightUpperLeg, rightLowerLeg != null ? rightLowerLeg.position : Vector3.zero, rightLowerLeg != null, UpperLegHeadFraction, world, dominant, thighPool);
            AddLimbExtent("leftLowerLeg", leftLowerLeg, leftFoot != null ? leftFoot.position : Vector3.zero, leftFoot != null, 0f, world, dominant);
            AddLimbExtent("rightLowerLeg", rightLowerLeg, rightFoot != null ? rightFoot.position : Vector3.zero, rightFoot != null, 0f, world, dominant);
            AddLimbExtent("leftUpperArm", leftUpperArm, leftLowerArm != null ? leftLowerArm.position : Vector3.zero, leftLowerArm != null, 0f, world, dominant);
            AddLimbExtent("rightUpperArm", rightUpperArm, rightLowerArm != null ? rightLowerArm.position : Vector3.zero, rightLowerArm != null, 0f, world, dominant);
            AddLimbExtent("leftForearm", leftLowerArm, leftHand != null ? leftHand.position : Vector3.zero, leftHand != null, 0f, world, dominant);
            AddLimbExtent("rightForearm", rightLowerArm, rightHand != null ? rightHand.position : Vector3.zero, rightHand != null, 0f, world, dominant);
            AddLimbExtent("leftHand", leftHand, HandTail(leftHand, humanoid.GetBoneTransform(HumanBodyBones.LeftMiddleProximal), leftLowerArm), leftHand != null, 0f, world, dominant);
            AddLimbExtent("rightHand", rightHand, HandTail(rightHand, humanoid.GetBoneTransform(HumanBodyBones.RightMiddleProximal), rightLowerArm), rightHand != null, 0f, world, dominant);

            if (thighPool.Count > 0)
            {
                thighPool.Sort();
                _thighMeshVertices = thighPool.Count;
                _thighMeshRadialMedian = thighPool[thighPool.Count / 2];
                _thighMeshRadialP95 = thighPool[Mathf.Clamp(Mathf.CeilToInt(0.95f * thighPool.Count) - 1, 0, thighPool.Count - 1)];
                _thighMeshRadialMax = thighPool[thighPool.Count - 1];
                _thighMeshRadialMaxCovered = Mathf.Max(leftThigh != null ? leftThigh.RadialMaxCovered : 0f, rightThigh != null ? rightThigh.RadialMaxCovered : 0f);
                _thighMeshTMin = Mathf.Min(leftThigh != null ? leftThigh.TMin : float.PositiveInfinity, rightThigh != null ? rightThigh.TMin : float.PositiveInfinity);
                _thighMeshTMax = Mathf.Max(leftThigh != null ? leftThigh.TMax : float.NegativeInfinity, rightThigh != null ? rightThigh.TMax : float.NegativeInfinity);
            }

            if (hips != null && spine != null)
            {
                var radii = new List<float>();
                for (var v = 0; v < waistband.Length; v++)
                {
                    if (!waistband[v])
                    {
                        continue;
                    }

                    var p = localToWorld.MultiplyPoint3x4(_skirtVertices[v]);
                    radii.Add(DistanceToSegment(p, hips.position, spine.position));
                }

                if (radii.Count > 0)
                {
                    radii.Sort();
                    _waistbandRingRadiusMin = radii[0];
                    _waistbandRingRadiusMedian = radii[radii.Count / 2];
                    _waistbandRingRadiusMax = radii[radii.Count - 1];
                }
            }

            // Distance from the waistband vertices to the two thigh segments at rest (the
            // clearance the thigh capsule radius must stay below so the ring is not swallowed).
            if (leftUpperLeg != null && leftLowerLeg != null && rightUpperLeg != null && rightLowerLeg != null)
            {
                var distances = new List<float>();
                for (var v = 0; v < waistband.Length; v++)
                {
                    if (!waistband[v])
                    {
                        continue;
                    }

                    var p = localToWorld.MultiplyPoint3x4(_skirtVertices[v]);
                    var dl = DistanceToSegment(p, leftUpperLeg.position, leftLowerLeg.position);
                    var dr = DistanceToSegment(p, rightUpperLeg.position, rightLowerLeg.position);
                    distances.Add(Mathf.Min(dl, dr));
                }

                if (distances.Count > 0)
                {
                    distances.Sort();
                    _waistbandThighMin = distances[0];
                    _waistbandThighMedian = distances[distances.Count / 2];
                }
            }
        }

        private Vector3 HandTail(Transform wrist, Transform end, Transform forearm)
        {
            if (wrist == null)
            {
                return Vector3.zero;
            }

            if (end != null)
            {
                return end.position;
            }

            var direction = forearm != null ? wrist.position - forearm.position : wrist.up;
            if (direction.sqrMagnitude < 1e-10f)
            {
                direction = wrist.up;
            }

            return wrist.position + direction.normalized * HandFallbackLength(wrist, forearm);
        }

        private LimbMeshExtent AddLimbExtent(string name, Transform head, Vector3 tailWorld, bool hasTail, float headFraction, Vector3[] world, int[] dominant, List<float> pool = null)
        {
            if (head == null || !hasTail)
            {
                return null;
            }

            var headIndex = Array.IndexOf(_skinBones, head);
            if (headIndex < 0)
            {
                return null;
            }

            var a = head.position;
            var ab = tailWorld - a;
            var lengthSq = ab.sqrMagnitude;
            if (lengthSq < 1e-12f)
            {
                return null;
            }

            var radial = new List<float>();
            var tMin = float.PositiveInfinity;
            var tMax = float.NegativeInfinity;
            var maxHead = 0f;
            var maxCovered = 0f;
            var bins = new float[10];
            for (var v = 0; v < world.Length; v++)
            {
                if (dominant[v] != headIndex)
                {
                    continue;
                }

                var p = world[v];
                var t = Vector3.Dot(p - a, ab) / lengthSq;
                var clamped = Mathf.Clamp01(t);
                var closest = a + ab * clamped;
                var r = Vector3.Distance(p, closest);
                radial.Add(r);
                pool?.Add(r);
                tMin = Mathf.Min(tMin, t);
                tMax = Mathf.Max(tMax, t);
                if (t < headFraction)
                {
                    maxHead = Mathf.Max(maxHead, r);
                }
                else
                {
                    maxCovered = Mathf.Max(maxCovered, r);
                }

                var bin = Mathf.Clamp(Mathf.FloorToInt(clamped * 10f), 0, 9);
                if (r > bins[bin])
                {
                    bins[bin] = r;
                }
            }

            if (radial.Count == 0)
            {
                return null;
            }

            radial.Sort();
            var extent = new LimbMeshExtent
            {
                Name = name,
                Vertices = radial.Count,
                RadialMedian = radial[radial.Count / 2],
                RadialP95 = radial[Mathf.Clamp(Mathf.CeilToInt(0.95f * radial.Count) - 1, 0, radial.Count - 1)],
                RadialMax = radial[radial.Count - 1],
                RadialMaxHead = maxHead,
                RadialMaxCovered = maxCovered,
                TMin = tMin,
                TMax = tMax,
                HeadFraction = headFraction,
                Profile = string.Join("/", Array.ConvertAll(bins, x => x.ToString("0.000", CultureInfo.InvariantCulture))),
            };
            _limbExtents.Add(extent);
            return extent;
        }

        /// <summary>Packs a triangle's three vertex indices (order-independent) into one key.</summary>
        private static long TriangleKey(int a, int b, int c)
        {
            if (a > b) { var t = a; a = b; b = t; }
            if (b > c) { var t = b; b = c; c = t; }
            if (a > b) { var t = a; a = b; b = t; }
            return ((long)a << 42) | ((long)b << 21) | (long)c;
        }

        /// <summary>Index of the barycentric lattice point (a, b) (a + b &lt;= order) in one triangle's lattice table.</summary>
        private static int LatticeIndex(int order, int a, int b)
        {
            return a * (2 * order + 3 - a) / 2 + b;
        }

        /// <summary>Number of lattice points of one source triangle at a subdivision order: (order + 1)(order + 2) / 2.</summary>
        private static int LatticePointCount(int order)
        {
            return (order + 1) * (order + 2) / 2;
        }

        /// <summary>Waistband mask of the source skirt vertices (hips skin weight at least WaistbandHipsWeight).</summary>
        private bool[] ComputeSourceWaistband(Mesh sourceMesh)
        {
            var weights = sourceMesh.boneWeights;
            var mask = new bool[sourceMesh.vertexCount];
            for (var v = 0; v < mask.Length; v++)
            {
                var w = weights[v];
                var hips = HipsWeight(w.boneIndex0, w.weight0) + HipsWeight(w.boneIndex1, w.weight1)
                           + HipsWeight(w.boneIndex2, w.weight2) + HipsWeight(w.boneIndex3, w.weight3);
                mask[v] = hips >= WaistbandHipsWeight;
            }

            return mask;
        }

        private struct BoneInfluenceWeight
        {
            public int Bone;
            public float Weight;
        }

        private static void AddBoneInfluence(List<BoneInfluenceWeight> list, int bone, float weight)
        {
            if (weight <= 0f || bone < 0)
            {
                return;
            }

            for (var i = 0; i < list.Count; i++)
            {
                if (list[i].Bone == bone)
                {
                    var item = list[i];
                    item.Weight += weight;
                    list[i] = item;
                    return;
                }
            }

            list.Add(new BoneInfluenceWeight { Bone = bone, Weight = weight });
        }

        private static BoneWeight TopFourBoneWeight(List<BoneInfluenceWeight> list)
        {
            list.Sort((x, y) => x.Weight != y.Weight ? y.Weight.CompareTo(x.Weight) : x.Bone.CompareTo(y.Bone));
            var result = new BoneWeight();
            var count = Mathf.Min(4, list.Count);
            var sum = 0f;
            for (var i = 0; i < count; i++)
            {
                sum += list[i].Weight;
            }

            if (sum <= 0f)
            {
                return result;
            }

            for (var i = 0; i < count; i++)
            {
                var w = list[i].Weight / sum;
                switch (i)
                {
                    case 0: result.boneIndex0 = list[i].Bone; result.weight0 = w; break;
                    case 1: result.boneIndex1 = list[i].Bone; result.weight1 = w; break;
                    case 2: result.boneIndex2 = list[i].Bone; result.weight2 = w; break;
                    default: result.boneIndex3 = list[i].Bone; result.weight3 = w; break;
                }
            }

            return result;
        }

        /// <summary>
        /// Uniformly subdivides the source skirt mesh into a barycentric lattice of the given order:
        /// every source triangle becomes order^2 fine triangles with edges order times shorter.
        /// The source vertices keep their indices (0 .. source.vertexCount - 1) so the 138 skirt
        /// vertices of the world snapshot mesh map straight onto them; edge points are shared by
        /// the two triangles on an edge through an edge table. Normals, tangents, UVs and bone
        /// weights are blended linearly (bone weights reduced to the four heaviest influences) and
        /// the skin bind poses are copied unchanged. <paramref name="pinVertex"/> is true for the
        /// fine vertices whose contributing source vertices are all waistband vertices (the
        /// subdivided waistband ring: the ring corners and the lattice points along the ring
        /// edges); <paramref name="ringVertex"/> is true for the source waistband vertices only
        /// (the ring-radius measurement). <paramref name="latticeVertex"/> is indexed by
        /// source triangle (t) and lattice point (LatticeIndex(order, a, b)) and holds the fine
        /// vertex index of every lattice point.
        /// </summary>
        private Mesh SubdivideSkirtMesh(
            Mesh source,
            int order,
            bool[] sourceWaistband,
            out bool[] pinVertex,
            out bool[] ringVertex,
            out int[] latticeVertex,
            out int[] fineTriangles,
            out Vector3[] fineNormals,
            out Vector4[] fineTangents,
            out Vector2[] fineUv)
        {
            var srcVerts = source.vertices;
            var srcNormals = source.normals;
            var srcTangents = source.tangents;
            var srcUv = source.uv;
            var srcWeights = source.boneWeights;
            var srcTris = source.triangles;
            var S = srcVerts.Length;
            var sourceTriCount = srcTris.Length / 3;
            var perLattice = LatticePointCount(order);
            var hasNormals = srcNormals != null && srcNormals.Length == S;
            var hasTangents = srcTangents != null && srcTangents.Length == S;
            var hasUv = srcUv != null && srcUv.Length == S;
            var hasWeights = srcWeights != null && srcWeights.Length == S;

            var capacity = S + sourceTriCount * perLattice;
            var verts = new List<Vector3>(capacity);
            var normalsList = new List<Vector3>(capacity);
            var tangentsList = new List<Vector4>(capacity);
            var uvList = new List<Vector2>(capacity);
            var weightsList = new List<BoneWeight>(capacity);
            var pinList = new List<bool>(capacity);
            var ringList = new List<bool>(capacity);
            for (var v = 0; v < S; v++)
            {
                verts.Add(srcVerts[v]);
                normalsList.Add(hasNormals ? srcNormals[v] : Vector3.up);
                tangentsList.Add(hasTangents ? srcTangents[v] : new Vector4(1f, 0f, 0f, 1f));
                uvList.Add(hasUv ? srcUv[v] : Vector2.zero);
                weightsList.Add(hasWeights ? srcWeights[v] : new BoneWeight());
                pinList.Add(sourceWaistband[v]);
                ringList.Add(sourceWaistband[v]);
            }

            int AddBlended(int[] idx, float[] w, int count)
            {
                var pos = Vector3.zero;
                var nrm = Vector3.zero;
                var tan = Vector3.zero;
                var tanW = 0f;
                var uv = Vector2.zero;
                var pin = true;
                var influences = new List<BoneInfluenceWeight>(12);
                for (var i = 0; i < count; i++)
                {
                    if (w[i] <= 0f)
                    {
                        continue;
                    }

                    var si = idx[i];
                    pos += srcVerts[si] * w[i];
                    if (hasNormals)
                    {
                        nrm += srcNormals[si] * w[i];
                    }

                    if (hasTangents)
                    {
                        tan += new Vector3(srcTangents[si].x, srcTangents[si].y, srcTangents[si].z) * w[i];
                        tanW += srcTangents[si].w * w[i];
                    }

                    if (hasUv)
                    {
                        uv += srcUv[si] * w[i];
                    }

                    if (hasWeights)
                    {
                        var bw = srcWeights[si];
                        AddBoneInfluence(influences, bw.boneIndex0, bw.weight0 * w[i]);
                        AddBoneInfluence(influences, bw.boneIndex1, bw.weight1 * w[i]);
                        AddBoneInfluence(influences, bw.boneIndex2, bw.weight2 * w[i]);
                        AddBoneInfluence(influences, bw.boneIndex3, bw.weight3 * w[i]);
                    }

                    if (!sourceWaistband[si])
                    {
                        pin = false;
                    }
                }

                verts.Add(pos);
                normalsList.Add(hasNormals && nrm.sqrMagnitude > 1e-12f ? nrm.normalized : Vector3.up);
                tangentsList.Add(hasTangents && tan.sqrMagnitude > 1e-12f
                    ? new Vector4(tan.normalized.x, tan.normalized.y, tan.normalized.z, tanW >= 0f ? 1f : -1f)
                    : new Vector4(1f, 0f, 0f, 1f));
                uvList.Add(uv);
                weightsList.Add(TopFourBoneWeight(influences));
                pinList.Add(pin);
                ringList.Add(false);
                return verts.Count - 1;
            }

            var edgeTable = new Dictionary<long, int[]>();
            int EdgeVertex(int u, int v, float weightOfV)
            {
                var lo = Math.Min(u, v);
                var hi = Math.Max(u, v);
                var key = ((long)lo << 32) | (uint)hi;
                if (!edgeTable.TryGetValue(key, out var pts))
                {
                    pts = new int[order - 1];
                    for (var i = 1; i < order; i++)
                    {
                        var t = i / (float)order;
                        pts[i - 1] = AddBlended(new[] { lo, hi }, new[] { 1f - t, t }, 2);
                    }

                    edgeTable.Add(key, pts);
                }

                var tFromLo = u == lo ? weightOfV : 1f - weightOfV;
                var s = Mathf.Clamp(Mathf.RoundToInt(tFromLo * order), 1, order - 1);
                return pts[s - 1];
            }

            latticeVertex = new int[sourceTriCount * perLattice];
            var tris = new List<int>(sourceTriCount * order * order * 3);
            for (var t = 0; t < sourceTriCount; t++)
            {
                var v0 = srcTris[t * 3];
                var v1 = srcTris[t * 3 + 1];
                var v2 = srcTris[t * 3 + 2];
                var latticeBase = t * perLattice;
                for (var a = 0; a <= order; a++)
                {
                    for (var b = 0; b <= order - a; b++)
                    {
                        int fv;
                        if (a == order)
                        {
                            fv = v0;
                        }
                        else if (b == order)
                        {
                            fv = v1;
                        }
                        else if (a + b == 0)
                        {
                            fv = v2;
                        }
                        else if (a + b == order)
                        {
                            fv = EdgeVertex(v0, v1, b / (float)order);
                        }
                        else if (b == 0)
                        {
                            fv = EdgeVertex(v0, v2, (order - a) / (float)order);
                        }
                        else if (a == 0)
                        {
                            fv = EdgeVertex(v1, v2, (order - b) / (float)order);
                        }
                        else
                        {
                            fv = AddBlended(
                                new[] { v0, v1, v2 },
                                new[] { a / (float)order, b / (float)order, (order - a - b) / (float)order },
                                3);
                        }

                        latticeVertex[latticeBase + LatticeIndex(order, a, b)] = fv;
                    }
                }

                for (var a = 0; a < order; a++)
                {
                    for (var b = 0; b < order - a; b++)
                    {
                        var i00 = latticeVertex[latticeBase + LatticeIndex(order, a, b)];
                        var i10 = latticeVertex[latticeBase + LatticeIndex(order, a + 1, b)];
                        var i01 = latticeVertex[latticeBase + LatticeIndex(order, a, b + 1)];
                        tris.Add(i00);
                        tris.Add(i10);
                        tris.Add(i01);
                        if (a + b <= order - 2)
                        {
                            var i11 = latticeVertex[latticeBase + LatticeIndex(order, a + 1, b + 1)];
                            tris.Add(i10);
                            tris.Add(i11);
                            tris.Add(i01);
                        }
                    }
                }
            }

            pinVertex = pinList.ToArray();
            ringVertex = ringList.ToArray();
            fineTriangles = tris.ToArray();
            fineNormals = normalsList.ToArray();
            fineTangents = tangentsList.ToArray();
            fineUv = uvList.ToArray();

            var mesh = new Mesh { name = source.name + "_sub" + order };
            mesh.SetVertices(verts);
            if (hasNormals)
            {
                mesh.SetNormals(normalsList);
            }

            if (hasTangents)
            {
                mesh.SetTangents(tangentsList);
            }

            if (hasUv)
            {
                mesh.SetUVs(0, uvList);
            }

            if (hasWeights)
            {
                mesh.boneWeights = weightsList.ToArray();
            }

            mesh.bindposes = source.bindposes;
            mesh.subMeshCount = 1;
            mesh.SetTriangles(fineTriangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildSurfaceSamples()
        {
            // The metric lattice is defined on the SOURCE skirt triangles (8 subdivisions, 45
            // lattice points per source triangle, 220 source triangles: 9900 samples per frame,
            // exactly the lattice the coarse-mesh metric used) and each lattice point is located
            // in the subdivided cloth surface: the fine sub-triangle that contains it and its
            // barycentric weights inside that sub-triangle. The sample counts before and after
            // the subdivision are therefore directly comparable.
            var sourceTriangles = _sourceTriangles;
            var triangleCount = sourceTriangles.Length / 3;
            var n = MeshSurfaceSubdivisions;
            var perTriangle = (n + 1) * (n + 2) / 2;
            var count = triangleCount * perTriangle;
            _surfaceTriV0 = new int[count];
            _surfaceTriV1 = new int[count];
            _surfaceTriV2 = new int[count];
            _surfaceBary = new Vector3[count];
            _surfacePinned = new bool[count];

            var order = ClothMeshSubdivision;
            var perLattice = LatticePointCount(order);
            var cells = new int[order * order * 6];
            var cellCount = 0;
            for (var a = 0; a < order; a++)
            {
                for (var b = 0; b < order - a; b++)
                {
                    cells[cellCount * 6 + 0] = a;
                    cells[cellCount * 6 + 1] = b;
                    cells[cellCount * 6 + 2] = a + 1;
                    cells[cellCount * 6 + 3] = b;
                    cells[cellCount * 6 + 4] = a;
                    cells[cellCount * 6 + 5] = b + 1;
                    cellCount++;
                    if (a + b <= order - 2)
                    {
                        cells[cellCount * 6 + 0] = a + 1;
                        cells[cellCount * 6 + 1] = b;
                        cells[cellCount * 6 + 2] = a + 1;
                        cells[cellCount * 6 + 3] = b + 1;
                        cells[cellCount * 6 + 4] = a;
                        cells[cellCount * 6 + 5] = b + 1;
                        cellCount++;
                    }
                }
            }

            var s = 0;
            var tri0 = 0;
            var tri1 = 0;
            var tri2 = 0;
            var tri3 = 0;
            for (var t = 0; t < triangleCount; t++)
            {
                var v0 = sourceTriangles[t * 3];
                var v1 = sourceTriangles[t * 3 + 1];
                var v2 = sourceTriangles[t * 3 + 2];
                var waistbandVertices = (_sourceWaistband[v0] ? 1 : 0) + (_sourceWaistband[v1] ? 1 : 0) + (_sourceWaistband[v2] ? 1 : 0);
                if (waistbandVertices == 0) tri0++;
                else if (waistbandVertices == 1) tri1++;
                else if (waistbandVertices == 2) tri2++;
                else tri3++;
                var trianglePinned = waistbandVertices > 0;
                var latticeBase = t * perLattice;
                for (var i = 0; i <= n; i++)
                {
                    for (var j = 0; j <= n - i; j++)
                    {
                        var la = i / (float)n * order;
                        var lb = j / (float)n * order;
                        var chosen = 0;
                        var w0 = i / (float)n;
                        var w1 = j / (float)n;
                        var w2 = 1f - w0 - w1;
                        for (var c = 0; c < cellCount; c++)
                        {
                            var p0x = cells[c * 6 + 0];
                            var p0y = cells[c * 6 + 1];
                            var p1x = cells[c * 6 + 2];
                            var p1y = cells[c * 6 + 3];
                            var p2x = cells[c * 6 + 4];
                            var p2y = cells[c * 6 + 5];
                            var det = (p1y - p2y) * (p0x - p2x) + (p2x - p1x) * (p0y - p2y);
                            if (Mathf.Abs(det) < 1e-9f)
                            {
                                continue;
                            }

                            var bw0 = ((p1y - p2y) * (la - p2x) + (p2x - p1x) * (lb - p2y)) / det;
                            var bw1 = ((p2y - p0y) * (la - p2x) + (p0x - p2x) * (lb - p2y)) / det;
                            var bw2 = 1f - bw0 - bw1;
                            if (bw0 < -1e-4f || bw1 < -1e-4f || bw2 < -1e-4f)
                            {
                                continue;
                            }

                            chosen = c;
                            bw0 = Mathf.Max(0f, bw0);
                            bw1 = Mathf.Max(0f, bw1);
                            bw2 = Mathf.Max(0f, bw2);
                            var sum = bw0 + bw1 + bw2;
                            w0 = bw0 / sum;
                            w1 = bw1 / sum;
                            w2 = bw2 / sum;
                            break;
                        }

                        var cellBase = chosen * 6;
                        _surfaceTriV0[s] = _sourceLatticeVertex[latticeBase + LatticeIndex(order, cells[cellBase + 0], cells[cellBase + 1])];
                        _surfaceTriV1[s] = _sourceLatticeVertex[latticeBase + LatticeIndex(order, cells[cellBase + 2], cells[cellBase + 3])];
                        _surfaceTriV2[s] = _sourceLatticeVertex[latticeBase + LatticeIndex(order, cells[cellBase + 4], cells[cellBase + 5])];
                        _surfaceBary[s] = new Vector3(w0, w1, w2);
                        _surfacePinned[s] = trianglePinned;
                        s++;
                    }
                }
            }

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH mesh surface samples: {0} source triangles ({1} with no waistband vertex, {2} with one, {3} with two, {4} with three), {5} samples/triangle on the subdivided surface, {6} samples/frame; a sample is waistband (pinned) when its source triangle has a waistband vertex",
                triangleCount,
                tri0,
                tri1,
                tri2,
                tri3,
                perTriangle,
                s));

            var sourceEdges = new List<float>();
            for (var t = 0; t < triangleCount; t++)
            {
                var a = _sourceSkirtMesh.vertices[sourceTriangles[t * 3]];
                var b = _sourceSkirtMesh.vertices[sourceTriangles[t * 3 + 1]];
                var c = _sourceSkirtMesh.vertices[sourceTriangles[t * 3 + 2]];
                sourceEdges.Add(Vector3.Distance(a, b));
                sourceEdges.Add(Vector3.Distance(b, c));
                sourceEdges.Add(Vector3.Distance(c, a));
            }

            sourceEdges.Sort();
            var fineTriangles = _fineTriangles;
            var edgeLengths = new List<float>();
            for (var t = 0; t + 2 < fineTriangles.Length; t += 3)
            {
                var a = _skirtVertices[fineTriangles[t]];
                var b = _skirtVertices[fineTriangles[t + 1]];
                var c = _skirtVertices[fineTriangles[t + 2]];
                edgeLengths.Add(Vector3.Distance(a, b));
                edgeLengths.Add(Vector3.Distance(b, c));
                edgeLengths.Add(Vector3.Distance(c, a));
            }

            edgeLengths.Sort();
            _restEdgeMinM = edgeLengths[0];
            _restEdgeMedianM = edgeLengths[edgeLengths.Count / 2];
            _restEdgeMaxM = edgeLengths[edgeLengths.Count - 1];
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH skirt mesh edge lengths: source min {0:0.000} median {1:0.000} p95 {2:0.000} max {3:0.000} m; subdivided ({7} triangles) min {4:0.000} median {5:0.000} max {6:0.000} m; renderer lossy scale {8:0.000}/{9:0.000}/{10:0.000}",
                sourceEdges[0],
                sourceEdges[sourceEdges.Count / 2],
                sourceEdges[Mathf.Clamp(Mathf.CeilToInt(0.95f * sourceEdges.Count) - 1, 0, sourceEdges.Count - 1)],
                sourceEdges[sourceEdges.Count - 1],
                edgeLengths[0],
                edgeLengths[edgeLengths.Count / 2],
                edgeLengths[edgeLengths.Count - 1],
                fineTriangles.Length / 3,
                _skirt.renderer.transform.lossyScale.x,
                _skirt.renderer.transform.lossyScale.y,
                _skirt.renderer.transform.lossyScale.z));

            _surfaceSampleCount = s;
            _skirtDeformed = new Vector3[_skirtVertices.Length];
            _surfaceByCollider = new int[_colliders.Count];
            _surfaceMaxDepthByCollider = new float[_colliders.Count];
        }

        private void UpdateSkirtDeformation()
        {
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

                _skirtDeformed[v] = solverLocalToWorld.MultiplyPoint3x4(blended);
            }
        }

        /// <summary>
        /// Mesh-surface penetration: every barycentric sample of the rendered skirt triangles
        /// against every body capsule. A sample is inside a capsule when its distance to the
        /// capsule axis is below the capsule radius; depth = radius - distance. A sample is
        /// waistband (pinned) when its triangle has a waistband vertex (the band the hard pin
        /// held), else free.
        /// </summary>
        private void RecordStretch(int frame, int a, int b, float rest, float deformed)
        {
            _maxEdgeStretch = deformed / rest;
            _maxEdgeStretchFrame = frame;
            _maxStretchVertexA = a;
            _maxStretchVertexB = b;
            _maxStretchRest = rest;
            _maxStretchDeformed = deformed;
            _maxStretchPosA = _skirtDeformed[a];
            _maxStretchPosB = _skirtDeformed[b];
            _maxStretchPinnedA = _isPinned[VertexParticleIndex(a)];
            _maxStretchPinnedB = _isPinned[VertexParticleIndex(b)];
            _maxStretchClearanceA = NearestCollider(_maxStretchPosA, out _maxStretchColliderA);
            _maxStretchClearanceB = NearestCollider(_maxStretchPosB, out _maxStretchColliderB);
        }

        private float NearestCollider(Vector3 point, out string name)
        {
            var best = float.PositiveInfinity;
            var bestName = string.Empty;
            for (var c = 0; c < _colliders.Count; c++)
            {
                var collider = _colliders[c];
                if (collider.Length < 1e-5f)
                {
                    continue;
                }

                var clearance = DistanceToSegment(point, collider.HeadWorld, collider.TailWorld) - collider.Radius;
                if (clearance < best)
                {
                    best = clearance;
                    bestName = collider.Name;
                }
            }

            name = bestName;
            return best;
        }

        private void MeasureMeshSurface(int frame)
        {
            if (_surfaceSampleCount == 0)
            {
                return;
            }

            UpdateSkirtDeformation();
            var frameStretchOver15 = 0;
            var frameStretchOver2 = 0;
            for (var t = 0; t + 2 < _fineTriangles.Length; t += 3)
            {
                var fa = _fineTriangles[t];
                var fb = _fineTriangles[t + 1];
                var fc = _fineTriangles[t + 2];
                var restAb = Vector3.Distance(_skirtVertices[fa], _skirtVertices[fb]);
                var restBc = Vector3.Distance(_skirtVertices[fb], _skirtVertices[fc]);
                var restCa = Vector3.Distance(_skirtVertices[fc], _skirtVertices[fa]);
                var defAb = Vector3.Distance(_skirtDeformed[fa], _skirtDeformed[fb]);
                var defBc = Vector3.Distance(_skirtDeformed[fb], _skirtDeformed[fc]);
                var defCa = Vector3.Distance(_skirtDeformed[fc], _skirtDeformed[fa]);
                if (restAb > 1e-5f && defAb / restAb > _maxEdgeStretch)
                {
                    RecordStretch(frame, fa, fb, restAb, defAb);
                }

                if (restBc > 1e-5f && defBc / restBc > _maxEdgeStretch)
                {
                    RecordStretch(frame, fb, fc, restBc, defBc);
                }

                if (restCa > 1e-5f && defCa / restCa > _maxEdgeStretch)
                {
                    RecordStretch(frame, fc, fa, restCa, defCa);
                }

                if (restAb > 1e-5f)
                {
                    if (defAb > 1.5f * restAb) frameStretchOver15++;
                    if (defAb > 2f * restAb) frameStretchOver2++;
                }

                if (restBc > 1e-5f)
                {
                    if (defBc > 1.5f * restBc) frameStretchOver15++;
                    if (defBc > 2f * restBc) frameStretchOver2++;
                }

                if (restCa > 1e-5f)
                {
                    if (defCa > 1.5f * restCa) frameStretchOver15++;
                    if (defCa > 2f * restCa) frameStretchOver2++;
                }

                var maxDef = Mathf.Max(defAb, Mathf.Max(defBc, defCa));
                if (maxDef > _maxDeformedEdge)
                {
                    _maxDeformedEdge = maxDef;
                    _maxDeformedEdgeFrame = frame;
                }
            }

            if (_maxEdgeStretchFrame == frame)
            {
                _stretchCountOver15AtMax = frameStretchOver15;
                _stretchCountOver2AtMax = frameStretchOver2;
            }

            var frameOverlap = false;
            var frameFreeOverlap = false;
            var frameLimbSamples = new int[ArmLimbCount];
            var frameLimbPinned = new int[ArmLimbCount];
            var frameLimbMaxDepth = new float[ArmLimbCount];
            var frameLimbMaxSample = new int[ArmLimbCount];
            var frameLimbDeepestCollider = new int[ArmLimbCount];
            var frameLimbDeeperThan1cm = new int[ArmLimbCount];
            for (var limb = 0; limb < ArmLimbCount; limb++)
            {
                frameLimbMaxSample[limb] = -1;
                frameLimbDeepestCollider[limb] = -1;
            }
            var frameSqueezed = 0;
            var frameSqueezedPinned = 0;
            var frameArmMinClearance = float.PositiveInfinity;
            _frameDebugMaxDepth = 0f;
            _frameDebugMinClearance = float.PositiveInfinity;
            _frameProxyOverlapSamples = 0;
            _frameProxyPinnedSamples = 0;
            _frameProxyDeepestDepth = 0f;
            _frameProxyDeepestCollider = -1;
            _profileFrameAny = false;
            _frameSqueezedSamples = 0;
            _frameSqueezedPinnedSamples = 0;
            if (_debugCloth)
            {
                _frameMarkerPositions.Clear();
                _frameMarkerDepths.Clear();
                _frameMarkerPinned.Clear();
                _frameBodyMarkerPositions.Clear();
                _frameBodyMarkerDepths.Clear();
                _frameBodyMarkerPinned.Clear();
            }

            for (var s = 0; s < _surfaceSampleCount; s++)
            {
                var b = _surfaceBary[s];
                var p = _skirtDeformed[_surfaceTriV0[s]] * b.x
                        + _skirtDeformed[_surfaceTriV1[s]] * b.y
                        + _skirtDeformed[_surfaceTriV2[s]] * b.z;
                var pinned = _surfacePinned[s];
                var insideCount = 0;
                var armInside = false;
                var bodyInside = false;
                var sampleDepth = 0f;
                var sampleCollider = -1;
                for (var c = 0; c < _colliders.Count; c++)
                {
                    var collider = _colliders[c];
                    if (collider.Length < 1e-5f)
                    {
                        continue;
                    }

                    var distance = DistanceToSegment(p, collider.HeadWorld, collider.TailWorld);
                    var clearance = distance - collider.Radius;
                    if (clearance < _frameDebugMinClearance)
                    {
                        _frameDebugMinClearance = clearance;
                    }

                    if (clearance < 0f)
                    {
                        var frameDepth = -clearance;
                        if (frameDepth > _frameDebugMaxDepth)
                        {
                            _frameDebugMaxDepth = frameDepth;
                        }

                        if (frameDepth > sampleDepth)
                        {
                            sampleDepth = frameDepth;
                            sampleCollider = c;
                        }
                    }

                    var minLimb = _armLimbOfCollider[c];
                    if (minLimb >= 0 && minLimb < ArmEndColliderCount)
                    {
                        if (clearance < frameArmMinClearance)
                        {
                            frameArmMinClearance = clearance;
                        }

                        if (clearance < _armEndMinClearance)
                        {
                            _armEndMinClearance = clearance;
                            _armEndMinClearanceFrame = frame;
                            _armEndMinClearanceCollider = ArmLimbNames[minLimb];
                        }
                    }

                    _surfaceTests++;
                    if (clearance < _surfaceMinClearance)
                    {
                        _surfaceMinClearance = clearance;
                        _surfaceMinClearanceFrame = frame;
                        _surfaceMinClearanceCollider = c;
                    }

                    if (clearance >= 0f)
                    {
                        continue;
                    }

                    var depth = -clearance;
                    insideCount++;
                    var limb = _armLimbOfCollider[c];
                    if (limb >= 0)
                    {
                        armInside = true;
                        frameLimbSamples[limb]++;
                        if (pinned)
                        {
                            frameLimbPinned[limb]++;
                        }

                        if (depth > frameLimbMaxDepth[limb])
                        {
                            frameLimbMaxDepth[limb] = depth;
                            frameLimbMaxSample[limb] = s;
                            frameLimbDeepestCollider[limb] = c;
                        }

                        if (depth > 0.01f)
                        {
                            frameLimbDeeperThan1cm[limb]++;
                        }
                    }
                    else
                    {
                        bodyInside = true;
                    }

                    _surfaceOverlapSamples++;
                    _surfaceByCollider[c]++;
                    if (depth > _surfaceMaxDepthByCollider[c])
                    {
                        _surfaceMaxDepthByCollider[c] = depth;
                    }

                    if (pinned)
                    {
                        _surfacePinnedSamples++;
                        if (depth > 0.01f)
                        {
                            _surfacePinnedDeeperThan1cm++;
                        }

                        if (depth > _surfaceWorstPinnedDepth)
                        {
                            _surfaceWorstPinnedDepth = depth;
                            _surfaceWorstPinnedFrame = frame;
                            _surfaceWorstPinnedSample = s;
                            _surfaceWorstPinnedCollider = c;
                        }
                    }
                    else
                    {
                        _surfaceFreeSamples++;
                        frameFreeOverlap = true;
                        if (depth > 0.01f)
                        {
                            _surfaceFreeDeeperThan1cm++;
                        }

                        if (depth > _surfaceWorstFreeDepth)
                        {
                            _surfaceWorstFreeDepth = depth;
                            _surfaceWorstFreeFrame = frame;
                            _surfaceWorstFreeSample = s;
                            _surfaceWorstFreeCollider = c;
                        }
                    }

                    if (depth > 0.01f)
                    {
                        _surfaceDeeperThan1cm++;
                    }

                    if (depth > 0.02f)
                    {
                        _surfaceDeeperThan2cm++;
                    }

                    if (depth > _surfaceWorstDepth)
                    {
                        _surfaceWorstDepth = depth;
                        _surfaceWorstDepthFrame = frame;
                        _surfaceWorstDepthSample = s;
                        _surfaceWorstDepthCollider = c;
                        _surfaceWorstDepthPinned = pinned;
                    }

                    frameOverlap = true;
                }

                if (_profileColliders.Count > 0)
                {
                    for (var pc = 0; pc < _profileColliders.Count; pc++)
                    {
                        var pcollider = _profileColliders[pc];
                        if (!pcollider.Valid)
                        {
                            continue;
                        }

                        var clearance = ProfileSignedDistance(pcollider, p, true);
                        if (clearance >= 0f)
                        {
                            continue;
                        }

                        var depth = -clearance;
                        _profileSurfaceInside++;
                        if (pinned) _profileSurfaceInsidePinned++;
                        else _profileSurfaceInsideFree++;
                        _profileSurfaceByPrimitive[pc]++;
                        if (depth > _profileSurfaceMaxByPrimitive[pc]) _profileSurfaceMaxByPrimitive[pc] = depth;
                        if (depth > 0.01f) _profileSurfaceDeeperThan1cm++;
                        if (depth > _profileSurfaceWorstDepth)
                        {
                            _profileSurfaceWorstDepth = depth;
                            _profileSurfaceWorstFrame = frame;
                            _profileSurfaceWorstPrimitive = pcollider.Id;
                        }

                        if (insideCount > 0) _profileSurfaceSqueezed++;
                        _profileFrameAny = true;
                    }
                }

                if (sampleDepth > 0f)
                {
                    _frameProxyOverlapSamples++;
                    if (pinned)
                    {
                        _frameProxyPinnedSamples++;
                    }

                    if (sampleDepth > _frameProxyDeepestDepth)
                    {
                        _frameProxyDeepestDepth = sampleDepth;
                        _frameProxyDeepestCollider = sampleCollider;
                    }

                    if (_debugCloth)
                    {
                        _frameMarkerPositions.Add(p);
                        _frameMarkerDepths.Add(sampleDepth);
                        _frameMarkerPinned.Add(pinned);
                    }
                }

                if (insideCount >= 2)
                {
                    _surfaceMultiColliderSamples++;
                    _frameSqueezedSamples++;
                    if (pinned)
                    {
                        _frameSqueezedPinnedSamples++;
                    }

                    if (armInside && bodyInside)
                    {
                        frameSqueezed++;
                        _surfaceArmSqueezedSamples++;
                        if (pinned)
                        {
                            frameSqueezedPinned++;
                        }
                    }
                }
            }

            if (_profileFrameAny)
            {
                _profileSurfaceOverlapFrames++;
            }

            // Arm-end contact run (T-001274): a frame where any arm-end capsule comes within
            // ArmContactBandM of a cloth surface sample counts as a hand/forearm contact frame.
            if (frameArmMinClearance <= ArmContactBandM)
            {
                _armContactFrames++;
                _armContactCurrentRun++;
                if (_armContactCurrentFirst < 0)
                {
                    _armContactCurrentFirst = frame;
                }

                if (_armContactCurrentRun > _armContactLongestRun)
                {
                    _armContactLongestRun = _armContactCurrentRun;
                    _armContactLongestFirst = _armContactCurrentFirst;
                    _armContactLongestLast = frame;
                }
            }
            else
            {
                _armContactCurrentRun = 0;
                _armContactCurrentFirst = -1;
            }

            _surfaceSamples += _surfaceSampleCount;
            if (frameOverlap)
            {
                _surfaceOverlapFrames++;
                if (_surfaceFirstOverlapFrame < 0)
                {
                    _surfaceFirstOverlapFrame = frame;
                }

                _surfaceLastOverlapFrame = frame;
            }

            if (frameFreeOverlap)
            {
                _surfaceFreeOverlapFrames++;
            }

            // Arm-end (hand and forearm) per-frame record and runs: every frame with at least
            // one hand or forearm surface sample gets one entry; consecutive frames form a run.
            var frameArmSamples = 0;
            var frameArmPinned = 0;
            var frameArmMaxDepth = 0f;
            var frameArmDeepestLimb = -1;
            var frameArmDeeperThan1cm = false;
            for (var limb = 0; limb < ArmLimbCount; limb++)
            {
                if (frameLimbSamples[limb] > 0)
                {
                    frameArmSamples += frameLimbSamples[limb];
                    frameArmPinned += frameLimbPinned[limb];
                    _armLimbFrames[limb]++;
                    _armLimbSamples[limb] += frameLimbSamples[limb];
                    if (frameLimbMaxDepth[limb] > _armLimbMaxDepth[limb])
                    {
                        _armLimbMaxDepth[limb] = frameLimbMaxDepth[limb];
                        _armLimbMaxDepthFrame[limb] = frame;
                    }

                    if (frameLimbMaxDepth[limb] > frameArmMaxDepth)
                    {
                        frameArmMaxDepth = frameLimbMaxDepth[limb];
                        frameArmDeepestLimb = limb;
                    }

                    _armLimbCurrentRunFrames[limb]++;
                    if (_armLimbCurrentRunFirstFrame[limb] < 0)
                    {
                        _armLimbCurrentRunFirstFrame[limb] = frame;
                    }

                    _armLimbCurrentRunSamples[limb] += frameLimbSamples[limb];
                    _armLimbCurrentRunMaxDepth[limb] = Mathf.Max(_armLimbCurrentRunMaxDepth[limb], frameLimbMaxDepth[limb]);
                    if (_armLimbCurrentRunFrames[limb] > _armLimbLongestRunFrames[limb])
                    {
                        _armLimbLongestRunFrames[limb] = _armLimbCurrentRunFrames[limb];
                        _armLimbLongestRunFirstFrame[limb] = _armLimbCurrentRunFirstFrame[limb];
                        _armLimbLongestRunLastFrame[limb] = frame;
                        _armLimbLongestRunSamples[limb] = _armLimbCurrentRunSamples[limb];
                        _armLimbLongestRunMaxDepth[limb] = _armLimbCurrentRunMaxDepth[limb];
                    }
                }
                else
                {
                    if (_armLimbCurrentRunFrames[limb] > 0)
                    {
                        _armLimbRuns[limb]++;
                    }

                    _armLimbCurrentRunFrames[limb] = 0;
                    _armLimbCurrentRunFirstFrame[limb] = -1;
                    _armLimbCurrentRunSamples[limb] = 0;
                    _armLimbCurrentRunMaxDepth[limb] = 0f;
                }
            }

            // Squeeze geometry: the effective exclusion gap between each arm-end capsule and
            // every other body capsule (axis segment distance minus capsule radius + contact
            // offset + particle radius on both sides). A negative gap means no cloth particle
            // sphere can satisfy both colliders at once, so the cloth is squeezed out of the
            // gap and rendered inside one of them.
            var frameLimbGap = new float[ArmLimbCount];
            var frameLimbGapCollider = new int[ArmLimbCount];
            for (var limb = 0; limb < ArmLimbCount; limb++)
            {
                frameLimbGap[limb] = float.PositiveInfinity;
                frameLimbGapCollider[limb] = -1;
            }

            for (var c = 0; c < _colliders.Count; c++)
            {
                var armLimb = _armLimbOfCollider[c];
                var arm = _colliders[c];
                if (armLimb < 0 || arm.Length < 1e-5f)
                {
                    continue;
                }

                for (var o = 0; o < _colliders.Count; o++)
                {
                    if (o == c)
                    {
                        continue;
                    }

                    var other = _colliders[o];
                    if (other.Length < 1e-5f || AreAdjacentArmColliders(ArmLimbNames[armLimb], other.Name))
                    {
                        continue;
                    }

                    var axisDistance = SegmentSegmentDistance(arm.HeadWorld, arm.TailWorld, other.HeadWorld, other.TailWorld);
                    var gap = axisDistance
                              - (arm.Radius + arm.Thickness + ParticleCollisionRadiusM)
                              - (other.Radius + other.Thickness + ParticleCollisionRadiusM);
                    if (gap < frameLimbGap[armLimb])
                    {
                        frameLimbGap[armLimb] = gap;
                        frameLimbGapCollider[armLimb] = o;
                    }

                    if (gap < _surfaceArmMinEffectiveGap)
                    {
                        _surfaceArmMinEffectiveGap = gap;
                        _surfaceArmMinEffectiveGapFrame = frame;
                        _surfaceArmMinEffectiveGapLimb = armLimb;
                        _surfaceArmMinEffectiveGapCollider = o;
                    }
                }
            }

            // The frame's squeeze pair is the closest one of the limbs that actually has
            // surface samples this frame (else the closest limb overall).
            var frameMinGap = float.PositiveInfinity;
            var frameGapLimb = -1;
            var frameGapCollider = -1;
            for (var limb = 0; limb < ArmLimbCount; limb++)
            {
                if (frameLimbSamples[limb] > 0 && frameLimbGap[limb] < frameMinGap)
                {
                    frameMinGap = frameLimbGap[limb];
                    frameGapLimb = limb;
                    frameGapCollider = frameLimbGapCollider[limb];
                }
            }

            if (frameGapLimb < 0)
            {
                for (var limb = 0; limb < ArmLimbCount; limb++)
                {
                    if (frameLimbGap[limb] < frameMinGap)
                    {
                        frameMinGap = frameLimbGap[limb];
                        frameGapLimb = limb;
                        frameGapCollider = frameLimbGapCollider[limb];
                    }
                }
            }

            for (var limb = 0; limb < ArmLimbCount; limb++)
            {
                if (frameLimbDeeperThan1cm[limb] > 0)
                {
                    _surfaceArmDeeperThan1cmSamples += frameLimbDeeperThan1cm[limb];
                    frameArmDeeperThan1cm = true;
                }
            }

            if (frameArmSamples > 0)
            {
                _surfaceArmOverlapFrames++;
                _surfaceArmOverlapSamples += frameArmSamples;
                if (_surfaceArmOverlapFirstFrame < 0)
                {
                    _surfaceArmOverlapFirstFrame = frame;
                }

                _surfaceArmOverlapLastFrame = frame;
                if (frameArmDeeperThan1cm)
                {
                    _surfaceArmDeeperThan1cmFrames++;
                }

                if (frameSqueezed > 0)
                {
                    _surfaceArmSqueezedFrames++;
                }

                if (frameArmMaxDepth > _surfaceArmWorstDepth)
                {
                    _surfaceArmWorstDepth = frameArmMaxDepth;
                    _surfaceArmWorstDepthFrame = frame;
                    _surfaceArmWorstDepthLimb = frameArmDeepestLimb;
                }

                _surfaceArmCurrentRunFrames++;
                if (_surfaceArmCurrentRunFirstFrame < 0)
                {
                    _surfaceArmCurrentRunFirstFrame = frame;
                }

                _surfaceArmCurrentRunSamples += frameArmSamples;
                _surfaceArmCurrentRunMaxDepth = Mathf.Max(_surfaceArmCurrentRunMaxDepth, frameArmMaxDepth);
                if (_surfaceArmCurrentRunFrames > _surfaceArmLongestRunFrames)
                {
                    _surfaceArmLongestRunFrames = _surfaceArmCurrentRunFrames;
                    _surfaceArmLongestRunFirstFrame = _surfaceArmCurrentRunFirstFrame;
                    _surfaceArmLongestRunLastFrame = frame;
                    _surfaceArmLongestRunSamples = _surfaceArmCurrentRunSamples;
                    _surfaceArmLongestRunMaxDepth = _surfaceArmCurrentRunMaxDepth;
                }

                var deepestSample = frameArmDeepestLimb >= 0 ? frameLimbMaxSample[frameArmDeepestLimb] : -1;
                var deepestPinned = deepestSample >= 0 && _surfacePinned[deepestSample];
                var deepestVertexMinAxis = 0f;
                var deepestVertexMinClearance = 0f;
                var deepestMaxEdge = 0f;
                if (deepestSample >= 0 && frameArmDeepestLimb >= 0)
                {
                    var armIdx = frameLimbDeepestCollider[frameArmDeepestLimb];
                    var v0 = _skirtDeformed[_surfaceTriV0[deepestSample]];
                    var v1 = _skirtDeformed[_surfaceTriV1[deepestSample]];
                    var v2 = _skirtDeformed[_surfaceTriV2[deepestSample]];
                    deepestMaxEdge = Mathf.Max(Vector3.Distance(v0, v1), Mathf.Max(Vector3.Distance(v1, v2), Vector3.Distance(v2, v0)));
                    if (armIdx >= 0)
                    {
                        var arm = _colliders[armIdx];
                        deepestVertexMinAxis = Mathf.Min(
                            DistanceToSegment(v0, arm.HeadWorld, arm.TailWorld),
                            Mathf.Min(DistanceToSegment(v1, arm.HeadWorld, arm.TailWorld), DistanceToSegment(v2, arm.HeadWorld, arm.TailWorld)));
                        deepestVertexMinClearance = deepestVertexMinAxis - (arm.Radius + arm.Thickness);
                    }
                }

                var record = new ArmSurfaceFrame
                {
                    Frame = frame,
                    Samples = frameArmSamples,
                    PinnedSamples = frameArmPinned,
                    FreeSamples = frameArmSamples - frameArmPinned,
                    MaxDepth = frameArmMaxDepth,
                    DeepestLimb = frameArmDeepestLimb,
                    DeepestSample = deepestSample,
                    DeepestPinned = deepestPinned,
                    DeepestVertexMinAxis = deepestVertexMinAxis,
                    DeepestVertexMinClearance = deepestVertexMinClearance,
                    DeepestTriangleMaxEdge = deepestMaxEdge,
                    SqueezedSamples = frameSqueezed,
                    SqueezedPinnedSamples = frameSqueezedPinned,
                    MinEffectiveGap = frameMinGap,
                    GapLimb = frameGapLimb,
                    GapCollider = frameGapCollider,
                };
                for (var limb = 0; limb < ArmLimbCount; limb++)
                {
                    record.LimbSamples[limb] = frameLimbSamples[limb];
                    record.LimbMaxDepth[limb] = frameLimbMaxDepth[limb];
                }

                _armSurfaceFrames.Add(record);
            }
            else
            {
                if (_surfaceArmCurrentRunFrames > 0)
                {
                    _surfaceArmRuns++;
                }

                _surfaceArmCurrentRunFrames = 0;
                _surfaceArmCurrentRunFirstFrame = -1;
                _surfaceArmCurrentRunSamples = 0;
                _surfaceArmCurrentRunMaxDepth = 0f;
            }
        }

        /// <summary>
        /// T-001277 actual body-mesh penetration: the topology of the body mesh (the renderer the
        /// skirt was cut from, minus the skirt's 220 triangles), its rest-pose welded-components /
        /// open-edge statistics and the sign of Cross(ab, ac) against the mesh's own normals.
        /// </summary>
        /// <summary>
        /// T-001289: the humanoid joint list for the penetration diagnostics - every humanoid bone
        /// origin the VRM humanoid returns (including finger joints), with its anatomical region:
        /// pelvis = Hips; abdomen = Spine; chest = Chest/UpperChest; upper legs = Left/RightUpperLeg;
        /// lower legs = Left/RightLowerLeg; arms = shoulders, upper/lower arms, hands and fingers;
        /// other/unclassified = neck, head, eyes, jaw, feet, toes and any non-humanoid bone.
        /// </summary>
        private void InitialiseHumanoidDiagnostics(Humanoid humanoid)
        {
            var transforms = new List<Transform>();
            var names = new List<string>();
            var regions = new Dictionary<Transform, int>();
            if (humanoid != null)
            {
                for (var bone = HumanBodyBones.Hips; bone < HumanBodyBones.LastBone; bone++)
                {
                    var transform = humanoid.GetBoneTransform(bone);
                    if (transform == null)
                    {
                        continue;
                    }

                    transforms.Add(transform);
                    names.Add(bone.ToString());
                    if (!regions.ContainsKey(transform))
                    {
                        regions[transform] = PenetrationRegionOf(bone);
                    }
                }
            }

            _humanoidJointTransforms = transforms.ToArray();
            _humanoidJointNames = names.ToArray();
            _humanoidJointWorld = new Vector3[_humanoidJointTransforms.Length];
            _humanoidRegionByTransform = regions;
        }

        /// <summary>The anatomical region of one humanoid bone (T-001289 region rule).</summary>
        private static int PenetrationRegionOf(HumanBodyBones bone)
        {
            switch (bone)
            {
                case HumanBodyBones.Hips:
                    return PenetrationRegionPelvis;
                case HumanBodyBones.Spine:
                    return PenetrationRegionAbdomen;
                case HumanBodyBones.Chest:
                case HumanBodyBones.UpperChest:
                    return PenetrationRegionChest;
                case HumanBodyBones.LeftUpperLeg:
                case HumanBodyBones.RightUpperLeg:
                    return PenetrationRegionUpperLegs;
                case HumanBodyBones.LeftLowerLeg:
                case HumanBodyBones.RightLowerLeg:
                    return PenetrationRegionLowerLegs;
                case HumanBodyBones.LeftShoulder:
                case HumanBodyBones.RightShoulder:
                case HumanBodyBones.LeftUpperArm:
                case HumanBodyBones.RightUpperArm:
                case HumanBodyBones.LeftLowerArm:
                case HumanBodyBones.RightLowerArm:
                case HumanBodyBones.LeftHand:
                case HumanBodyBones.RightHand:
                    return PenetrationRegionArms;
                default:
                    if (bone >= HumanBodyBones.LeftThumbProximal && bone <= HumanBodyBones.RightLittleDistal)
                    {
                        return PenetrationRegionArms;
                    }

                    return PenetrationRegionOther;
            }
        }

        /// <summary>
        /// T-001289: per-vertex skin-weight evidence and per-skin-triangle region for the body
        /// skin layer. A vertex's influence count is its bone-weight entries above zero and its
        /// dominant weight the largest single entry; weights are summed per anatomical region
        /// over its humanoid bones (weights on non-humanoid bones count toward
        /// other/unclassified). A skin triangle's region is the region with the largest summed
        /// weight over its three vertices (ties in the listed region order; no weight at all is
        /// other/unclassified); its influence count is the largest of its three vertices' and
        /// its dominant weight the largest single-bone weight of its three vertices.
        /// </summary>
        private void BuildPenetrationSkinning(Mesh mesh)
        {
            var weights = mesh.boneWeights;
            var bones = _bodyRenderer.bones;
            _bodyVertexRegionWeights = new float[_bodyVertexCount * PenetrationRegionCount];
            _bodyVertexInfluenceCount = new int[_bodyVertexCount];
            _bodyVertexDominantWeight = new float[_bodyVertexCount];
            if (weights != null && weights.Length == _bodyVertexCount)
            {
                for (var v = 0; v < _bodyVertexCount; v++)
                {
                    var w = weights[v];
                    var boneIndices = new[] { w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3 };
                    var boneWeights = new[] { w.weight0, w.weight1, w.weight2, w.weight3 };
                    var influences = 0;
                    var dominant = 0f;
                    var regionOffset = v * PenetrationRegionCount;
                    for (var k = 0; k < 4; k++)
                    {
                        var weight = boneWeights[k];
                        if (weight <= 0f)
                        {
                            continue;
                        }

                        influences++;
                        if (weight > dominant)
                        {
                            dominant = weight;
                        }

                        var boneIndex = boneIndices[k];
                        var region = PenetrationRegionOther;
                        if (boneIndex >= 0 && boneIndex < bones.Length && bones[boneIndex] != null
                            && _humanoidRegionByTransform.TryGetValue(bones[boneIndex], out var mapped))
                        {
                            region = mapped;
                        }

                        _bodyVertexRegionWeights[regionOffset + region] += weight;
                    }

                    _bodyVertexInfluenceCount[v] = influences;
                    _bodyVertexDominantWeight[v] = dominant;
                }
            }

            _skinTriangleRegion = new int[_bodySkinTriangleCount];
            _skinTriangleInfluenceCount = new int[_bodySkinTriangleCount];
            _skinTriangleDominantWeight = new float[_bodySkinTriangleCount];
            var triangleWeights = new float[PenetrationRegionCount];
            for (var t = 0; t < _bodySkinTriangleCount; t++)
            {
                Array.Clear(triangleWeights, 0, triangleWeights.Length);
                var influences = 0;
                var dominant = 0f;
                for (var k = 0; k < 3; k++)
                {
                    var v = _bodyTriangleVertices[t * 3 + k];
                    if (v < 0 || v >= _bodyVertexCount)
                    {
                        continue;
                    }

                    for (var r = 0; r < PenetrationRegionCount; r++)
                    {
                        triangleWeights[r] += _bodyVertexRegionWeights[v * PenetrationRegionCount + r];
                    }

                    if (_bodyVertexInfluenceCount[v] > influences)
                    {
                        influences = _bodyVertexInfluenceCount[v];
                    }

                    if (_bodyVertexDominantWeight[v] > dominant)
                    {
                        dominant = _bodyVertexDominantWeight[v];
                    }
                }

                var bestRegion = PenetrationRegionOther;
                var bestWeight = 0f;
                for (var r = 0; r < PenetrationRegionCount; r++)
                {
                    if (triangleWeights[r] > bestWeight)
                    {
                        bestWeight = triangleWeights[r];
                        bestRegion = r;
                    }
                }

                _skinTriangleRegion[t] = bestWeight > 0f ? bestRegion : PenetrationRegionOther;
                _skinTriangleInfluenceCount[t] = influences;
                _skinTriangleDominantWeight[t] = dominant;
            }

            if (_penetrationDiagnostics)
            {
                var regionCounts = new int[PenetrationRegionCount];
                for (var t = 0; t < _bodySkinTriangleCount; t++)
                {
                    regionCounts[_skinTriangleRegion[t]]++;
                }

                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "SKIRT-CLOTH penetration diagnostics: {0} humanoid joints for the nearest-joint distance; {1} skin triangles by region: pelvis {2}, abdomen {3}, chest {4}, upper legs {5}, lower legs {6}, arms {7}, other/unclassified {8}",
                    _humanoidJointTransforms.Length,
                    _bodySkinTriangleCount,
                    regionCounts[PenetrationRegionPelvis],
                    regionCounts[PenetrationRegionAbdomen],
                    regionCounts[PenetrationRegionChest],
                    regionCounts[PenetrationRegionUpperLegs],
                    regionCounts[PenetrationRegionLowerLegs],
                    regionCounts[PenetrationRegionArms],
                    regionCounts[PenetrationRegionOther]));
            }
        }

        private void InitialiseBodyMesh()
        {
            _bodyRenderer = _skirt.renderer;
            _bodyBakeMesh = new Mesh();
            var mesh = _bodyRenderer.sharedMesh;
            _bodyVertexCount = mesh.vertexCount;
            var all = mesh.triangles;
            var isSkirt = new bool[_bodyVertexCount];
            for (var i = 0; i < _skirt.vertices.Length; i++)
            {
                isSkirt[_skirt.vertices[i]] = true;
            }

            // T-001288 layer split: every sub-mesh is classified by its material name (the same rule
            // the offline profile fitter uses: a material name containing SKIN is the body skin,
            // every other sub-mesh of the renderer is the clothing layer - the blouse top
            // Tops_01_CLOTH, the shoes Shoes_01_CLOTH and the hair back HairBack_00_HAIR). The skin
            // triangles are stored first and the clothing triangles after them, so the two layers
            // partition the triangle list: the whole-mesh vote and winding are the exact sum of
            // the two layer votes and windings.
            var body = new List<int>(all.Length);
            var skinTriangles = new List<int>(all.Length);
            var clothTriangles = new List<int>(all.Length);
            var skinMaterials = new List<string>();
            var clothMaterials = new List<string>();
            var skinSubmeshes = 0;
            var clothSubmeshes = 0;
            var materials = _bodyRenderer.sharedMaterials;
            for (var sm = 0; sm < mesh.subMeshCount; sm++)
            {
                var materialName = sm < materials.Length && materials[sm] != null ? materials[sm].name : string.Empty;
                var isSkinMaterial = materialName.Length > 0
                    ? materialName.IndexOf("SKIN", StringComparison.OrdinalIgnoreCase) >= 0
                    : sm == 0;
                var target = isSkinMaterial ? skinTriangles : clothTriangles;
                var layers = isSkinMaterial ? skinMaterials : clothMaterials;
                if (isSkinMaterial)
                {
                    skinSubmeshes++;
                }
                else
                {
                    clothSubmeshes++;
                }

                if (!layers.Contains(materialName))
                {
                    layers.Add(materialName);
                }

                var submeshTris = mesh.GetTriangles(sm);
                for (var t = 0; t + 2 < submeshTris.Length; t += 3)
                {
                    var a = submeshTris[t];
                    var b = submeshTris[t + 1];
                    var c = submeshTris[t + 2];
                    if (isSkirt[a] && isSkirt[b] && isSkirt[c])
                    {
                        continue;
                    }

                    target.Add(a);
                    target.Add(b);
                    target.Add(c);
                }
            }

            body.AddRange(skinTriangles);
            body.AddRange(clothTriangles);
            _bodySkinTriangleCount = skinTriangles.Count / 3;
            _bodyClothTriangleCount = clothTriangles.Count / 3;
            _bodySkinMaterialNames = string.Join(", ", skinMaterials);
            _bodyClothMaterialNames = string.Join(", ", clothMaterials);
            _bodyTriangleVertices = body.ToArray();
            _bodyTriangleCount = _bodyTriangleVertices.Length / 3;
            _bodySkinVertexCount = BodyLayerVertexCount(0, _bodySkinTriangleCount);
            _bodyClothVertexCount = BodyLayerVertexCount(_bodySkinTriangleCount, _bodyTriangleCount);
            _bodyWorld = new Vector3[_bodyVertexCount];
            _bodyCentroids = new Vector3[_bodyTriangleCount];
            _bodyRayDirections = new Vector3[BodyMeshRayCount];
            for (var r = 0; r < BodyMeshRayCount; r++)
            {
                var y = 1f - 2f * (r + 0.5f) / BodyMeshRayCount;
                var radius = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                var theta = r * 2.39996323f;
                _bodyRayDirections[r] = new Vector3(Mathf.Cos(theta) * radius, y, Mathf.Sin(theta) * radius);
            }
            _bodyBvhOrder = new int[_bodyTriangleCount];
            var nodeCapacity = _bodyTriangleCount * 2 + 8;
            _bodyBvhNodeStart = new int[nodeCapacity];
            _bodyBvhNodeCount = new int[nodeCapacity];
            _bodyBvhNodeLeft = new int[nodeCapacity];
            _bodyBvhNodeRight = new int[nodeCapacity];
            _bodyBvhNodeMin = new Vector3[nodeCapacity];
            _bodyBvhNodeMax = new Vector3[nodeCapacity];
            _bodyBvhAxisComparer = new[]
            {
                new BodyBvhAxisComparer { Centroids = _bodyCentroids, Axis = 0 },
                new BodyBvhAxisComparer { Centroids = _bodyCentroids, Axis = 1 },
                new BodyBvhAxisComparer { Centroids = _bodyCentroids, Axis = 2 },
            };

            var positions = mesh.vertices;
            var normals = mesh.normals;
            if (normals != null && normals.Length == positions.Length)
            {
                var sum = 0f;
                for (var t = 0; t < _bodyTriangleCount; t++)
                {
                    var a = _bodyTriangleVertices[t * 3];
                    var b = _bodyTriangleVertices[t * 3 + 1];
                    var c = _bodyTriangleVertices[t * 3 + 2];
                    var face = Vector3.Cross(positions[b] - positions[a], positions[c] - positions[a]);
                    sum += Vector3.Dot(face, normals[a] + normals[b] + normals[c]);
                }

                _bodyNormalSign = sum < 0f ? -1f : 1f;
            }

            BuildBodyMeshTopology(positions);
            BuildPenetrationSkinning(mesh);
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH body mesh: {0} triangles, {1} vertices (the {2} renderer without the {3} skirt triangles); rest pose welded at {4:0.0000} m: {5} welded vertices in {6} components, {7} boundary edges and {8} non-manifold edges (not watertight), face-normal sign {9:0}",
                _bodyTriangleCount,
                _bodyVertexCount,
                _bodyRenderer.name,
                _skirt.skirtTriangleCount,
                BodyMeshWeldM,
                _bodyMeshWeldedVertices,
                _bodyMeshComponents,
                _bodyMeshBoundaryEdges,
                _bodyMeshNonManifoldEdges,
                _bodyNormalSign));
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH body mesh layers (T-001288): skin [{0}] {1} sub-meshes, {2} triangles, {3} vertices; clothing [{4}] {5} sub-meshes, {6} triangles, {7} vertices; classified by material name (a name containing SKIN is skin, every other sub-mesh is clothing); skin triangles are stored first, so the whole-mesh vote is the exact sum of the two layer votes",
                _bodySkinMaterialNames,
                skinSubmeshes,
                _bodySkinTriangleCount,
                _bodySkinVertexCount,
                _bodyClothMaterialNames,
                clothSubmeshes,
                _bodyClothTriangleCount,
                _bodyClothVertexCount));
        }

        /// <summary>Number of distinct vertices used by the body triangles [fromTriangle, toTriangle) - one layer of the T-001288 split.</summary>
        private int BodyLayerVertexCount(int fromTriangle, int toTriangle)
        {
            var used = new bool[_bodyVertexCount];
            var count = 0;
            for (var t = fromTriangle; t < toTriangle; t++)
            {
                for (var k = 0; k < 3; k++)
                {
                    var v = _bodyTriangleVertices[t * 3 + k];
                    if (!used[v])
                    {
                        used[v] = true;
                        count++;
                    }
                }
            }

            return count;
        }

        /// <summary>Rest-pose welding (by position) of the body triangles: components, boundary edges and non-manifold edges.</summary>
        private void BuildBodyMeshTopology(Vector3[] positions)
        {
            var remap = new int[_bodyVertexCount];
            for (var i = 0; i < remap.Length; i++)
            {
                remap[i] = -1;
            }

            var welded = new List<int>();
            var cells = new Dictionary<(int, int, int), int>();
            for (var t = 0; t < _bodyTriangleVertices.Length; t++)
            {
                var v = _bodyTriangleVertices[t];
                if (remap[v] >= 0)
                {
                    continue;
                }

                var p = positions[v];
                var key = (
                    Mathf.RoundToInt(p.x / BodyMeshWeldM),
                    Mathf.RoundToInt(p.y / BodyMeshWeldM),
                    Mathf.RoundToInt(p.z / BodyMeshWeldM));
                if (cells.TryGetValue(key, out var existing))
                {
                    remap[v] = existing;
                }
                else
                {
                    remap[v] = welded.Count;
                    cells[key] = welded.Count;
                    welded.Add(v);
                }
            }

            _bodyMeshWeldedVertices = welded.Count;
            var parent = new int[welded.Count];
            for (var i = 0; i < parent.Length; i++)
            {
                parent[i] = i;
            }

            var edges = new Dictionary<long, int>();
            for (var t = 0; t + 2 < _bodyTriangleVertices.Length; t += 3)
            {
                var a = remap[_bodyTriangleVertices[t]];
                var b = remap[_bodyTriangleVertices[t + 1]];
                var c = remap[_bodyTriangleVertices[t + 2]];
                BodyUnion(parent, a, b);
                BodyUnion(parent, b, c);
                BodyAddEdge(edges, a, b);
                BodyAddEdge(edges, b, c);
                BodyAddEdge(edges, c, a);
            }

            var roots = new HashSet<int>();
            for (var i = 0; i < welded.Count; i++)
            {
                roots.Add(BodyFind(parent, i));
            }

            _bodyMeshComponents = roots.Count;
            _bodyMeshBoundaryEdges = 0;
            _bodyMeshNonManifoldEdges = 0;
            foreach (var pair in edges)
            {
                if (pair.Value == 1)
                {
                    _bodyMeshBoundaryEdges++;
                }
                else if (pair.Value > 2)
                {
                    _bodyMeshNonManifoldEdges++;
                }
            }

            // T-001289: the boundary edges of the skin layer and of the clothing layer
            // separately, so the diagnostic overlay can draw the two geometries in distinct
            // colours. The edges are keyed on the welded vertex ids and emitted as original
            // vertex-index pairs.
            var skinEdges = new Dictionary<long, int>();
            var clothEdges = new Dictionary<long, int>();
            for (var t = 0; t + 2 < _bodyTriangleVertices.Length; t += 3)
            {
                var target = t / 3 < _bodySkinTriangleCount ? skinEdges : clothEdges;
                var a = remap[_bodyTriangleVertices[t]];
                var b = remap[_bodyTriangleVertices[t + 1]];
                var c = remap[_bodyTriangleVertices[t + 2]];
                BodyAddEdge(target, a, b);
                BodyAddEdge(target, b, c);
                BodyAddEdge(target, c, a);
            }

            _skinBoundaryEdges = BoundaryEdgeVertices(remap, skinEdges);
            _clothBoundaryEdges = BoundaryEdgeVertices(remap, clothEdges);
        }

        private int[] BoundaryEdgeVertices(int[] remap, Dictionary<long, int> edges)
        {
            var result = new List<int>();
            var emitted = new HashSet<long>();
            for (var t = 0; t + 2 < _bodyTriangleVertices.Length; t += 3)
            {
                for (var k = 0; k < 3; k++)
                {
                    var first = _bodyTriangleVertices[t + k];
                    var second = _bodyTriangleVertices[t + (k + 1) % 3];
                    var a = remap[first];
                    var b = remap[second];
                    var key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (!edges.TryGetValue(key, out var count) || count != 1 || !emitted.Add(key))
                    {
                        continue;
                    }

                    result.Add(first);
                    result.Add(second);
                }
            }

            return result.ToArray();
        }

        private static int BodyFind(int[] parent, int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }

            return x;
        }

        private static void BodyUnion(int[] parent, int a, int b)
        {
            a = BodyFind(parent, a);
            b = BodyFind(parent, b);
            if (a != b)
            {
                parent[a] = b;
            }
        }

        private static void BodyAddEdge(Dictionary<long, int> edges, int a, int b)
        {
            if (a > b)
            {
                var swap = a;
                a = b;
                b = swap;
            }

            var key = ((long)a << 32) | (uint)b;
            edges.TryGetValue(key, out var n);
            edges[key] = n + 1;
        }

        /// <summary>Rebuilds the body-mesh bounding-volume hierarchy over the current frame's world-space triangles (median split on the longest centroid axis, leaves of BodyMeshBvhLeafSize triangles).</summary>
        private void BuildBodyBvh()
        {
            _bodyBvhNodeTotal = 0;
            for (var t = 0; t < _bodyTriangleCount; t++)
            {
                _bodyBvhOrder[t] = t;
                var a = _bodyWorld[_bodyTriangleVertices[t * 3]];
                var b = _bodyWorld[_bodyTriangleVertices[t * 3 + 1]];
                var c = _bodyWorld[_bodyTriangleVertices[t * 3 + 2]];
                _bodyCentroids[t] = (a + b + c) * (1f / 3f);
            }

            BuildBodyBvhNode(0, _bodyTriangleCount);
        }

        private int BuildBodyBvhNode(int start, int count)
        {
            var node = _bodyBvhNodeTotal++;
            var min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            for (var i = start; i < start + count; i++)
            {
                var t = _bodyBvhOrder[i];
                var a = _bodyWorld[_bodyTriangleVertices[t * 3]];
                var b = _bodyWorld[_bodyTriangleVertices[t * 3 + 1]];
                var c = _bodyWorld[_bodyTriangleVertices[t * 3 + 2]];
                min = Vector3.Min(min, Vector3.Min(a, Vector3.Min(b, c)));
                max = Vector3.Max(max, Vector3.Max(a, Vector3.Max(b, c)));
            }

            _bodyBvhNodeMin[node] = min;
            _bodyBvhNodeMax[node] = max;
            _bodyBvhNodeStart[node] = start;
            _bodyBvhNodeLeft[node] = -1;
            _bodyBvhNodeRight[node] = -1;
            if (count <= BodyMeshBvhLeafSize)
            {
                _bodyBvhNodeCount[node] = count;
                return node;
            }

            _bodyBvhNodeCount[node] = 0;
            var extent = max - min;
            var axis = extent.x >= extent.y && extent.x >= extent.z ? 0 : (extent.y >= extent.z ? 1 : 2);
            Array.Sort(_bodyBvhOrder, start, count, _bodyBvhAxisComparer[axis]);
            var half = count / 2;
            _bodyBvhNodeLeft[node] = BuildBodyBvhNode(start, half);
            _bodyBvhNodeRight[node] = BuildBodyBvhNode(start + half, count - half);
            return node;
        }

        /// <summary>Closest point on a triangle (Ericson): returns the point and its barycentric weights for (a, b, c).</summary>
        private static Vector3 ClosestPointOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c, out float wa, out float wb, out float wc)
        {
            var ab = b - a;
            var ac = c - a;
            var ap = p - a;
            var d1 = Vector3.Dot(ab, ap);
            var d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f)
            {
                wa = 1f;
                wb = 0f;
                wc = 0f;
                return a;
            }

            var bp = p - b;
            var d3 = Vector3.Dot(ab, bp);
            var d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3)
            {
                wa = 0f;
                wb = 1f;
                wc = 0f;
                return b;
            }

            var vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f)
            {
                var v = d1 / (d1 - d3);
                wa = 1f - v;
                wb = v;
                wc = 0f;
                return a + ab * v;
            }

            var cp = p - c;
            var d5 = Vector3.Dot(ab, cp);
            var d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6)
            {
                wa = 0f;
                wb = 0f;
                wc = 1f;
                return c;
            }

            var vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f)
            {
                var w = d2 / (d2 - d6);
                wa = 1f - w;
                wb = 0f;
                wc = w;
                return a + ac * w;
            }

            var va = d3 * d6 - d5 * d4;
            if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f)
            {
                var w = (d4 - d3) / ((d4 - d3) + (d5 - d6));
                wa = 0f;
                wb = 1f - w;
                wc = w;
                return b + (c - b) * w;
            }

            var denom = 1f / (va + vb + vc);
            var vv = vb * denom;
            var ww = vc * denom;
            wa = 1f - vv - ww;
            wb = vv;
            wc = ww;
            return a + ab * vv + ac * ww;
        }

        private static float BodyBoxDistanceSquared(Vector3 p, Vector3 min, Vector3 max)
        {
            var dx = Mathf.Max(Mathf.Max(min.x - p.x, 0f), p.x - max.x);
            var dy = Mathf.Max(Mathf.Max(min.y - p.y, 0f), p.y - max.y);
            var dz = Mathf.Max(Mathf.Max(min.z - p.z, 0f), p.z - max.z);
            return dx * dx + dy * dy + dz * dz;
        }

        /// <summary>Body-mesh inside vote (T-001277): the algebraic ray-crossing count averaged over twenty-four fixed directions. For a closed, consistently oriented mesh this is the winding number (+1 inside per shell, so a point inside the body skin and inside the top reads 2); for the mesh's open components it is the mean over the directions (a skirt sample under the top's open hem reads about 0.1). A sample is inside the body mesh when the mean is above 0.5.</summary>
        private float BodyMeshInsideVote(Vector3 p)
        {
            BodyMeshLayerVotes(p, out var whole, out _, out _);
            return whole;
        }

        /// <summary>T-001288 body-mesh layer split: the same 24-direction algebraic crossing vote counted over the skin layer and the clothing layer separately, next to the whole-mesh vote. The triangle list is the skin layer followed by the clothing layer, so wholeVote is the exact sum of the two layer crossing counts and is the T-001277 number unchanged.</summary>
        private void BodyMeshLayerVotes(Vector3 p, out float wholeVote, out float skinVote, out float clothVote)
        {
            var skinCrossings = 0;
            var clothCrossings = 0;
            for (var r = 0; r < _bodyRayDirections.Length; r++)
            {
                BodyMeshRayCrossingsLayer(p, _bodyRayDirections[r], out var skin, out var cloth);
                skinCrossings += skin;
                clothCrossings += cloth;
            }

            wholeVote = (skinCrossings + clothCrossings) / (float)_bodyRayDirections.Length;
            skinVote = skinCrossings / (float)_bodyRayDirections.Length;
            clothVote = clothCrossings / (float)_bodyRayDirections.Length;
        }

        /// <summary>Algebraic crossing count of one ray with the body mesh, split by layer (T-001288): +1 per leaving crossing (ray along the outward normal), -1 per entering one (Moller-Trumbore, no back-face culling). Triangles [0, _bodySkinTriangleCount) are the skin layer, the rest the clothing layer.</summary>
        private void BodyMeshRayCrossingsLayer(Vector3 p, Vector3 dir, out int skinCount, out int clothCount)
        {
            skinCount = 0;
            clothCount = 0;
            var stack = _bodyBvhStack;
            var sp = 0;
            stack[sp++] = 0;
            while (sp > 0)
            {
                var node = stack[--sp];
                if (!BodyRayBox(p, dir, _bodyBvhNodeMin[node], _bodyBvhNodeMax[node]))
                {
                    continue;
                }

                var leaf = _bodyBvhNodeCount[node];
                if (leaf > 0)
                {
                    var start = _bodyBvhNodeStart[node];
                    for (var i = start; i < start + leaf; i++)
                    {
                        var t = _bodyBvhOrder[i];
                        var a = _bodyWorld[_bodyTriangleVertices[t * 3]];
                        var e1 = _bodyWorld[_bodyTriangleVertices[t * 3 + 1]] - a;
                        var e2 = _bodyWorld[_bodyTriangleVertices[t * 3 + 2]] - a;
                        var h = Vector3.Cross(dir, e2);
                        var det = Vector3.Dot(e1, h);
                        if (Mathf.Abs(det) < 1e-12f)
                        {
                            continue;
                        }

                        var inv = 1f / det;
                        var s = p - a;
                        var u = inv * Vector3.Dot(s, h);
                        if (u < 0f || u > 1f)
                        {
                            continue;
                        }

                        var q = Vector3.Cross(s, e1);
                        var v = inv * Vector3.Dot(dir, q);
                        if (v < 0f || u + v > 1f)
                        {
                            continue;
                        }

                        var distance = inv * Vector3.Dot(e2, q);
                        if (distance <= 1e-7f)
                        {
                            continue;
                        }

                        var crossing = Vector3.Dot(dir, Vector3.Cross(e1, e2)) > 0f ? 1 : -1;
                        if (t < _bodySkinTriangleCount)
                        {
                            skinCount += crossing;
                        }
                        else
                        {
                            clothCount += crossing;
                        }
                    }

                    continue;
                }

                stack[sp++] = _bodyBvhNodeLeft[node];
                stack[sp++] = _bodyBvhNodeRight[node];
            }
        }

        /// <summary>Ray / axis-aligned box overlap (slab test, t in [0, infinity)).</summary>
        private static bool BodyRayBox(Vector3 p, Vector3 dir, Vector3 min, Vector3 max)
        {
            var tMin = 0f;
            var tMax = float.PositiveInfinity;
            for (var axis = 0; axis < 3; axis++)
            {
                var origin = axis == 0 ? p.x : (axis == 1 ? p.y : p.z);
                var direction = axis == 0 ? dir.x : (axis == 1 ? dir.y : dir.z);
                var low = axis == 0 ? min.x : (axis == 1 ? min.y : min.z);
                var high = axis == 0 ? max.x : (axis == 1 ? max.y : max.z);
                if (Mathf.Abs(direction) < 1e-12f)
                {
                    if (origin < low || origin > high)
                    {
                        return false;
                    }

                    continue;
                }

                var t1 = (low - origin) / direction;
                var t2 = (high - origin) / direction;
                if (t1 > t2)
                {
                    var swap = t1;
                    t1 = t2;
                    t2 = swap;
                }

                if (t1 > tMin)
                {
                    tMin = t1;
                }

                if (t2 < tMax)
                {
                    tMax = t2;
                }

                if (tMin > tMax)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Distance from a point to the nearest body-mesh triangle (the depth of an inside sample), with the triangle index.</summary>
        private float BodyMeshNearestDistance(Vector3 p, out int triangle)
        {
            return BodyMeshNearestDistanceRange(p, 0, _bodyTriangleCount, out triangle);
        }

        /// <summary>Distance from a point to the nearest triangle of one body-mesh layer (T-001288): the triangles [fromTriangle, toTriangle) of the stored list (the skin layer [0, _bodySkinTriangleCount) first, the clothing layer after it). The whole-mesh distance above is the same query over [0, _bodyTriangleCount).</summary>
        private float BodyMeshNearestDistanceRange(Vector3 p, int fromTriangle, int toTriangle, out int triangle)
        {
            var best = float.PositiveInfinity;
            var bestTriangle = -1;
            var stack = _bodyBvhStack;
            var sp = 0;
            stack[sp++] = 0;
            while (sp > 0)
            {
                var node = stack[--sp];
                var count = _bodyBvhNodeCount[node];
                var start = _bodyBvhNodeStart[node];
                if (count > 0)
                {
                    for (var i = start; i < start + count; i++)
                    {
                        var t = _bodyBvhOrder[i];
                        if (t < fromTriangle || t >= toTriangle)
                        {
                            continue;
                        }

                        var ia = _bodyTriangleVertices[t * 3];
                        var ib = _bodyTriangleVertices[t * 3 + 1];
                        var ic = _bodyTriangleVertices[t * 3 + 2];
                        var q = ClosestPointOnTriangle(p, _bodyWorld[ia], _bodyWorld[ib], _bodyWorld[ic], out _, out _, out _);
                        var dx = p.x - q.x;
                        var dy = p.y - q.y;
                        var dz = p.z - q.z;
                        var d2 = dx * dx + dy * dy + dz * dz;
                        if (d2 < best)
                        {
                            best = d2;
                            bestTriangle = t;
                        }
                    }

                    continue;
                }

                var left = _bodyBvhNodeLeft[node];
                var right = _bodyBvhNodeRight[node];
                var dl = BodyBoxDistanceSquared(p, _bodyBvhNodeMin[left], _bodyBvhNodeMax[left]);
                var dr = BodyBoxDistanceSquared(p, _bodyBvhNodeMin[right], _bodyBvhNodeMax[right]);
                if (dl < dr)
                {
                    if (dr < best)
                    {
                        stack[sp++] = right;
                    }

                    if (dl < best)
                    {
                        stack[sp++] = left;
                    }
                }
                else
                {
                    if (dl < best)
                    {
                        stack[sp++] = left;
                    }

                    if (dr < best)
                    {
                        stack[sp++] = right;
                    }
                }
            }

            triangle = bestTriangle;
            return bestTriangle < 0 ? float.PositiveInfinity : Mathf.Sqrt(best);
        }

        /// <summary>Generalized winding number of the body mesh at a point (the independent inside check): about +1 inside the body skin, 0 outside, fractional near open components.</summary>
        private float BodyMeshWinding(Vector3 p)
        {
            return BodyMeshWindingRange(p, 0, _bodyTriangleCount);
        }

        /// <summary>Winding number of a triangle range of the body mesh (the submeshes are stored in order: body skin, top, shoes, hair back).</summary>
        private float BodyMeshWindingRange(Vector3 p, int fromTriangle, int toTriangle)
        {
            var sum = 0.0;
            for (var t = fromTriangle; t < toTriangle && t < _bodyTriangleCount; t++)
            {
                var a = _bodyWorld[_bodyTriangleVertices[t * 3]] - p;
                var b = _bodyWorld[_bodyTriangleVertices[t * 3 + 1]] - p;
                var c = _bodyWorld[_bodyTriangleVertices[t * 3 + 2]] - p;
                var la = a.magnitude;
                var lb = b.magnitude;
                var lc = c.magnitude;
                var numerator = (double)Vector3.Dot(a, Vector3.Cross(b, c));
                var denominator = (double)la * lb * lc
                                  + (double)Vector3.Dot(a, b) * lc
                                  + (double)Vector3.Dot(a, c) * lb
                                  + (double)Vector3.Dot(b, c) * la;
                sum += 2.0 * Math.Atan2(numerator, denominator);
            }

            return (float)(sum / (4.0 * Math.PI));
        }

        /// <summary>
        /// T-001277: the same 9900 skirt-surface samples measured against the actual (baked,
        /// skinned) body mesh. A sample is inside when the signed distance is negative; depth is
        /// the distance to the nearest body triangle. Also records the frame's capsule-pair
        /// geometry (largest capsule-capsule surface intersection, smallest effective exclusion
        /// gap, squeezed samples and particles) for the residual-frame classification.
        /// </summary>
        private void MeasureBodyMesh(int frame)
        {
            if (_bodyTriangleCount == 0 || _surfaceSampleCount == 0)
            {
                return;
            }

            _bodyRenderer.BakeMesh(_bodyBakeMesh, false);
            var baked = _bodyBakeMesh.vertices;
            var matrix = _bodyRenderer.transform.localToWorldMatrix;
            var count = Mathf.Min(_bodyVertexCount, baked.Length);
            for (var v = 0; v < count; v++)
            {
                _bodyWorld[v] = matrix.MultiplyPoint3x4(baked[v]);
            }

            BuildBodyBvh();

            if (_penetrationDiagnostics)
            {
                for (var j = 0; j < _humanoidJointTransforms.Length; j++)
                {
                    _humanoidJointWorld[j] = _humanoidJointTransforms[j].position;
                }

                _frameSkinMarkerPositions.Clear();
                _frameSkinMarkerDepths.Clear();
                _frameSkinMarkerPinned.Clear();
                _frameSkinMarkerRegions.Clear();
                _frameSkinMarkerOutside.Clear();
                _frameClothMarkerPositions.Clear();
                _frameClothMarkerDepths.Clear();
                _frameClothMarkerPinned.Clear();
                _frameDiagWorstSkinDepth = 0f;
                _frameDiagWorstSkinSample = -1;
                _frameDiagWorstSkinTriangle = -1;
            }

            // T-001284 skin-relative pin offset against the posed skinned waist: the rest ring (the
            // pin target carried rigidly by the Hips bone) against the character's own posed body
            // mesh. The inside vote and the nearest-triangle distance are the same tests the
            // surface samples use: an inside target is inside the waist skin, the distance its
            // depth in the skin; an outside target reports how far it is from the skin.
            if (_pinTargetGo != null)
            {
                for (var k = 0; k < _pinParticles.Length; k++)
                {
                    var target = _pinTargetGo.transform.TransformPoint(_pinOffsets[k]);
                    var targetVote = BodyMeshInsideVote(target);
                    var targetDistance = BodyMeshNearestDistance(target, out _);
                    _pinRingToBodySamples++;
                    _pinRingToBodyDistanceSum += targetDistance;
                    if (targetDistance > _pinRingToBodyMaxDistance)
                    {
                        _pinRingToBodyMaxDistance = targetDistance;
                        _pinRingToBodyMaxDistanceFrame = frame;
                    }

                    if (targetVote > 0.5f)
                    {
                        _pinRingToBodyInsideSamples++;
                        if (targetDistance > _pinRingToBodyWorstInsideDepth)
                        {
                            _pinRingToBodyWorstInsideDepth = targetDistance;
                            _pinRingToBodyWorstInsideFrame = frame;
                            _pinRingToBodyWorstInsideParticle = _pinParticles[k];
                        }
                    }
                }
            }

            var frameInside = 0;
            var frameInsidePinned = 0;
            var frameMaxDepth = 0f;
            var frameWorstSample = -1;
            var frameWorstPinned = false;
            var frameSkin = 0;
            var frameSkinPinned = 0;
            var frameSkinMaxDepth = 0f;
            var frameSkinWorstSample = -1;
            var frameCloth = 0;
            var frameClothPinned = 0;
            var frameClothMaxDepth = 0f;
            var frameClothWorstSample = -1;
            var frameBoth = 0;
            var frameNeither = 0;
            var frameLayerOnly = 0;

            for (var s = 0; s < _surfaceSampleCount; s++)
            {
                var bary = _surfaceBary[s];
                var p = _skirtDeformed[_surfaceTriV0[s]] * bary.x
                        + _skirtDeformed[_surfaceTriV1[s]] * bary.y
                        + _skirtDeformed[_surfaceTriV2[s]] * bary.z;
                _bodyMeshSamples++;
                BodyMeshLayerVotes(p, out var vote, out var skinVote, out var clothVote);
                var pinned = _surfacePinned[s];
                if (skinVote > 0.5f && clothVote > 0.5f)
                {
                    _bodyMeshInsideBothLayersSamples++;
                    frameBoth++;
                }

                if (vote <= 0.5f && (skinVote > 0.5f || clothVote > 0.5f))
                {
                    _bodyMeshLayerOnlySamples++;
                    frameLayerOnly++;
                }

                if (vote > 0.5f)
                {
                    if (skinVote <= 0.5f && clothVote <= 0.5f)
                    {
                        _bodyMeshInsideNeitherLayerSamples++;
                        frameNeither++;
                    }

                    var depth = BodyMeshNearestDistance(p, out _);
                    if (_debugCloth)
                    {
                        _frameBodyMarkerPositions.Add(p);
                        _frameBodyMarkerDepths.Add(depth);
                        _frameBodyMarkerPinned.Add(pinned);
                    }

                    frameInside++;
                    _bodyMeshInsideSamples++;
                    if (pinned)
                    {
                        frameInsidePinned++;
                        _bodyMeshInsidePinnedSamples++;
                        if (depth > 0.01f)
                        {
                            _bodyMeshInsidePinnedDeeperThan1cm++;
                        }

                        if (depth > _bodyMeshWorstPinnedDepth)
                        {
                            _bodyMeshWorstPinnedDepth = depth;
                            _bodyMeshWorstPinnedFrame = frame;
                            _bodyMeshWorstPinnedSample = s;
                        }
                    }
                    else
                    {
                        _bodyMeshInsideFreeSamples++;
                        if (depth > 0.01f)
                        {
                            _bodyMeshInsideFreeDeeperThan1cm++;
                        }

                        if (depth > _bodyMeshWorstFreeDepth)
                        {
                            _bodyMeshWorstFreeDepth = depth;
                            _bodyMeshWorstFreeFrame = frame;
                            _bodyMeshWorstFreeSample = s;
                        }
                    }

                    if (depth > 0.01f)
                    {
                        _bodyMeshInsideDeeperThan1cm++;
                    }

                    if (depth > 0.02f)
                    {
                        _bodyMeshInsideDeeperThan2cm++;
                    }

                    if (depth > frameMaxDepth)
                    {
                        frameMaxDepth = depth;
                        frameWorstSample = s;
                        frameWorstPinned = pinned;
                    }

                    if (depth > _bodyMeshWorstDepth)
                    {
                        _bodyMeshWorstDepth = depth;
                        _bodyMeshWorstDepthFrame = frame;
                        _bodyMeshWorstDepthSample = s;
                        _bodyMeshWorstDepthPinned = pinned;
                    }
                }

                if (skinVote > 0.5f)
                {
                    var skinDepth = BodyMeshNearestDistanceRange(p, 0, _bodySkinTriangleCount, out var skinTriangle);
                    if (_penetrationDiagnostics)
                    {
                        RecordSkinPenetration(frame, s, pinned, p, skinDepth, skinTriangle);
                    }

                    frameSkin++;
                    _bodySkinInsideSamples++;
                    if (pinned)
                    {
                        frameSkinPinned++;
                        _bodySkinInsidePinnedSamples++;
                        if (skinDepth > 0.01f)
                        {
                            _bodySkinInsidePinnedDeeperThan1cm++;
                        }

                        if (skinDepth > _bodySkinWorstPinnedDepth)
                        {
                            _bodySkinWorstPinnedDepth = skinDepth;
                            _bodySkinWorstPinnedFrame = frame;
                            _bodySkinWorstPinnedSample = s;
                        }
                    }
                    else
                    {
                        _bodySkinInsideFreeSamples++;
                        if (skinDepth > 0.01f)
                        {
                            _bodySkinInsideFreeDeeperThan1cm++;
                        }

                        if (skinDepth > _bodySkinWorstFreeDepth)
                        {
                            _bodySkinWorstFreeDepth = skinDepth;
                            _bodySkinWorstFreeFrame = frame;
                            _bodySkinWorstFreeSample = s;
                        }
                    }

                    if (skinDepth > 0.01f)
                    {
                        _bodySkinInsideDeeperThan1cm++;
                    }

                    if (skinDepth > 0.02f)
                    {
                        _bodySkinInsideDeeperThan2cm++;
                    }

                    if (skinDepth > frameSkinMaxDepth)
                    {
                        frameSkinMaxDepth = skinDepth;
                        frameSkinWorstSample = s;
                    }

                    if (skinDepth > _bodySkinWorstDepth)
                    {
                        _bodySkinWorstDepth = skinDepth;
                        _bodySkinWorstDepthFrame = frame;
                        _bodySkinWorstDepthSample = s;
                        _bodySkinWorstDepthPinned = pinned;
                    }
                }

                if (clothVote > 0.5f)
                {
                    var clothDepth = BodyMeshNearestDistanceRange(p, _bodySkinTriangleCount, _bodyTriangleCount, out _);
                    if (_penetrationDiagnostics)
                    {
                        _frameClothMarkerPositions.Add(p);
                        _frameClothMarkerDepths.Add(clothDepth);
                        _frameClothMarkerPinned.Add(pinned);
                    }

                    frameCloth++;
                    _bodyClothInsideSamples++;
                    if (pinned)
                    {
                        frameClothPinned++;
                        _bodyClothInsidePinnedSamples++;
                        if (clothDepth > 0.01f)
                        {
                            _bodyClothInsidePinnedDeeperThan1cm++;
                        }

                        if (clothDepth > _bodyClothWorstPinnedDepth)
                        {
                            _bodyClothWorstPinnedDepth = clothDepth;
                            _bodyClothWorstPinnedFrame = frame;
                            _bodyClothWorstPinnedSample = s;
                        }
                    }
                    else
                    {
                        _bodyClothInsideFreeSamples++;
                        if (clothDepth > 0.01f)
                        {
                            _bodyClothInsideFreeDeeperThan1cm++;
                        }

                        if (clothDepth > _bodyClothWorstFreeDepth)
                        {
                            _bodyClothWorstFreeDepth = clothDepth;
                            _bodyClothWorstFreeFrame = frame;
                            _bodyClothWorstFreeSample = s;
                        }
                    }

                    if (clothDepth > 0.01f)
                    {
                        _bodyClothInsideDeeperThan1cm++;
                    }

                    if (clothDepth > 0.02f)
                    {
                        _bodyClothInsideDeeperThan2cm++;
                    }

                    if (clothDepth > frameClothMaxDepth)
                    {
                        frameClothMaxDepth = clothDepth;
                        frameClothWorstSample = s;
                    }

                    if (clothDepth > _bodyClothWorstDepth)
                    {
                        _bodyClothWorstDepth = clothDepth;
                        _bodyClothWorstDepthFrame = frame;
                        _bodyClothWorstDepthSample = s;
                        _bodyClothWorstDepthPinned = pinned;
                    }
                }
            }

            var winding = float.NaN;
            var skinWinding = float.NaN;
            var clothWinding = float.NaN;
            if (frameInside > 0)
            {
                _bodyMeshInsideFrames++;
                if (_bodyMeshInsideFirstFrame < 0)
                {
                    _bodyMeshInsideFirstFrame = frame;
                }

                _bodyMeshInsideLastFrame = frame;

                // Independent inside check for the frame's worst sample: the generalized winding
                // number of the whole body mesh (about 1 inside the body skin, 0 outside) - the
                // exact solid-angle sum, not the eight-ray vote the classification uses.
                var bary = _surfaceBary[frameWorstSample];
                var wp = _skirtDeformed[_surfaceTriV0[frameWorstSample]] * bary.x
                         + _skirtDeformed[_surfaceTriV1[frameWorstSample]] * bary.y
                         + _skirtDeformed[_surfaceTriV2[frameWorstSample]] * bary.z;
                winding = BodyMeshWinding(wp);
                if (_bodyMeshWorstDepthFrame == frame)
                {
                    _bodyMeshWorstWinding = winding;
                    _bodyMeshWorstWindingFrame = frame;
                }
            }

            if (frameSkin > 0)
            {
                _bodySkinInsideFrames++;
                if (_bodySkinInsideFirstFrame < 0)
                {
                    _bodySkinInsideFirstFrame = frame;
                }

                _bodySkinInsideLastFrame = frame;

                // Independent inside check for the frame's worst skin sample: the generalized
                // winding number of the skin layer alone (about 1 inside the body skin, 0 outside).
                var bary = _surfaceBary[frameSkinWorstSample];
                var wp = _skirtDeformed[_surfaceTriV0[frameSkinWorstSample]] * bary.x
                         + _skirtDeformed[_surfaceTriV1[frameSkinWorstSample]] * bary.y
                         + _skirtDeformed[_surfaceTriV2[frameSkinWorstSample]] * bary.z;
                skinWinding = BodyMeshWindingRange(wp, 0, _bodySkinTriangleCount);
                if (_bodySkinWorstDepthFrame == frame)
                {
                    _bodySkinWorstWinding = skinWinding;
                    _bodySkinWorstWindingFrame = frame;
                }
            }

            if (frameCloth > 0)
            {
                _bodyClothInsideFrames++;
                if (_bodyClothInsideFirstFrame < 0)
                {
                    _bodyClothInsideFirstFrame = frame;
                }

                _bodyClothInsideLastFrame = frame;

                // Independent inside check for the frame's worst clothing sample: the generalized
                // winding number of the clothing layer alone (the top's open bowl reads 0.25-0.58,
                // about 1 inside the closed shoes and the hair back).
                var bary = _surfaceBary[frameClothWorstSample];
                var wp = _skirtDeformed[_surfaceTriV0[frameClothWorstSample]] * bary.x
                         + _skirtDeformed[_surfaceTriV1[frameClothWorstSample]] * bary.y
                         + _skirtDeformed[_surfaceTriV2[frameClothWorstSample]] * bary.z;
                clothWinding = BodyMeshWindingRange(wp, _bodySkinTriangleCount, _bodyTriangleCount);
                if (_bodyClothWorstDepthFrame == frame)
                {
                    _bodyClothWorstWinding = clothWinding;
                    _bodyClothWorstWindingFrame = frame;
                }
            }

            if (_frameProxyOverlapSamples > 0 || frameInside > 0 || frameSkin > 0 || frameCloth > 0)
            {
                BodyFrameCapsulePairs(out var intersection, out var intersectionPair, out var minGap, out var minGapPair, out var intersections);
                _bodyMeshFrames.Add(new BodyMeshFrameRecord
                {
                    Frame = frame,
                    ProxySamples = _frameProxyOverlapSamples,
                    ProxyPinnedSamples = _frameProxyPinnedSamples,
                    ProxyMaxDepth = _frameProxyDeepestDepth,
                    ProxyDeepestCollider = _frameProxyDeepestCollider,
                    BodySamples = frameInside,
                    BodyPinnedSamples = frameInsidePinned,
                    BodyFreeSamples = frameInside - frameInsidePinned,
                    BodyMaxDepth = frameMaxDepth,
                    BodyWorstSample = frameWorstSample,
                    BodyWorstPinned = frameWorstPinned,
                    Winding = winding,
                    SkinSamples = frameSkin,
                    SkinPinnedSamples = frameSkinPinned,
                    SkinFreeSamples = frameSkin - frameSkinPinned,
                    SkinMaxDepth = frameSkinMaxDepth,
                    SkinWorstSample = frameSkinWorstSample,
                    SkinWorstWinding = skinWinding,
                    ClothSamples = frameCloth,
                    ClothPinnedSamples = frameClothPinned,
                    ClothFreeSamples = frameCloth - frameClothPinned,
                    ClothMaxDepth = frameClothMaxDepth,
                    ClothWorstSample = frameClothWorstSample,
                    ClothWorstWinding = clothWinding,
                    SkinClothBothSamples = frameBoth,
                    SkinClothNeitherSamples = frameNeither,
                    LayerOnlySamples = frameLayerOnly,
                    CapsuleIntersection = intersection,
                    CapsuleIntersectionPair = intersectionPair,
                    CapsuleIntersections = intersections,
                    MinEffectiveGap = minGap,
                    MinEffectiveGapPair = minGapPair,
                    SqueezedSamples = _frameSqueezedSamples,
                    SqueezedPinnedSamples = _frameSqueezedPinnedSamples,
                    SqueezedParticles = _frameSqueezedParticles,
                    SqueezedPinnedParticles = _frameSqueezedPinnedParticles,
                });
            }

            if (_penetrationDiagnostics && frameSkin > 0)
            {
                _penetrationFrameRecords.Add(new PenetrationFrameRecord
                {
                    Frame = frame,
                    SkinSamples = frameSkin,
                    SkinPinnedSamples = frameSkinPinned,
                    Both = frameBoth,
                    Neither = frameNeither,
                    LayerOnly = frameLayerOnly,
                    WholeSamples = frameInside,
                    ClothSamples = frameCloth,
                });
            }
        }

        /// <summary>
        /// T-001289: records one skin-penetration sample - anatomical region of its nearest skin
        /// triangle, nearest existing capsule and signed distance to that capsule's surface
        /// (distance to the axis minus the capsule radius, negative inside; matching the
        /// capsule proxy metric's radius), the coverage cause (outside all capsules = missing
        /// coverage; inside a capsule but still penetrated = solver / contact-resolution
        /// failure), the skinning evidence of the nearest skin triangle and the nearest humanoid
        /// joint distance from the sample.
        /// </summary>
        private void RecordSkinPenetration(int frame, int sample, bool pinned, Vector3 p, float depth, int skinTriangle)
        {
            var region = skinTriangle >= 0 && skinTriangle < _skinTriangleRegion.Length
                ? _skinTriangleRegion[skinTriangle]
                : PenetrationRegionOther;
            var capsule = -1;
            var nearestSigned = float.PositiveInfinity;
            for (var c = 0; c < _colliders.Count; c++)
            {
                var collider = _colliders[c];
                if (collider.Length < 1e-5f)
                {
                    continue;
                }

                var signed = DistanceToSegment(p, collider.HeadWorld, collider.TailWorld) - collider.Radius;
                if (signed < nearestSigned)
                {
                    nearestSigned = signed;
                    capsule = c;
                }
            }

            var joint = -1;
            var nearestJoint = float.PositiveInfinity;
            for (var j = 0; j < _humanoidJointWorld.Length; j++)
            {
                var d = Vector3.Distance(p, _humanoidJointWorld[j]);
                if (d < nearestJoint)
                {
                    nearestJoint = d;
                    joint = j;
                }
            }

            var influences = skinTriangle >= 0 && skinTriangle < _skinTriangleInfluenceCount.Length
                ? _skinTriangleInfluenceCount[skinTriangle]
                : 0;
            var dominant = skinTriangle >= 0 && skinTriangle < _skinTriangleDominantWeight.Length
                ? _skinTriangleDominantWeight[skinTriangle]
                : 0f;
            var outsideAllCapsules = capsule < 0 || nearestSigned > 0f;
            _penetrationSamples.Add(new SkinPenetrationSample
            {
                Frame = frame,
                Sample = sample,
                Pinned = pinned,
                Region = region,
                Triangle = skinTriangle,
                Depth = depth,
                Position = p,
                Capsule = capsule,
                CapsuleSignedDistance = nearestSigned,
                OutsideAllCapsules = outsideAllCapsules,
                InfluenceCount = influences,
                DominantWeight = dominant,
                Joint = joint,
                JointDistance = nearestJoint,
            });

            _frameSkinMarkerPositions.Add(p);
            _frameSkinMarkerDepths.Add(depth);
            _frameSkinMarkerPinned.Add(pinned);
            _frameSkinMarkerRegions.Add(region);
            _frameSkinMarkerOutside.Add(outsideAllCapsules);
            if (depth > _frameDiagWorstSkinDepth)
            {
                _frameDiagWorstSkinDepth = depth;
                _frameDiagWorstSkinSample = sample;
                _frameDiagWorstSkinTriangle = skinTriangle;
            }
        }

        /// <summary>Largest capsule-capsule surface intersection, smallest effective exclusion gap and the intersecting pairs of the eleven body capsules at the current frame (T-001277).</summary>
        private void BodyFrameCapsulePairs(out float intersection, out string intersectionPair, out float minGap, out string minGapPair, out string intersections)
        {
            intersection = 0f;
            intersectionPair = string.Empty;
            minGap = float.PositiveInfinity;
            minGapPair = string.Empty;
            var parts = new List<string>();
            var overlaps = new List<float>();
            for (var i = 0; i < _colliders.Count; i++)
            {
                var a = _colliders[i];
                if (a.Length < 1e-5f)
                {
                    continue;
                }

                for (var j = i + 1; j < _colliders.Count; j++)
                {
                    var b = _colliders[j];
                    if (b.Length < 1e-5f)
                    {
                        continue;
                    }

                    var axis = SegmentSegmentDistance(a.HeadWorld, a.TailWorld, b.HeadWorld, b.TailWorld);
                    var overlap = a.Radius + b.Radius - axis;
                    if (overlap > 0f)
                    {
                        parts.Add(string.Format(CultureInfo.InvariantCulture, "{0}/{1} {2:0.000} m", a.Name, b.Name, overlap));
                        overlaps.Add(overlap);
                        if (overlap > intersection)
                        {
                            intersection = overlap;
                            intersectionPair = a.Name + "/" + b.Name;
                        }
                    }

                    var gap = axis
                              - (a.Radius + a.Thickness + ParticleCollisionRadiusM)
                              - (b.Radius + b.Thickness + ParticleCollisionRadiusM);
                    if (gap < minGap)
                    {
                        minGap = gap;
                        minGapPair = a.Name + "/" + b.Name;
                    }
                }
            }

            var order = new int[parts.Count];
            for (var i = 0; i < order.Length; i++)
            {
                order[i] = i;
            }

            Array.Sort(order, (x, y) => overlaps[y].CompareTo(overlaps[x]));
            var sorted = new List<string>();
            for (var i = 0; i < order.Length; i++)
            {
                sorted.Add(parts[order[i]]);
            }

            intersections = string.Join(", ", sorted);
        }

        private float VertexInfluenceWeight(int vertex)
        {
            var start = _vertexOffset[vertex];
            var end = _vertexOffset[vertex + 1];
            var sum = 0f;
            for (var k = start; k < end; k++)
            {
                sum += _vertexWeight[k];
            }

            return sum;
        }

        private int VertexParticleIndex(int vertex)
        {
            var start = _vertexOffset[vertex];
            var end = _vertexOffset[vertex + 1];
            return end > start ? _vertexParticle[start] : -1;
        }

        /// <summary>The body-proxy chain (T-001273): neighbouring capsules whose surfaces must overlap so that no gap is left along a limb or through the pelvis.</summary>
        private static readonly string[][] ProxyAdjacentPairs =
        {
            new[] { "hips", "pelvis" },
            new[] { "pelvis", "leftUpperLeg" },
            new[] { "pelvis", "rightUpperLeg" },
            new[] { "leftUpperLeg", "leftKnee" },
            new[] { "leftKnee", "leftLowerLeg" },
            new[] { "rightUpperLeg", "rightKnee" },
            new[] { "rightKnee", "rightLowerLeg" },
            new[] { "leftUpperArm", "leftElbow" },
            new[] { "leftElbow", "leftForearm" },
            new[] { "leftForearm", "leftWrist" },
            new[] { "leftWrist", "leftHand" },
            new[] { "leftHand", "leftPalm" },
            new[] { "rightUpperArm", "rightElbow" },
            new[] { "rightElbow", "rightForearm" },
            new[] { "rightForearm", "rightWrist" },
            new[] { "rightWrist", "rightHand" },
            new[] { "rightHand", "rightPalm" },
        };

        /// <summary>Index of the collider with this name, or -1 when the character has none.</summary>
        private int ColliderIndex(string name)
        {
            for (var i = 0; i < _colliders.Count; i++)
            {
                if (_colliders[i].Name == name)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// Adjacent proxy overlap check (T-001273): for every neighbouring pair in the body-proxy
        /// chain, the distance between the two capsule axes minus the two radii. A negative value
        /// means the two capsule surfaces overlap; the largest value over all frames and pairs is
        /// reported - the chain has no gap while it stays below zero.
        /// </summary>
        private void MeasureAdjacentProxyGaps(int frame)
        {
            if (_proxyAdjacentWorstGap.Length != ProxyAdjacentPairs.Length)
            {
                _proxyAdjacentWorstGap = new float[ProxyAdjacentPairs.Length];
                for (var p = 0; p < _proxyAdjacentWorstGap.Length; p++)
                {
                    _proxyAdjacentWorstGap[p] = float.NegativeInfinity;
                }
            }

            for (var p = 0; p < ProxyAdjacentPairs.Length; p++)
            {
                var a = ColliderIndex(ProxyAdjacentPairs[p][0]);
                var b = ColliderIndex(ProxyAdjacentPairs[p][1]);
                if (a < 0 || b < 0)
                {
                    continue;
                }

                var ca = _colliders[a];
                var cb = _colliders[b];
                if (ca.Length < 1e-5f || cb.Length < 1e-5f)
                {
                    continue;
                }

                var gap = SegmentSegmentDistance(ca.HeadWorld, ca.TailWorld, cb.HeadWorld, cb.TailWorld) - (ca.Radius + cb.Radius);
                _proxyAdjacentChecked++;
                if (gap > _proxyAdjacentWorstGap[p])
                {
                    _proxyAdjacentWorstGap[p] = gap;
                }

                if (gap > _proxyMaxAdjacentGap)
                {
                    _proxyMaxAdjacentGap = gap;
                    _proxyMaxAdjacentGapFrame = frame;
                    _proxyMaxAdjacentGapPair = ProxyAdjacentPairs[p][0] + "/" + ProxyAdjacentPairs[p][1];
                }
            }
        }

        /// <summary>
        /// Rest-pose coverage of the character's mesh by the body proxies: for every vertex whose
        /// dominant bone is one of the proxied body bones (hips, upper and lower legs, upper arms,
        /// forearms, hands and the four finger-proximal bones of each hand), whether its distance to
        /// some proxy axis is within that proxy's radius. Reported before (the eleven T-001272
        /// capsules) and after (with the T-001273 joint, palm and pelvis proxies).
        /// </summary>
        private void MeasureProxyCoverage(Humanoid humanoid)
        {
            if (_restWorldVertices == null || _restDominantBone == null || humanoid == null)
            {
                return;
            }

            var bones = new List<KeyValuePair<string, Transform>>
            {
                new KeyValuePair<string, Transform>("hips", humanoid.GetBoneTransform(HumanBodyBones.Hips)),
                new KeyValuePair<string, Transform>("leftUpperLeg", humanoid.GetBoneTransform(HumanBodyBones.LeftUpperLeg)),
                new KeyValuePair<string, Transform>("rightUpperLeg", humanoid.GetBoneTransform(HumanBodyBones.RightUpperLeg)),
                new KeyValuePair<string, Transform>("leftLowerLeg", humanoid.GetBoneTransform(HumanBodyBones.LeftLowerLeg)),
                new KeyValuePair<string, Transform>("rightLowerLeg", humanoid.GetBoneTransform(HumanBodyBones.RightLowerLeg)),
                new KeyValuePair<string, Transform>("leftUpperArm", humanoid.GetBoneTransform(HumanBodyBones.LeftUpperArm)),
                new KeyValuePair<string, Transform>("rightUpperArm", humanoid.GetBoneTransform(HumanBodyBones.RightUpperArm)),
                new KeyValuePair<string, Transform>("leftLowerArm", humanoid.GetBoneTransform(HumanBodyBones.LeftLowerArm)),
                new KeyValuePair<string, Transform>("rightLowerArm", humanoid.GetBoneTransform(HumanBodyBones.RightLowerArm)),
                new KeyValuePair<string, Transform>("leftHand", humanoid.GetBoneTransform(HumanBodyBones.LeftHand)),
                new KeyValuePair<string, Transform>("rightHand", humanoid.GetBoneTransform(HumanBodyBones.RightHand)),
                new KeyValuePair<string, Transform>("leftIndexProximal", humanoid.GetBoneTransform(HumanBodyBones.LeftIndexProximal)),
                new KeyValuePair<string, Transform>("leftMiddleProximal", humanoid.GetBoneTransform(HumanBodyBones.LeftMiddleProximal)),
                new KeyValuePair<string, Transform>("leftRingProximal", humanoid.GetBoneTransform(HumanBodyBones.LeftRingProximal)),
                new KeyValuePair<string, Transform>("leftLittleProximal", humanoid.GetBoneTransform(HumanBodyBones.LeftLittleProximal)),
                new KeyValuePair<string, Transform>("rightIndexProximal", humanoid.GetBoneTransform(HumanBodyBones.RightIndexProximal)),
                new KeyValuePair<string, Transform>("rightMiddleProximal", humanoid.GetBoneTransform(HumanBodyBones.RightMiddleProximal)),
                new KeyValuePair<string, Transform>("rightRingProximal", humanoid.GetBoneTransform(HumanBodyBones.RightRingProximal)),
                new KeyValuePair<string, Transform>("rightLittleProximal", humanoid.GetBoneTransform(HumanBodyBones.RightLittleProximal)),
            };

            var indices = new int[bones.Count];
            var totals = new int[bones.Count];
            var coveredBefore = new int[bones.Count];
            var coveredAfter = new int[bones.Count];
            for (var b = 0; b < bones.Count; b++)
            {
                indices[b] = bones[b].Value != null ? Array.IndexOf(_skinBones, bones[b].Value) : -1;
            }

            var head = new Vector3[_colliders.Count];
            var tail = new Vector3[_colliders.Count];
            var length = new float[_colliders.Count];
            for (var c = 0; c < _colliders.Count; c++)
            {
                ResolveColliderEndpoints(_colliders[c], out head[c], out tail[c]);
                length[c] = Vector3.Distance(head[c], tail[c]);
            }

            for (var v = 0; v < _restWorldVertices.Length; v++)
            {
                var bone = Array.IndexOf(indices, _restDominantBone[v]);
                if (bone < 0)
                {
                    continue;
                }

                totals[bone]++;
                var p = _restWorldVertices[v];
                var insideBefore = false;
                var insideAfter = false;
                for (var c = 0; c < _colliders.Count; c++)
                {
                    if (length[c] < 1e-5f || DistanceToSegment(p, head[c], tail[c]) > _colliders[c].Radius)
                    {
                        continue;
                    }

                    insideAfter = true;
                    if (c < _baseColliderCount)
                    {
                        insideBefore = true;
                        break;
                    }
                }

                if (insideBefore)
                {
                    coveredBefore[bone]++;
                    coveredAfter[bone]++;
                }
                else if (insideAfter)
                {
                    coveredAfter[bone]++;
                }
            }

            _proxyCoverageVertices = 0;
            _proxyCoverageBefore = 0;
            _proxyCoverageAfter = 0;
            var parts = new List<string>();
            for (var b = 0; b < bones.Count; b++)
            {
                if (totals[b] == 0)
                {
                    continue;
                }

                _proxyCoverageVertices += totals[b];
                _proxyCoverageBefore += coveredBefore[b];
                _proxyCoverageAfter += coveredAfter[b];
                parts.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} {1}: {2} -> {3}",
                    bones[b].Key, totals[b], coveredBefore[b], coveredAfter[b]));
            }

            _proxyCoverageByBone = string.Join("; ", parts);
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH proxy coverage at rest: {0} body vertices; covered by the {1} base body capsules {2} ({3:0.0}%), by the {4} measured proxies {5} ({6:0.0}%); by bone: {7}",
                _proxyCoverageVertices,
                _baseColliderCount,
                _proxyCoverageBefore,
                _proxyCoverageVertices > 0 ? 100f * _proxyCoverageBefore / _proxyCoverageVertices : 0f,
                _colliders.Count,
                _proxyCoverageAfter,
                _proxyCoverageVertices > 0 ? 100f * _proxyCoverageAfter / _proxyCoverageVertices : 0f,
                _proxyCoverageByBone));
        }

        private string ProxyRadiiText()
        {
            var parts = new List<string>();
            for (var i = 0; i < _jointProxies.Count; i++)
            {
                var p = _jointProxies[i];
                if (p.Created)
                {
                    parts.Add(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} {1:0.000} m capsule ({2} vertices, radial median {3:0.000}, p95 {4:0.000}, max {5:0.000}, span {6:0.000} m)",
                        p.Name, p.ColliderRadius, p.Vertices, p.RadialMedian, p.RadialP95, p.Radius, p.SpanM));
                }
                else
                {
                    parts.Add(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} {1:0.000} m ({2} vertices, radial median {3:0.000}, p95 {4:0.000}, span {5:0.000} m)",
                        p.Name, p.Radius, p.Vertices, p.RadialMedian, p.RadialP95, p.SpanM));
                }
            }

            return string.Join("; ", parts);
        }

        private string ProxySpanText()
        {
            var parts = new List<string>();
            for (var i = 0; i < _jointProxies.Count; i++)
            {
                parts.Add(_jointProxies[i].Name + ": " + _jointProxies[i].Axis);
            }

            return string.Join("; ", parts);
        }

        private string ProxyAdjacentGapText()
        {
            var parts = new List<string>();
            if (_proxyAdjacentWorstGap.Length == ProxyAdjacentPairs.Length)
            {
                for (var p = 0; p < ProxyAdjacentPairs.Length; p++)
                {
                    if (float.IsInfinity(_proxyAdjacentWorstGap[p]))
                    {
                        continue;
                    }

                    parts.Add(ProxyAdjacentPairs[p][0] + "/" + ProxyAdjacentPairs[p][1] + " " + _proxyAdjacentWorstGap[p].ToString("0.000", CultureInfo.InvariantCulture));
                }
            }

            return string.Join(", ", parts);
        }

        private string LimbExtentsText()
        {
            var parts = new List<string>();
            for (var i = 0; i < _limbExtents.Count; i++)
            {
                var e = _limbExtents[i];
                parts.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}: {1} verts, radial median {2:0.000} p95 {3:0.000} max {4:0.000} m (head t<{5:0.00}: {6:0.000}, covered {7:0.000}), t {8:0.00}..{9:0.00}, 0.1-t bins {10}",
                    e.Name,
                    e.Vertices,
                    e.RadialMedian,
                    e.RadialP95,
                    e.RadialMax,
                    e.HeadFraction,
                    e.RadialMaxHead,
                    e.RadialMaxCovered,
                    e.TMin,
                    e.TMax,
                    e.Profile));
            }

            return string.Join("; ", parts);
        }

        private string SurfaceByColliderText()
        {
            var parts = new List<string>();
            for (var i = 0; i < _colliders.Count; i++)
            {
                parts.Add(_colliders[i].Name + " " + _surfaceByCollider[i]);
            }

            return string.Join(", ", parts);
        }

        private string SurfaceMaxDepthByColliderText()
        {
            var parts = new List<string>();
            for (var i = 0; i < _colliders.Count; i++)
            {
                parts.Add(_colliders[i].Name + " " + _surfaceMaxDepthByCollider[i].ToString("0.000", CultureInfo.InvariantCulture));
            }

            return string.Join(", ", parts);
        }

        /// <summary>
        /// True when the two capsules are two segments of the same arm (two of the ten arm-end
        /// capsules - hand, forearm, wrist, palm, elbow - on the same side): their axes meet at the
        /// elbow or wrist joint, so the exclusion gap between two of them is not a squeeze (a
        /// particle inside two arm-end capsules is simply inside the arm). Capsules that are not
        /// arm-end capsules (legs, hips, pelvis) are never adjacent.
        /// </summary>
        private static bool AreAdjacentArmColliders(string arm, string other)
        {
            if (Array.IndexOf(ArmLimbNames, arm) < 0)
            {
                return false;
            }

            var side = arm.StartsWith("left", StringComparison.Ordinal) ? "left" : "right";
            if (!other.StartsWith(side, StringComparison.Ordinal))
            {
                return false;
            }

            var tail = other.Substring(side.Length);
            return tail == "UpperArm" || tail == "Forearm" || tail == "Hand" || tail == "Wrist" || tail == "Palm" || tail == "Elbow";
        }

        private static string ArmLimbName(int limb)
        {
            return limb >= 0 && limb < ArmLimbNames.Length ? ArmLimbNames[limb] : "none";
        }

        private string ArmGapPairName(int limb, int collider)
        {
            if (limb < 0 || collider < 0 || collider >= _colliders.Count)
            {
                return "none";
            }

            return ArmLimbNames[limb] + "/" + _colliders[collider].Name;
        }

        private string ArmLimbStatsText()
        {
            var parts = new List<string>();
            for (var limb = 0; limb < ArmLimbCount; limb++)
            {
                var runs = _armLimbRuns[limb] + (_armLimbCurrentRunFrames[limb] > 0 ? 1 : 0);
                parts.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}: {1} frames, {2} samples, max {3:0.000} m @ {4}, {5} runs, longest {6} frames ({7}..{8}, {9} samples, max {10:0.000} m)",
                    ArmLimbNames[limb],
                    _armLimbFrames[limb],
                    _armLimbSamples[limb],
                    _armLimbMaxDepth[limb],
                    _armLimbMaxDepthFrame[limb],
                    runs,
                    _armLimbLongestRunFrames[limb],
                    _armLimbLongestRunFirstFrame[limb],
                    _armLimbLongestRunLastFrame[limb],
                    _armLimbLongestRunSamples[limb],
                    _armLimbLongestRunMaxDepth[limb]));
            }

            return string.Join("; ", parts);
        }

        private SequenceSkirtClothReport.MeshSurfaceArmFrame[] ArmSurfaceFrames()
        {
            var frames = new SequenceSkirtClothReport.MeshSurfaceArmFrame[_armSurfaceFrames.Count];
            for (var i = 0; i < _armSurfaceFrames.Count; i++)
            {
                var r = _armSurfaceFrames[i];
                frames[i] = new SequenceSkirtClothReport.MeshSurfaceArmFrame
                {
                    frame = r.Frame,
                    samples = r.Samples,
                    pinnedSamples = r.PinnedSamples,
                    freeSamples = r.FreeSamples,
                    maxDepthM = r.MaxDepth,
                    deepestCollider = ArmLimbName(r.DeepestLimb),
                    leftHandSamples = r.LimbSamples[0],
                    leftHandMaxDepthM = r.LimbMaxDepth[0],
                    rightHandSamples = r.LimbSamples[1],
                    rightHandMaxDepthM = r.LimbMaxDepth[1],
                    leftForearmSamples = r.LimbSamples[2],
                    leftForearmMaxDepthM = r.LimbMaxDepth[2],
                    rightForearmSamples = r.LimbSamples[3],
                    rightForearmMaxDepthM = r.LimbMaxDepth[3],
                    leftWristSamples = r.LimbSamples[4],
                    leftWristMaxDepthM = r.LimbMaxDepth[4],
                    rightWristSamples = r.LimbSamples[5],
                    rightWristMaxDepthM = r.LimbMaxDepth[5],
                    leftPalmSamples = r.LimbSamples[6],
                    leftPalmMaxDepthM = r.LimbMaxDepth[6],
                    rightPalmSamples = r.LimbSamples[7],
                    rightPalmMaxDepthM = r.LimbMaxDepth[7],
                    leftElbowSamples = r.LimbSamples[8],
                    leftElbowMaxDepthM = r.LimbMaxDepth[8],
                    rightElbowSamples = r.LimbSamples[9],
                    rightElbowMaxDepthM = r.LimbMaxDepth[9],
                    deepestSample = r.DeepestSample,
                    deepestPinned = r.DeepestPinned,
                    deepestVertexMinAxisM = r.DeepestVertexMinAxis,
                    deepestVertexMinClearanceM = r.DeepestVertexMinClearance,
                    deepestTriangleMaxEdgeM = r.DeepestTriangleMaxEdge,
                    squeezedSamples = r.SqueezedSamples,
                    squeezedPinnedSamples = r.SqueezedPinnedSamples,
                    minEffectiveGapM = float.IsInfinity(r.MinEffectiveGap) ? 0f : r.MinEffectiveGap,
                    minEffectiveGapPair = ArmGapPairName(r.GapLimb, r.GapCollider),
                };
            }

            return frames;
        }

        /// <summary>Shortest distance between two 3D line segments (Ericson, Real-Time Collision Detection).</summary>
        private static float SegmentSegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            var d1 = q1 - p1;
            var d2 = q2 - p2;
            var r = p1 - p2;
            var a = Vector3.Dot(d1, d1);
            var e = Vector3.Dot(d2, d2);
            var f = Vector3.Dot(d2, r);
            const float eps = 1e-8f;
            float s;
            float t;
            if (a <= eps && e <= eps)
            {
                return Vector3.Distance(p1, p2);
            }

            if (a <= eps)
            {
                s = 0f;
                t = Mathf.Clamp01(f / e);
            }
            else
            {
                var c = Vector3.Dot(d1, r);
                if (e <= eps)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else
                {
                    var b = Vector3.Dot(d1, d2);
                    var denom = a * e - b * b;
                    s = denom > eps ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f)
                    {
                        t = 0f;
                        s = Mathf.Clamp01(-c / a);
                    }
                    else if (t > 1f)
                    {
                        t = 1f;
                        s = Mathf.Clamp01((b - c) / a);
                    }
                }
            }

            return Vector3.Distance(p1 + d1 * s, p2 + d2 * t);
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
        /// Rewrites the skirt of a world-space snapshot mesh to the cloth deformation. Every fine
        /// cloth vertex (the subdivided mesh) is moved to its particle-blended position
        /// (<c>Translate(particle) x particleBindPose</c>, the formula Obi's UpdateClothMeshJob
        /// evaluates; cloth particle orientations are identity): the 138 source skirt vertices
        /// keep their indices in the world mesh, the new fine vertices are appended after the
        /// existing vertices, and the 220 source skirt triangles of the skirt sub-mesh are
        /// replaced by the subdivided triangles, so the drawn silhouette and the mesh-surface
        /// measurement are the fine cloth surface. Normals, UVs and tangents of the new vertices
        /// are the barycentric blends the subdivision computed.
        /// </summary>
        public void WriteSkirtVertices(SkinnedMeshRenderer renderer, Mesh worldMesh)
        {
            if (_disposed || worldMesh == null || renderer != _skirt.renderer)
            {
                return;
            }

            UpdateSkirtDeformation();
            var worldVertices = worldMesh.vertices;
            var baseCount = worldVertices.Length;
            var extra = _skirtVertices.Length - _sourceVertexCount;
            var newVertices = new Vector3[baseCount + extra];
            Array.Copy(worldVertices, newVertices, baseCount);

            var worldNormals = worldMesh.normals;
            Vector3[] newNormals = null;
            if (worldNormals != null && worldNormals.Length == baseCount)
            {
                newNormals = new Vector3[baseCount + extra];
                Array.Copy(worldNormals, newNormals, baseCount);
            }

            var worldUv = worldMesh.uv;
            Vector2[] newUv = null;
            if (worldUv != null && worldUv.Length == baseCount)
            {
                newUv = new Vector2[baseCount + extra];
                Array.Copy(worldUv, newUv, baseCount);
            }

            var worldTangents = worldMesh.tangents;
            Vector4[] newTangents = null;
            if (worldTangents != null && worldTangents.Length == baseCount)
            {
                newTangents = new Vector4[baseCount + extra];
                Array.Copy(worldTangents, newTangents, baseCount);
            }

            var rendererMatrix = renderer.transform.localToWorldMatrix;
            for (var v = 0; v < _sourceVertexCount; v++)
            {
                newVertices[_skirt.vertices[v]] = _skirtDeformed[v];
            }

            for (var v = _sourceVertexCount; v < _skirtVertices.Length; v++)
            {
                var w = baseCount + (v - _sourceVertexCount);
                newVertices[w] = _skirtDeformed[v];
                if (newNormals != null)
                {
                    newNormals[w] = rendererMatrix.MultiplyVector(_fineNormalsLocal[v]).normalized;
                }

                if (newUv != null)
                {
                    newUv[w] = _fineUv[v];
                }

                if (newTangents != null)
                {
                    newTangents[w] = _fineTangents[v];
                }
            }

            worldMesh.vertices = newVertices;
            if (newNormals != null)
            {
                worldMesh.normals = newNormals;
            }

            if (newUv != null)
            {
                worldMesh.uv = newUv;
            }

            if (newTangents != null)
            {
                worldMesh.tangents = newTangents;
            }

            var submeshIndex = _skirt.submeshIndex;
            if (submeshIndex >= 0 && submeshIndex < worldMesh.subMeshCount)
            {
                var triangles = worldMesh.GetTriangles(submeshIndex);
                var kept = new List<int>(triangles.Length + _fineTriangles.Length);
                for (var t = 0; t + 2 < triangles.Length; t += 3)
                {
                    if (_skirtTriangleKeys.Contains(TriangleKey(triangles[t], triangles[t + 1], triangles[t + 2])))
                    {
                        continue;
                    }

                    kept.Add(triangles[t]);
                    kept.Add(triangles[t + 1]);
                    kept.Add(triangles[t + 2]);
                }

                for (var t = 0; t + 2 < _fineTriangles.Length; t += 3)
                {
                    for (var k = 0; k < 3; k++)
                    {
                        var f = _fineTriangles[t + k];
                        kept.Add(f < _sourceVertexCount ? _skirt.vertices[f] : baseCount + (f - _sourceVertexCount));
                    }
                }

                worldMesh.SetTriangles(kept, submeshIndex);
            }

            worldMesh.RecalculateBounds();
        }

        /// <summary>Debug frame selection and snapshot (see ISkirtClothRig.OfferDebugFrame).</summary>
        public bool OfferDebugFrame(int frame)
        {
            if (!_debugCloth || _surfaceSampleCount == 0)
            {
                return false;
            }

            var better = _debugFrame == null
                || _frameDebugMaxDepth > _debugBestMaxDepth + 1e-6f
                || (Mathf.Abs(_frameDebugMaxDepth - _debugBestMaxDepth) <= 1e-6f && _frameDebugMinClearance < _debugBestMinClearance - 1e-6f);
            if (!better)
            {
                return false;
            }

            _debugBestMaxDepth = _frameDebugMaxDepth;
            _debugBestMinClearance = _frameDebugMinClearance;

            _debugFrame = BuildDebugFrame(frame);
            return true;
        }

        /// <summary>The diagnostic debug frame of the frame just stepped (T-001289); null without diagnostics.</summary>
        public SkirtClothDebugFrame CaptureDiagnosticFrame(int frame)
        {
            return _penetrationDiagnostics ? BuildDebugFrame(frame) : null;
        }

        private SkirtClothDebugFrame BuildDebugFrame(int frame)
        {
            var colliderCount = 0;
            for (var c = 0; c < _colliders.Count; c++)
            {
                if (_colliders[c].Length >= 1e-5f)
                {
                    colliderCount++;
                }
            }

            var debugFrame = new SkirtClothDebugFrame
            {
                Frame = frame,
                MaxPenetrationM = _frameDebugMaxDepth,
                MinClearanceM = float.IsInfinity(_frameDebugMinClearance) ? float.NaN : _frameDebugMinClearance,
                SurfaceSamples = _surfaceSampleCount,
                ParticlePositions = new Vector3[_particleCount],
                ParticlePinned = new bool[_particleCount],
                ColliderHeads = new Vector3[colliderCount],
                ColliderTails = new Vector3[colliderCount],
                ColliderRadii = new float[colliderCount],
                ColliderThicknessM = new float[colliderCount],
                ColliderNames = new string[colliderCount],
                MarkerPositions = _frameMarkerPositions.ToArray(),
                MarkerDepths = _frameMarkerDepths.ToArray(),
                MarkerPinned = _frameMarkerPinned.ToArray(),
                BodyMarkerPositions = _frameBodyMarkerPositions.ToArray(),
                BodyMarkerDepths = _frameBodyMarkerDepths.ToArray(),
                BodyMarkerPinned = _frameBodyMarkerPinned.ToArray(),
            };
            for (var i = 0; i < _particleCount; i++)
            {
                var p = _solver.positions[_solverIndex[i]];
                debugFrame.ParticlePositions[i] = new Vector3(p.x, p.y, p.z);
                debugFrame.ParticlePinned[i] = _isPinned[i];
            }

            var index = 0;
            for (var c = 0; c < _colliders.Count; c++)
            {
                var collider = _colliders[c];
                if (collider.Length < 1e-5f)
                {
                    continue;
                }

                debugFrame.ColliderHeads[index] = collider.HeadWorld;
                debugFrame.ColliderTails[index] = collider.TailWorld;
                debugFrame.ColliderRadii[index] = collider.Radius;
                debugFrame.ColliderThicknessM[index] = collider.Thickness;
                debugFrame.ColliderNames[index] = collider.Name;
                index++;
            }

            if (_penetrationDiagnostics)
            {
                var skinRegions = new string[_frameSkinMarkerRegions.Count];
                for (var i = 0; i < skinRegions.Length; i++)
                {
                    skinRegions[i] = PenetrationRegionNames[_frameSkinMarkerRegions[i]];
                }

                debugFrame.SkinMarkerPositions = _frameSkinMarkerPositions.ToArray();
                debugFrame.SkinMarkerDepths = _frameSkinMarkerDepths.ToArray();
                debugFrame.SkinMarkerPinned = _frameSkinMarkerPinned.ToArray();
                debugFrame.SkinMarkerRegions = skinRegions;
                debugFrame.SkinMarkerOutsideAllCapsules = _frameSkinMarkerOutside.ToArray();
                debugFrame.ClothMarkerPositions = _frameClothMarkerPositions.ToArray();
                debugFrame.ClothMarkerDepths = _frameClothMarkerDepths.ToArray();
                debugFrame.ClothMarkerPinned = _frameClothMarkerPinned.ToArray();
                debugFrame.SkinBoundarySegments = BoundarySegments(_skinBoundaryEdges);
                debugFrame.ClothBoundarySegments = BoundarySegments(_clothBoundaryEdges);
                debugFrame.SkinWorstSample = _frameDiagWorstSkinSample;
                debugFrame.SkinWorstDepthM = _frameDiagWorstSkinDepth;
                if (_frameDiagWorstSkinTriangle >= 0 && _frameDiagWorstSkinTriangle < _bodySkinTriangleCount)
                {
                    var tri = _frameDiagWorstSkinTriangle;
                    debugFrame.SkinWorstTriangle = new[]
                    {
                        _bodyWorld[_bodyTriangleVertices[tri * 3]],
                        _bodyWorld[_bodyTriangleVertices[tri * 3 + 1]],
                        _bodyWorld[_bodyTriangleVertices[tri * 3 + 2]],
                    };
                    debugFrame.SkinWorstRegion = PenetrationRegionNames[_skinTriangleRegion[tri]];
                    debugFrame.SkinWorstInfluenceCount = _skinTriangleInfluenceCount[tri];
                    debugFrame.SkinWorstDominantWeight = _skinTriangleDominantWeight[tri];
                }

                for (var i = _penetrationSamples.Count - 1; i >= 0; i--)
                {
                    var sample = _penetrationSamples[i];
                    if (sample.Frame != frame)
                    {
                        break;
                    }

                    if (sample.Sample != _frameDiagWorstSkinSample)
                    {
                        continue;
                    }

                    debugFrame.SkinWorstCapsule = sample.Capsule >= 0 && sample.Capsule < _colliders.Count ? _colliders[sample.Capsule].Name : string.Empty;
                    debugFrame.SkinWorstCapsuleSignedDistanceM = sample.CapsuleSignedDistance;
                    debugFrame.SkinWorstJoint = sample.Joint >= 0 && sample.Joint < _humanoidJointNames.Length ? _humanoidJointNames[sample.Joint] : string.Empty;
                    debugFrame.SkinWorstJointDistanceM = sample.JointDistance;
                    break;
                }
            }

            return debugFrame;
        }

        private Vector3[] BoundarySegments(int[] edges)
        {
            if (edges == null || edges.Length == 0)
            {
                return new Vector3[0];
            }

            var segments = new Vector3[edges.Length];
            for (var i = 0; i < edges.Length; i++)
            {
                var vertex = edges[i];
                segments[i] = vertex >= 0 && vertex < _bodyWorld.Length ? _bodyWorld[vertex] : Vector3.zero;
            }

            return segments;
        }

        /// <summary>The debug geometry of the frame OfferDebugFrame last accepted (see ISkirtClothRig.DebugFrame).</summary>
        public SkirtClothDebugFrame DebugFrame => _debugFrame;

        /// <summary>T-001289: nearest-rank 95th percentile (sorted ascending, index ceil(0.95 n) - 1); 0 for an empty list.</summary>
        private static float NearestRankPercentile95(List<float> values)
        {
            if (values == null || values.Count == 0)
            {
                return 0f;
            }

            var sorted = new List<float>(values);
            sorted.Sort();
            var index = (int)Math.Ceiling(0.95 * sorted.Count) - 1;
            if (index < 0)
            {
                index = 0;
            }

            if (index >= sorted.Count)
            {
                index = sorted.Count - 1;
            }

            return sorted[index];
        }

        /// <summary>T-001289: median of a list (mean of the two middle values for an even count); 0 for an empty list.</summary>
        private static float MedianValue(List<float> values)
        {
            if (values == null || values.Count == 0)
            {
                return 0f;
            }

            var sorted = new List<float>(values);
            sorted.Sort();
            var middle = sorted.Count / 2;
            return sorted.Count % 2 == 0 ? 0.5f * (sorted[middle - 1] + sorted[middle]) : sorted[middle];
        }

        private static float MaxValue(List<float> values)
        {
            var best = 0f;
            if (values == null)
            {
                return best;
            }

            for (var i = 0; i < values.Count; i++)
            {
                if (values[i] > best)
                {
                    best = values[i];
                }
            }

            return best;
        }

        private string CapsuleName(int index)
        {
            return index >= 0 && index < _colliders.Count ? _colliders[index].Name : string.Empty;
        }

        private string JointName(int index)
        {
            return index >= 0 && index < _humanoidJointNames.Length ? _humanoidJointNames[index] : string.Empty;
        }

        private string WritePenetrationSampleCsv()
        {
            if (string.IsNullOrEmpty(SkirtCloth.OutputDirectory))
            {
                return string.Empty;
            }

            var safe = string.IsNullOrEmpty(_characterName) ? "character" : _characterName;
            var fileName = "penetration-samples-" + safe + ".csv";
            try
            {
                Directory.CreateDirectory(SkirtCloth.OutputDirectory);
                using (var writer = new StreamWriter(Path.Combine(SkirtCloth.OutputDirectory, fileName)))
                {
                    writer.WriteLine("frame,sample,pinned,region,skin_triangle,skin_depth_m,x,y,z,outside_all_capsules,nearest_capsule,capsule_signed_distance_m,influence_count,dominant_weight,nearest_joint,nearest_joint_distance_m");
                    for (var i = 0; i < _penetrationSamples.Count; i++)
                    {
                        var s = _penetrationSamples[i];
                        writer.WriteLine(string.Format(
                            CultureInfo.InvariantCulture,
                            "{0},{1},{2},{3},{4},{5:0.000000},{6:0.000000},{7:0.000000},{8:0.000000},{9},{10},{11:0.000000},{12},{13:0.000000},{14},{15:0.000000}",
                            s.Frame,
                            s.Sample,
                            s.Pinned ? 1 : 0,
                            PenetrationRegionNames[s.Region],
                            s.Triangle,
                            s.Depth,
                            s.Position.x,
                            s.Position.y,
                            s.Position.z,
                            s.OutsideAllCapsules ? 1 : 0,
                            CapsuleName(s.Capsule),
                            s.CapsuleSignedDistance,
                            s.InfluenceCount,
                            s.DominantWeight,
                            JointName(s.Joint),
                            s.JointDistance));
                    }
                }

                return fileName;
            }
            catch (Exception exception)
            {
                Console.WriteLine("SKIRT-CLOTH penetration diagnostics CSV failed: " + exception.Message);
                return string.Empty;
            }
        }

        /// <summary>
        /// T-001289: builds the spatial and temporal skin-penetration report from the samples
        /// recorded during the run: per-region and per-capsule totals, the coverage cause split
        /// (outside all capsules = missing coverage; inside a capsule but still penetrated =
        /// solver / contact-resolution failure), the skinning evidence, and one row per frame
        /// with skin penetration. Also writes the per-sample CSV into the output directory.
        /// </summary>
        private SequencePenetrationDiagnosticsReport BuildPenetrationDiagnosticsReport()
        {
            var report = new SequencePenetrationDiagnosticsReport();
            if (!_penetrationDiagnostics)
            {
                report.enabled = false;
                report.note = "off (-vcPenetrationDiagnostics off)";
                return report;
            }

            report.enabled = true;
            report.method = "every skirt-surface sample of the body-mesh metric (9,900 samples per frame: 45 per skirt triangle at 8 subdivisions) whose skin-layer 24-direction algebraic crossing vote is above 0.5; the sample position is the same barycentric point on the deformed cloth surface the skin-layer metric measures; each sample's depth is the distance to the nearest skin-layer triangle";
            report.regionRule = "region of the sample's nearest skin-layer triangle: the anatomical region of the humanoid bones carrying the largest summed skin weight over the triangle's three vertices (weights on non-humanoid bones count toward other/unclassified); pelvis = Hips, abdomen = Spine, chest = Chest/UpperChest, upper legs = Left/RightUpperLeg, lower legs = Left/RightLowerLeg, arms = shoulders, upper/lower arms, hands and fingers, other/unclassified = neck, head, eyes, jaw, feet, toes, non-humanoid bones or no weight; ties resolve in the listed region order; all seven regions are reported including other/unclassified";
            report.coverageRule = "nearest existing capsule = the production capsule with the smallest signed distance to its surface (distance to the capsule axis segment minus the capsule radius; negative inside, the same radius the capsule proxy metric uses; the 2 mm solver contact thickness is not added); outside all capsules = missing coverage (signed distance > 0 to every capsule); inside a capsule but still penetrated = solver / contact-resolution failure (at least one capsule surface contains the sample)";
            report.skinningRule = "nearest skin triangle evidence: influence count = the largest number of non-zero bone-weight entries over its three vertices; dominant weight = the largest single-bone weight over its three vertices; blendedShare = share of samples whose triangle influence count is at least 2; dominantWeightBelowHalfShare = share with dominant weight below 0.5; nearest humanoid joint = nearest bone origin among the VRM humanoid's bones (finger joints included) to the sample position; jointDistanceMedianM is the median and jointDistanceWithin3cmShare the share within 0.03 m";
            report.percentileRule = "p95 = nearest-rank 95th percentile of the sample depths (sorted ascending, index ceil(0.95 n) - 1); median = the middle value (mean of the two middle values for an even count)";
            report.regionOrder = string.Join(", ", PenetrationRegionNames);

            var total = _penetrationSamples.Count;
            var capsuleCount = _colliders.Count;
            var regionDepths = new List<float>[PenetrationRegionCount];
            var regionJointDepths = new List<float>[PenetrationRegionCount];
            var regionPinned = new int[PenetrationRegionCount];
            var regionOutside = new int[PenetrationRegionCount];
            var regionBlended = new int[PenetrationRegionCount];
            var regionLowDominant = new int[PenetrationRegionCount];
            var regionNearJoint = new int[PenetrationRegionCount];
            var regionDeep1 = new int[PenetrationRegionCount];
            var regionDeep2 = new int[PenetrationRegionCount];
            var regionDominantSum = new double[PenetrationRegionCount];
            for (var r = 0; r < PenetrationRegionCount; r++)
            {
                regionDepths[r] = new List<float>();
                regionJointDepths[r] = new List<float>();
            }

            var capsuleSamples = new int[capsuleCount];
            var capsuleOutside = new int[capsuleCount];
            var capsuleInside = new int[capsuleCount];
            var capsuleDeep1 = new int[capsuleCount];
            var capsuleDepths = new List<float>[capsuleCount];
            var capsuleSignedSum = new double[capsuleCount];
            for (var c = 0; c < capsuleCount; c++)
            {
                capsuleDepths[c] = new List<float>();
            }

            var allDepths = new List<float>(total);
            var outsideTotal = 0;
            var insideTotal = 0;
            var pinnedTotal = 0;
            var deeper1 = 0;
            var deeper2 = 0;

            var frameCount = _penetrationFrameRecords.Count;
            var frameReports = new PenetrationDiagnosticFrame[frameCount];
            var sampleIndex = 0;
            for (var f = 0; f < frameCount; f++)
            {
                var record = _penetrationFrameRecords[f];
                var frameDepths = new List<float>();
                var frameRegionDepths = new List<float>[PenetrationRegionCount];
                var frameRegionCount = new int[PenetrationRegionCount];
                var frameRegionMax = new float[PenetrationRegionCount];
                for (var r = 0; r < PenetrationRegionCount; r++)
                {
                    frameRegionDepths[r] = new List<float>();
                }

                var frameOutside = 0;
                var frameInside = 0;
                var frameDeep1 = 0;
                var frameDeep2 = 0;
                var worstFound = false;
                var worst = default(SkinPenetrationSample);
                while (sampleIndex < total && _penetrationSamples[sampleIndex].Frame == record.Frame)
                {
                    var s = _penetrationSamples[sampleIndex];
                    sampleIndex++;
                    var region = s.Region >= 0 && s.Region < PenetrationRegionCount ? s.Region : PenetrationRegionOther;
                    frameDepths.Add(s.Depth);
                    frameRegionDepths[region].Add(s.Depth);
                    frameRegionCount[region]++;
                    if (s.Depth > frameRegionMax[region])
                    {
                        frameRegionMax[region] = s.Depth;
                    }

                    if (s.Depth > 0.01f)
                    {
                        frameDeep1++;
                    }

                    if (s.Depth > 0.02f)
                    {
                        frameDeep2++;
                    }

                    if (s.OutsideAllCapsules)
                    {
                        frameOutside++;
                    }
                    else
                    {
                        frameInside++;
                    }

                    if (!worstFound || s.Depth > worst.Depth)
                    {
                        worst = s;
                        worstFound = true;
                    }

                    allDepths.Add(s.Depth);
                    regionDepths[region].Add(s.Depth);
                    regionJointDepths[region].Add(s.JointDistance);
                    if (s.Pinned)
                    {
                        pinnedTotal++;
                        regionPinned[region]++;
                    }

                    if (s.OutsideAllCapsules)
                    {
                        outsideTotal++;
                        regionOutside[region]++;
                    }
                    else
                    {
                        insideTotal++;
                    }

                    if (s.Depth > 0.01f)
                    {
                        deeper1++;
                        regionDeep1[region]++;
                    }

                    if (s.Depth > 0.02f)
                    {
                        deeper2++;
                        regionDeep2[region]++;
                    }

                    if (s.InfluenceCount >= 2)
                    {
                        regionBlended[region]++;
                    }

                    if (s.DominantWeight < 0.5f)
                    {
                        regionLowDominant[region]++;
                    }

                    regionDominantSum[region] += s.DominantWeight;
                    if (s.JointDistance <= 0.03f)
                    {
                        regionNearJoint[region]++;
                    }

                    if (s.Capsule >= 0 && s.Capsule < capsuleCount)
                    {
                        capsuleSamples[s.Capsule]++;
                        capsuleDepths[s.Capsule].Add(s.Depth);
                        capsuleSignedSum[s.Capsule] += s.CapsuleSignedDistance;
                        if (s.OutsideAllCapsules)
                        {
                            capsuleOutside[s.Capsule]++;
                        }
                        else
                        {
                            capsuleInside[s.Capsule]++;
                        }

                        if (s.Depth > 0.01f)
                        {
                            capsuleDeep1[s.Capsule]++;
                        }
                    }
                }

                var frameReport = new PenetrationDiagnosticFrame
                {
                    frame = record.Frame,
                    samples = record.SkinSamples,
                    pinnedSamples = record.SkinPinnedSamples,
                    freeSamples = record.SkinSamples - record.SkinPinnedSamples,
                    maxDepthM = MaxValue(frameDepths),
                    p95DepthM = NearestRankPercentile95(frameDepths),
                    deeperThan1cm = frameDeep1,
                    deeperThan2cm = frameDeep2,
                    outsideAllCapsules = frameOutside,
                    insideCapsule = frameInside,
                    wholeSamples = record.WholeSamples,
                    bothLayers = record.Both,
                    neitherLayer = record.Neither,
                    layerOnly = record.LayerOnly,
                    clothSamples = record.ClothSamples,
                    pelvisSamples = frameRegionCount[PenetrationRegionPelvis],
                    pelvisMaxDepthM = frameRegionMax[PenetrationRegionPelvis],
                    pelvisP95DepthM = NearestRankPercentile95(frameRegionDepths[PenetrationRegionPelvis]),
                    abdomenSamples = frameRegionCount[PenetrationRegionAbdomen],
                    abdomenMaxDepthM = frameRegionMax[PenetrationRegionAbdomen],
                    abdomenP95DepthM = NearestRankPercentile95(frameRegionDepths[PenetrationRegionAbdomen]),
                    chestSamples = frameRegionCount[PenetrationRegionChest],
                    chestMaxDepthM = frameRegionMax[PenetrationRegionChest],
                    chestP95DepthM = NearestRankPercentile95(frameRegionDepths[PenetrationRegionChest]),
                    upperLegSamples = frameRegionCount[PenetrationRegionUpperLegs],
                    upperLegsMaxDepthM = frameRegionMax[PenetrationRegionUpperLegs],
                    upperLegsP95DepthM = NearestRankPercentile95(frameRegionDepths[PenetrationRegionUpperLegs]),
                    lowerLegSamples = frameRegionCount[PenetrationRegionLowerLegs],
                    lowerLegsMaxDepthM = frameRegionMax[PenetrationRegionLowerLegs],
                    lowerLegsP95DepthM = NearestRankPercentile95(frameRegionDepths[PenetrationRegionLowerLegs]),
                    armSamples = frameRegionCount[PenetrationRegionArms],
                    armsMaxDepthM = frameRegionMax[PenetrationRegionArms],
                    armsP95DepthM = NearestRankPercentile95(frameRegionDepths[PenetrationRegionArms]),
                    otherSamples = frameRegionCount[PenetrationRegionOther],
                    otherMaxDepthM = frameRegionMax[PenetrationRegionOther],
                    otherP95DepthM = NearestRankPercentile95(frameRegionDepths[PenetrationRegionOther]),
                };
                if (worstFound)
                {
                    var worstRegion = worst.Region >= 0 && worst.Region < PenetrationRegionCount ? worst.Region : PenetrationRegionOther;
                    frameReport.worstSample = worst.Sample;
                    frameReport.worstRegion = PenetrationRegionNames[worstRegion];
                    frameReport.worstCapsule = CapsuleName(worst.Capsule);
                    frameReport.worstCapsuleSignedDistanceM = worst.CapsuleSignedDistance;
                    frameReport.worstOutsideAllCapsules = worst.OutsideAllCapsules;
                    frameReport.worstJoint = JointName(worst.Joint);
                    frameReport.worstJointDistanceM = worst.JointDistance;
                    frameReport.worstInfluenceCount = worst.InfluenceCount;
                    frameReport.worstDominantWeight = worst.DominantWeight;
                }

                frameReports[f] = frameReport;
            }

            var regions = new PenetrationRegionReport[PenetrationRegionCount];
            for (var r = 0; r < PenetrationRegionCount; r++)
            {
                var n = regionDepths[r].Count;
                regions[r] = new PenetrationRegionReport
                {
                    region = PenetrationRegionNames[r],
                    samples = n,
                    shareOfSkinPenetration = total > 0 ? n / (float)total : 0f,
                    maxDepthM = MaxValue(regionDepths[r]),
                    p95DepthM = NearestRankPercentile95(regionDepths[r]),
                    deeperThan1cm = regionDeep1[r],
                    deeperThan2cm = regionDeep2[r],
                    pinnedSamples = regionPinned[r],
                    freeSamples = n - regionPinned[r],
                    outsideAllCapsules = regionOutside[r],
                    insideCapsule = n - regionOutside[r],
                    blendedShare = n > 0 ? regionBlended[r] / (float)n : 0f,
                    dominantWeightMean = n > 0 ? (float)(regionDominantSum[r] / n) : 0f,
                    dominantWeightBelowHalfShare = n > 0 ? regionLowDominant[r] / (float)n : 0f,
                    jointDistanceMedianM = MedianValue(regionJointDepths[r]),
                    jointDistanceWithin3cmShare = n > 0 ? regionNearJoint[r] / (float)n : 0f,
                };
            }

            var capsules = new PenetrationCapsuleReport[capsuleCount];
            for (var c = 0; c < capsuleCount; c++)
            {
                var n = capsuleSamples[c];
                capsules[c] = new PenetrationCapsuleReport
                {
                    capsule = CapsuleName(c),
                    samples = n,
                    outsideSamples = capsuleOutside[c],
                    insideSamples = capsuleInside[c],
                    maxDepthM = MaxValue(capsuleDepths[c]),
                    p95DepthM = NearestRankPercentile95(capsuleDepths[c]),
                    deeperThan1cm = capsuleDeep1[c],
                    meanSignedDistanceToSurfaceM = n > 0 ? (float)(capsuleSignedSum[c] / n) : 0f,
                };
            }

            var sorted = new List<SkinPenetrationSample>(_penetrationSamples);
            sorted.Sort((a, b) =>
            {
                var depthOrder = b.Depth.CompareTo(a.Depth);
                if (depthOrder != 0)
                {
                    return depthOrder;
                }

                var frameOrder = a.Frame.CompareTo(b.Frame);
                return frameOrder != 0 ? frameOrder : a.Sample.CompareTo(b.Sample);
            });
            var worstCount = Math.Min(10, sorted.Count);
            var worstSamples = new PenetrationWorstSampleReport[worstCount];
            for (var i = 0; i < worstCount; i++)
            {
                var s = sorted[i];
                var region = s.Region >= 0 && s.Region < PenetrationRegionCount ? s.Region : PenetrationRegionOther;
                worstSamples[i] = new PenetrationWorstSampleReport
                {
                    frame = s.Frame,
                    sample = s.Sample,
                    pinned = s.Pinned,
                    region = PenetrationRegionNames[region],
                    depthM = s.Depth,
                    skinTriangle = s.Triangle,
                    nearestCapsule = CapsuleName(s.Capsule),
                    nearestCapsuleSignedDistanceM = s.CapsuleSignedDistance,
                    outsideAllCapsules = s.OutsideAllCapsules,
                    influenceCount = s.InfluenceCount,
                    dominantWeight = s.DominantWeight,
                    nearestJoint = JointName(s.Joint),
                    nearestJointDistanceM = s.JointDistance,
                    x = s.Position.x,
                    y = s.Position.y,
                    z = s.Position.z,
                };
            }

            var worstCountFrame = -1;
            var worstCountSamples = -1;
            for (var f = 0; f < frameReports.Length; f++)
            {
                if (frameReports[f].samples > worstCountSamples)
                {
                    worstCountSamples = frameReports[f].samples;
                    worstCountFrame = frameReports[f].frame;
                }
            }

            report.skinInsideSamples = _bodySkinInsideSamples;
            report.samplesClassified = total;
            report.samplesOutsideAllCapsules = outsideTotal;
            report.samplesInsideCapsuleButPenetrated = insideTotal;
            report.framesWithSkinPenetration = frameCount;
            report.firstFrame = frameCount > 0 ? _penetrationFrameRecords[0].Frame : -1;
            report.lastFrame = frameCount > 0 ? _penetrationFrameRecords[frameCount - 1].Frame : -1;
            report.maxDepthM = _bodySkinWorstDepth;
            report.maxDepthFrame = _bodySkinWorstDepthFrame;
            report.p95DepthM = NearestRankPercentile95(allDepths);
            report.deeperThan1cm = deeper1;
            report.deeperThan2cm = deeper2;
            report.pinnedSamples = pinnedTotal;
            report.freeSamples = total - pinnedTotal;
            report.bothLayerSamples = (int)_bodyMeshInsideBothLayersSamples;
            report.neitherLayerSamples = (int)_bodyMeshInsideNeitherLayerSamples;
            report.layerOnlySamples = (int)_bodyMeshLayerOnlySamples;
            report.worstFrameByDepth = _bodySkinWorstDepthFrame;
            report.worstFrameByCount = worstCountFrame;
            report.worstFrameByCountSamples = worstCountSamples;
            report.regions = regions;
            report.capsules = capsules;
            report.frames = frameReports;
            report.worstSamples = worstSamples;
            report.sampleDataFile = WritePenetrationSampleCsv();
            report.sampleDataRows = total;
            var accountingConsistent = _bodyMeshInsideSamples
                == _bodySkinInsideSamples + _bodyClothInsideSamples - _bodyMeshInsideBothLayersSamples + _bodyMeshInsideNeitherLayerSamples - _bodyMeshLayerOnlySamples;
            report.note = string.Format(
                CultureInfo.InvariantCulture,
                "cross-check: classified {0} skin-penetration samples, the skin-layer metric counted {1} ({2}); clip layer accounting whole {3} = skin {4} + clothing {5} - both {6} + neither {7} - layerOnly {8} ({9})",
                total,
                _bodySkinInsideSamples,
                total == _bodySkinInsideSamples ? "equal" : "MISMATCH",
                _bodyMeshInsideSamples,
                _bodySkinInsideSamples,
                _bodyClothInsideSamples,
                _bodyMeshInsideBothLayersSamples,
                _bodyMeshInsideNeitherLayerSamples,
                _bodyMeshLayerOnlySamples,
                accountingConsistent ? "consistent" : "INCONSISTENT");

            var regionText = new List<string>();
            for (var r = 0; r < PenetrationRegionCount; r++)
            {
                regionText.Add(string.Format(CultureInfo.InvariantCulture, "{0} {1} ({2:0.0}%)", regions[r].region, regions[r].samples, regions[r].shareOfSkinPenetration * 100f));
            }

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH penetration diagnostics: {0} skin samples classified ({1} outside all capsules, {2} inside a capsule but penetrated); regions: {3}; {4} frames ({5}..{6}); max {7:0.0000} m @ frame {8}; p95 {9:0.0000} m; worst frame by count {10} with {11} samples; CSV {12} ({13} rows); {14}",
                total,
                outsideTotal,
                insideTotal,
                string.Join(", ", regionText.ToArray()),
                frameCount,
                report.firstFrame,
                report.lastFrame,
                report.maxDepthM,
                report.maxDepthFrame,
                report.p95DepthM,
                report.worstFrameByCount,
                report.worstFrameByCountSamples,
                report.sampleDataFile,
                report.sampleDataRows,
                report.note));
            return report;
        }

        private SequenceCollisionProfileReport BuildProfileReport()
        {
            var report = new SequenceCollisionProfileReport();
            if (_collisionProfile == null || _profileColliders.Count == 0)
            {
                report.enabled = false;
                report.note = _collisionProfile == null
                    ? (string.IsNullOrEmpty(_collisionProfileError) ? "off (-vcCollisionProfile off)" : _collisionProfileError)
                    : "no primitives selected";
                return report;
            }

            report.enabled = true;
            report.note = string.Empty;
            report.source = SkirtCloth.CollisionProfilePath;
            report.schema = _collisionProfile.schema;
            report.selection = SkirtCloth.CollisionProfileSelection;
            report.primitivesLoaded = _collisionProfile.primitives != null ? _collisionProfile.primitives.Length : 0;
            report.primitivesEnabled = _profileColliders.Count;
            var geometry = new List<string>();
            var overlaps = new List<string>();
            for (var i = 0; i < _profileColliders.Count; i++)
            {
                geometry.Add(CollisionProfileUnity.PrimitiveText(_profileColliders[i].Data));
                overlaps.Add(_profileColliders[i].Id + " " + _profileSurfaceByPrimitive[i] + " samples max " + _profileSurfaceMaxByPrimitive[i].ToString("0.000", CultureInfo.InvariantCulture) + " m");
            }

            report.primitiveGeometry = string.Join("; ", geometry);
            report.coverageVertices = _profileCoverageVertices;
            report.coverageInsideRadius = _profileCoverageInsideRadius;
            report.coverageInsideEffective = _profileCoverageInsideEffective;
            report.coverageByPrimitive = _profileCoverageByPrimitive;
            report.coverageByRegion = _profileCoverageByRegion;
            report.clothSurfaceInsideSamples = _profileSurfaceInside;
            report.clothSurfaceInsidePinnedSamples = _profileSurfaceInsidePinned;
            report.clothSurfaceInsideFreeSamples = _profileSurfaceInsideFree;
            report.clothSurfaceInsideSamplesDeeperThan1cm = _profileSurfaceDeeperThan1cm;
            report.clothSurfaceWorstDepthM = _profileSurfaceWorstDepth;
            report.clothSurfaceWorstDepthFrame = _profileSurfaceWorstFrame;
            report.clothSurfaceWorstDepthPrimitive = _profileSurfaceWorstPrimitive;
            report.clothSurfaceOverlapFrames = _profileSurfaceOverlapFrames;
            report.clothSurfaceOverlapsByPrimitive = string.Join("; ", overlaps);
            report.clothSurfaceSqueezedSamples = _profileSurfaceSqueezed;
            report.minOverlapGapWithBaseM = float.IsInfinity(_profileBaseMinGap) ? 0f : _profileBaseMinGap;
            report.minOverlapGapWithBaseFrame = _profileBaseMinGapFrame;
            report.minOverlapGapWithBasePair = _profileBaseMinGapPair;
            report.overlapWithBaseFrames = _profileBaseOverlapFrames;
            report.syncChecks = _profileSyncChecks;
            report.syncStaleReads = _profileSyncStaleReads;
            report.syncMaxColliderToBoneM = _profileSyncMaxColliderToBone;
            report.syncMaxPhysicsBoundsToBoneM = _profileSyncMaxPhysicsBoundsToBone;
            report.syncMaxObiWorldToBoneM = _profileSyncMaxObiWorldToBone;
            report.syncMaxObiAabbToBoneM = _profileSyncMaxObiAabbToBone;
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH collision profile result: {0} primitives, cloth surface inside {1} samples ({2} deeper than 1 cm, worst {3:0.000} m @ frame {4} {5}), overlap with base capsules {6} frames (min gap {7:0.000} m @ frame {8} {9}), sync {10} checks, {11} stale reads, max collider-to-bone {12:0.000000} m",
                _profileColliders.Count, _profileSurfaceInside, _profileSurfaceDeeperThan1cm, _profileSurfaceWorstDepth, _profileSurfaceWorstFrame, _profileSurfaceWorstPrimitive,
                _profileBaseOverlapFrames, float.IsInfinity(_profileBaseMinGap) ? 0f : _profileBaseMinGap, _profileBaseMinGapFrame, _profileBaseMinGapPair,
                _profileSyncChecks, _profileSyncStaleReads, _profileSyncMaxColliderToBone));
            return report;
        }

        public SequenceSkirtClothReport ToReport()
        {
            if (!_gravityProbe.ok && string.IsNullOrEmpty(_gravityProbe.note))
            {
                _gravityProbe = MeasureGravityFreeFall();
                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "SKIRT-CLOTH gravity probe: solver gravity (0, {0:0.00}, 0) m/s^2; free-fall quad ({1} particles, all constraints and aerodynamics off, damping 0) stepped {2} x {3:0.0000} s: velocity gives {4:0.000} m/s^2, drop {5:0.000} m (semi-implicit Euler expectation {6:0.000} m) {7}",
                    GravityY,
                    _gravityProbe.particles,
                    _gravityProbe.steps,
                    StepSeconds,
                    _gravityProbe.measuredMps2,
                    _gravityProbe.dropM,
                    _gravityProbe.expectedDropM,
                    _gravityProbe.note));
            }

            var hemMaxLift = 0f;
            var hemMaxLiftFrame = -1;
            var hemMinRadial = 0f;
            var hemMinRadialFrame = -1;
            for (var f = 0; f < _hemMeanLiftByFrame.Count; f++)
            {
                if (_hemMeanLiftByFrame[f] > hemMaxLift)
                {
                    hemMaxLift = _hemMeanLiftByFrame[f];
                    hemMaxLiftFrame = f;
                }

                if (_hemMeanRadialChangeByFrame[f] < hemMinRadial)
                {
                    hemMinRadial = _hemMeanRadialChangeByFrame[f];
                    hemMinRadialFrame = f;
                }
            }

            var hemTail = Math.Min(60, _hemMeanLiftByFrame.Count);
            var hemTailLift = 0f;
            var hemTailRadial = 0f;
            for (var f = _hemMeanLiftByFrame.Count - hemTail; f < _hemMeanLiftByFrame.Count; f++)
            {
                hemTailLift += _hemMeanLiftByFrame[f];
                hemTailRadial += _hemMeanRadialChangeByFrame[f];
            }

            if (hemTail > 0)
            {
                hemTailLift /= hemTail;
                hemTailRadial /= hemTail;
            }

            var report = new SequenceSkirtClothReport
            {
                enabled = true,
                rig = string.Format(
                    CultureInfo.InvariantCulture,
                    "Obi 7.2 ObiSkinnedCloth on {0} sub-mesh {1} ({2} source vertices / {3} source triangles subdivided by order {4} to {5} vertices / {6} triangles, {7} welded particles) in an ObiSolver ({8} backend); renderer ObiSkinnedClothRenderer; {9}",
                    _skirt.meshName,
                    _skirt.submeshIndex,
                    _skirt.skirtVertexCount,
                    _skirt.skirtTriangleCount,
                    ClothMeshSubdivision,
                    _skirtVertices.Length,
                    _fineTriangles.Length / 3,
                    _particleCount,
                    _solver.backendType,
                    _solver.GetRenderSystem(Oni.RenderingSystemType.SkinnedCloth) != null
                        ? "skinned-cloth render system registered"
                        : "NO skinned-cloth render system"),
                backend = _solver.backendType.ToString(),
                particles = _particleCount,
                pinnedParticles = _pinParticles.Length,
                pin = string.Format(
                    CultureInfo.InvariantCulture,
                    "waistband particles (particles of the skirt vertices that carry skin weight on the Hips bone: 33 vertices, about 0.3 of their weight) held on the Hips bone by dynamic pin constraints (the ObiPinConstraintsBatch a dynamic ObiParticleAttachment adds): linear compliance {0:0.000}, rotational compliance {1:0.0} (off); the particles keep their inverse mass, so the collision constraint can push the ring out of a thigh or hand and the pin pulls it back",
                    PinCompliance,
                    WaistbandPinRotationalCompliance),
                skirtVertices = _skirtVertices.Length,
                skirtTriangles = _fineTriangles.Length / 3,
                colliders = _colliders.Count,
                colliderBones = ColliderNames(),
                colliderRadiiM = string.Format(CultureInfo.InvariantCulture, "hips {0:0.000}, upperLeg {1:0.000} (starts {2:0.00} of the thigh below the hip joint), lowerLeg {3:0.000}, upperArm {4:0.000}, forearm {5:0.000}, hand {6:0.000} (wrist to middle-finger proximal, else {7:0.000} x the forearm length along the forearm){9}; joint, palm and pelvis proxies measured from the mesh: {8}", HipsColliderRadius, UpperLegRadiusM, UpperLegHeadFraction, LowerLegColliderRadius, UpperArmRadiusM, ForearmRadiusM, HandRadiusM, HandFallbackLengthFraction, ProxyRadiiText(), TorsoColliderText())
                    + (HandCapsuleExtensionM > 0f ? string.Format(CultureInfo.InvariantCulture, "; hand capsule extended {0:0.000} m past its end", HandCapsuleExtensionM) : string.Empty),
                colliderThicknessesM = string.Format(CultureInfo.InvariantCulture, "hips {0:0.000}, upperLeg {1:0.000}, lowerLeg {2:0.000}, upperArm {3:0.000}, forearm {4:0.000}, hand {5:0.000}; joint, palm and pelvis proxies {6:0.000}", ColliderThicknessM, ThighColliderThicknessM, LowerLegColliderThicknessM, UpperArmColliderThicknessM, ForearmColliderThicknessM, HandColliderThicknessM, ColliderThicknessM),
                jointProxies = _jointProxies.Count,
                collisionProfile = BuildProfileReport(),
                penetrationDiagnostics = BuildPenetrationDiagnosticsReport(),
                jointProxyColliders = JointProxyCreatedCount(),
                jointProxySpans = ProxySpanText(),
                jointProxyRadiiM = ProxyRadiiText(),
                proxyCoverageVertices = _proxyCoverageVertices,
                proxyCoverageBefore = _proxyCoverageBefore,
                proxyCoverageAfter = _proxyCoverageAfter,
                proxyCoverageByBone = _proxyCoverageByBone,
                proxyAdjacentPairs = _proxyAdjacentChecked,
                proxyAdjacentWorstGapM = ProxyAdjacentGapText(),
                proxyMaxAdjacentGapM = float.IsInfinity(_proxyMaxAdjacentGap) ? float.NaN : _proxyMaxAdjacentGap,
                proxyMaxAdjacentGapFrame = _proxyMaxAdjacentGapFrame,
                proxyMaxAdjacentGapPair = _proxyMaxAdjacentGapPair,
                syncOrder = SyncOrderText,
                syncFrames = _syncFrames,
                syncChecks = _syncChecks,
                syncMovedChecks = _syncMovedChecks,
                syncStaleReads = _syncStaleReads,
                syncMaxColliderToBoneM = _syncMaxColliderToBone,
                syncMaxColliderToBoneFrame = _syncMaxColliderToBoneFrame,
                syncMaxPhysicsBoundsToBoneM = _syncMaxPhysicsBoundsToBone,
                syncMaxPhysicsBoundsToBoneFrame = _syncMaxPhysicsBoundsToBoneFrame,
                syncMaxObiWorldToBoneM = _syncMaxObiWorldToBone,
                syncMaxObiWorldToBoneFrame = _syncMaxObiWorldToBoneFrame,
                syncMaxObiAabbToBoneM = _syncMaxObiAabbToBone,
                syncMaxObiAabbToBoneFrame = _syncMaxObiAabbToBoneFrame,
                syncMaxMoveM = _syncMaxMove,
                syncMaxMoveFrame = _syncMaxMoveFrame,
                substeps = Substeps,
                contactPasses = ContactPasses,
                stepSeconds = StepSeconds,
                solverSteps = _solverSteps,
                warmupFrames = _warmupFrames,
                gravityY = GravityY,
                damping = SolverDamping,
                skinRadiusM = SkinRadiusValue,
                skinBackstopRadiusM = SkinBackstopRadiusM,
                skinCompliance = SkinComplianceValue,
                clothFriction = ClothStaticFrictionValue,
                clothStaticFriction = ClothStaticFrictionValue,
                clothDynamicFriction = ClothDynamicFrictionValue,
                clothStickiness = SkirtCloth.ClothStickiness,
                clothStickDistance = SkirtCloth.ClothStickDistance,
                bodyFriction = SkirtCloth.BodyFrictionOverride,
                obstacleFriction = SkirtCloth.ObstacleFrictionOverride,
                behaviourMap = BehaviourModeText(),
                behaviourMapMethod = "rest-height fraction h = (rest y - hem min y) / (free max y - hem min y), 0 = hem, 1 = skirt top; leash weight w = smoothstep over [0.42, 0.62] (ramp) or 1 above 0.52 (step); pin weight = 1 on the waistband ring, else smoothstep over [0.82, 1] (ramp) or 1 above 0.91 (step); skin: radius lerp(0.50, 0.15 m, w) and compliance geometric blend 0.05 -> 0.0005 (the waistband ring has w = 0: the pin holds it); pin: ring pins keep compliance 2.0, non-ring particles with pin weight >= 0.12 get a soft pin with compliance 2.0 / weight^2; distance: compression slack = (1 - mean edge weight) x rest length (stretch compliance stays 0); bend: compliance 0.05 -> 0.005 and max bending 0.08 -> 0.02 with weight (written to the solver's merged distance and bending batches after the first step)",
                behaviourPinnedParticles = _pinParticles.Length,
                behaviourSoftPinParticles = _behaviourPinParticles.Length,
                behaviourLeashedParticles = _behaviourLeashedCount,
                behaviourRampParticles = _behaviourRampCount,
                behaviourFreeParticles = _behaviourFreeCount,
                behaviourMeanWeight = _behaviourMeanWeight,
                behaviourSkinRadiusMinM = _behaviourSkinRadiusMin,
                behaviourSkinRadiusMaxM = _behaviourSkinRadiusMax,
                behaviourSkinComplianceMin = _behaviourSkinComplianceMin,
                behaviourSkinComplianceMax = _behaviourSkinComplianceMax,
                behaviourPinComplianceMin = _behaviourPinComplianceMin,
                behaviourPinComplianceMax = _behaviourPinComplianceMax,
                behaviourDistanceSlackMinM = _behaviourDistanceSlackMin,
                behaviourDistanceSlackMaxM = _behaviourDistanceSlackMax,
                behaviourBendComplianceMin = _behaviourBendComplianceMin,
                behaviourBendComplianceMax = _behaviourBendComplianceMax,
                behaviourBendMaxBendingMin = _behaviourBendMaxBendingMin,
                behaviourBendMaxBendingMax = _behaviourBendMaxBendingMax,
                regionSticking = SkirtCloth.RegionSticking ? "on" : "off",
                stickRegion = "upper-leg (thigh) capsules axial t 0.05..0.95 and lower-leg (knee collar) capsules t 0.00..0.25, top-facing (radial up component >= 0.2), collision clearance <= 0.01 m; the offset is recorded in the capsule collider transform's local frame so the held point follows the limb",
                stickCompliance = SkirtCloth.StickCompliance,
                stickReleaseM = SkirtCloth.StickReleaseM,
                stickMaxFrames = SkirtCloth.StickMaxFrames,
                stickActivations = _stickActivations,
                stickReleasesByError = _stickReleasesByError,
                stickReleasesByAge = _stickReleasesByAge,
                stickReleasesByRegion = _stickReleasesByRegion,
                stickMaxActive = _stickMaxActive,
                stickMaxHoldFrames = _stickMaxHoldFrames,
                stickMeanHoldFrames = _stickHoldCount > 0 ? (float)(_stickHoldSum / _stickHoldCount) : float.NaN,
                stickActiveByFrame = _stickActiveByFrame.ToArray(),
                constraintDiagnostics = BuildConstraintDiagnosticsReport(),
                skinRadiusRestore = SkinRadiusRestoreText(),
                skinRadiusRestoreStartFrame = SkirtCloth.SkinRadiusRestoreFrames > 0 ? SkirtCloth.SkinRadiusRestoreStart : -1,
                skinRadiusRestoreFrames = SkirtCloth.SkinRadiusRestoreFrames,
                skinRadiusRestoreMinM = SkirtCloth.SkinRadiusRestoreMinM,
                skinRadiusRestoreAppliedMinM = float.IsInfinity(_skinRadiusRestoreAppliedMin) ? float.NaN : _skinRadiusRestoreAppliedMin,
                skinRadiusRestoreAppliedMinFrame = _skinRadiusRestoreAppliedMinFrame,
                hemRingParticles = _hemParticles.Length,
                hemRingRestHeightMinM = _hemRingRestHeightMin,
                hemRingRestHeightMaxM = _hemRingRestHeightMax,
                hemMaxLiftM = hemMaxLift,
                hemMaxLiftFrame = hemMaxLiftFrame,
                hemMinRadialChangeM = hemMinRadial,
                hemMinRadialChangeFrame = hemMinRadialFrame,
                hemTailFrames = hemTail,
                hemTailMeanLiftM = hemTailLift,
                hemTailMeanRadialChangeM = hemTailRadial,
                hemMeanLiftByFrame = _hemMeanLiftByFrame.ToArray(),
                hemMeanRadialChangeByFrame = _hemMeanRadialChangeByFrame.ToArray(),
                hemMeanDisplacementByFrame = _hemMeanDisplacementByFrame.ToArray(),
                hemMaxDisplacementByFrame = _hemMaxDisplacementByFrame.ToArray(),
                lapContactByFrame = _lapContactByFrame.ToArray(),
                floorContactByFrame = _floorContactByFrame.ToArray(),
                particleCollisionRadiusM = ParticleCollisionRadiusM,
                colliderThicknessM = ColliderThicknessM,
                stretchCompliance = StretchCompliance,
                maxCompression = _maxCompressionValue,
                bendingCompliance = BendComplianceValue,
                maxBending = MaxBendingValue,
                drag = Drag,
                lift = Lift,
                tethers = _tethersValue,
                tetherScale = _tetherScaleValue,
                selfCollisions = SkirtCloth.SelfCollisions,
                selfCollisionParticles = _selfCollisionParticles,
                particleCollisionIterations = ParticleCollisionIterations,
                particleContacts = _particleContacts,
                particleContactFrames = _particleContactFrames,
                particleContactsMax = _particleContactsMax,
                distanceIterations = DistanceIterations,
                bendingIterations = BendingIterations,
                skinIterations = SkinIterations,
                collisionIterations = CollisionIterations,
                surfaceCollisions = _cloth.surfaceCollisions,
                simplexCount = _solver.simplexCounts.simplexCount,
                simplexPointCount = _solver.simplexCounts.pointCount,
                simplexEdgeCount = _solver.simplexCounts.edgeCount,
                simplexTriangleCount = _solver.simplexCounts.triangleCount,
                maxDepenetration = _solver.parameters.maxDepenetration,
                collisionMargin = _solver.parameters.collisionMargin,
                colliderCCD = _solver.parameters.colliderCCD,
                particleCCD = _solver.parameters.particleCCD,
                surfaceCollisionIterations = _solver.parameters.surfaceCollisionIterations,
                surfaceCollisionTolerance = _solver.parameters.surfaceCollisionTolerance,
                distanceConstraintEnabled = _solver.distanceConstraintParameters.enabled,
                distanceEvaluationOrder = _solver.distanceConstraintParameters.evaluationOrder.ToString(),
                bendingConstraintEnabled = _solver.bendingConstraintParameters.enabled,
                bendingEvaluationOrder = _solver.bendingConstraintParameters.evaluationOrder.ToString(),
                skinConstraintEnabled = _solver.skinConstraintParameters.enabled,
                skinEvaluationOrder = _solver.skinConstraintParameters.evaluationOrder.ToString(),
                collisionConstraintEnabled = _solver.collisionConstraintParameters.enabled,
                collisionEvaluationOrder = _solver.collisionConstraintParameters.evaluationOrder.ToString(),
                particleCollisionConstraintEnabled = _solver.particleCollisionConstraintParameters.enabled,
                particleCollisionEvaluationOrder = _solver.particleCollisionConstraintParameters.evaluationOrder.ToString(),
                pinConstraintEnabled = _solver.pinConstraintParameters.enabled,
                pinEvaluationOrder = _solver.pinConstraintParameters.evaluationOrder.ToString(),
                pinIterations = _solver.pinConstraintParameters.iterations,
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
                colliderOverlapFreeDeeperThan1mm = _overlapFreeDeeperThan1mm,
                colliderOverlapFreeDeeperThan1cm = _overlapFreeDeeperThan1cm,
                colliderOverlapFreeDeeperThan2cm = _overlapFreeDeeperThan2cm,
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
                worstFreeOverlapParticle = _worstFreeOverlapParticle,
                worstFreeOverlapCollider = _worstFreeOverlapCollider >= 0 && _worstFreeOverlapCollider < _colliders.Count ? _colliders[_worstFreeOverlapCollider].Name : string.Empty,
                worstPinnedOverlapClearanceM = float.IsInfinity(_worstPinnedOverlapClearance) ? float.NaN : _worstPinnedOverlapClearance,
                worstPinnedOverlapFrame = _worstPinnedOverlapFrame,
                overlapsByCollider = OverlapsByCollider(),
                rigidReferenceErrorM = _rigidReferenceError,
                gravityProbeMps2 = _gravityProbe.measuredMps2,
                gravityProbeDropM = _gravityProbe.dropM,
                gravityProbeExpectedDropM = _gravityProbe.expectedDropM,
                gravityProbeSteps = _gravityProbe.steps,
                gravityProbe = string.Format(
                    CultureInfo.InvariantCulture,
                    "free-fall probe on the solver's own gravity (0, {0:0.00}, 0) m/s^2: {1}-particle quad cloth, distance/bending/volume/tether/aerodynamics off, damping 0, {2} x {3:0.0000} s ({4} substeps of {5:0.0000} s); end velocity / elapsed time = {6:0.000} m/s^2; drop {7:0.000} m, semi-implicit Euler expectation {8:0.000} m",
                    GravityY,
                    _gravityProbe.particles,
                    _gravityProbe.steps,
                    StepSeconds,
                    _gravityProbe.steps * Substeps,
                    StepSeconds / Substeps,
                    _gravityProbe.measuredMps2,
                    _gravityProbe.dropM,
                    _gravityProbe.expectedDropM),
                handOverlapSamples = _handOverlapSamples,
                handOverlapFrames = _handOverlapFrames,
                handOverlapFirstFrame = _handOverlapFirstFrame,
                handOverlapLastFrame = _handOverlapLastFrame,
                handOverlapLeftSamples = _handOverlapLeftSamples,
                handOverlapRightSamples = _handOverlapRightSamples,
                handOverlapPinnedSamples = _handOverlapPinnedSamples,
                handOverlapFreeSamples = _handOverlapFreeSamples,
                handOverlapFreeFrames = _handOverlapFreeFrames,
                worstHandOverlapDepthM = _worstHandOverlapDepth,
                worstHandOverlapFrame = _worstHandOverlapFrame,
                worstHandOverlapParticle = _worstHandOverlapParticle,
                worstHandOverlapHand = _worstHandOverlapHand,
                worstFreeHandOverlapDepthM = _worstFreeHandOverlapDepth,
                worstFreeHandOverlapFrame = _worstFreeHandOverlapFrame,
                worstFreeHandOverlapParticle = _worstFreeHandOverlapParticle,
                worstFreeHandOverlapHand = _worstFreeHandOverlapHand,
                colliderContacts = _solver.contactCount,
                obstacleColliders = _obstacles.Count,
                obstacleNames = ObstacleNames(),
                propOverlapSamples = _propOverlapSamples,
                propOverlapFreeSamples = _propOverlapFreeSamples,
                propOverlapPinnedSamples = _propOverlapPinnedSamples,
                propOverlapFreeDeeperThan1mm = _propOverlapFreeDeeperThan1mm,
                propOverlapFreeDeeperThan1cm = _propOverlapFreeDeeperThan1cm,
                propNearSamples = _propNearSamples,
                propOverlapFrames = _propOverlapFrames,
                propOverlapFirstFrame = _propOverlapFirstFrame,
                propOverlapLastFrame = _propOverlapLastFrame,
                propOverlapFrameList = string.Join(", ", _propOverlapFrameList),
                worstPropOverlapDepthM = _worstPropOverlapDepth,
                worstPropOverlapFrame = _worstPropOverlapFrame,
                worstPropOverlapParticle = _worstPropOverlapParticle,
                worstPropOverlapCollider = _worstPropOverlapCollider >= 0 && _worstPropOverlapCollider < _obstacles.Count ? _obstacles[_worstPropOverlapCollider].Name : string.Empty,
                worstFreePropOverlapDepthM = _worstFreePropOverlapDepth,
                worstFreePropOverlapFrame = _worstFreePropOverlapFrame,
                worstFreePropOverlapParticle = _worstFreePropOverlapParticle,
                worstFreePropOverlapCollider = _worstFreePropOverlapCollider >= 0 && _worstFreePropOverlapCollider < _obstacles.Count ? _obstacles[_worstFreePropOverlapCollider].Name : string.Empty,
                worstPinnedPropOverlapDepthM = _worstPinnedPropOverlapDepth,
                worstPinnedPropOverlapFrame = _worstPinnedPropOverlapFrame,
                propOverlapsByCollider = PropOverlapsByCollider(),
                nonFiniteParticleSamples = _nonFiniteSamples,
                minParticleHeightM = float.IsInfinity(_minParticleHeight) ? float.NaN : _minParticleHeight,
                maxParticleHeightM = float.IsInfinity(_maxParticleHeight) ? float.NaN : _maxParticleHeight,
                drapeLyingHeightM = LyingHeightM,
                drapeLyingFrames = _lyingFrames,
                drapeLyingFirstFrame = _lyingFirstFrame,
                drapeLyingLastFrame = _lyingLastFrame,
                drapeSamples = _drapeSamples,
                drapeMeanHeightM = _drapeSamples > 0 ? (float)(_drapeHeightSum / _drapeSamples) : 0f,
                drapeMaxHeightM = _drapeSamples > 0 ? _drapeMaxHeight : 0f,
                drapeMinHeightM = _drapeSamples > 0 ? _drapeMinHeight : 0f,
                drapeRigidMeanHeightM = _drapeSamples > 0 ? (float)(_drapeRigidHeightSum / _drapeSamples) : 0f,
                drapeLapContactThresholdM = LapContactThresholdM,
                drapeLapContactSamples = _drapeLapContactSamples,
                drapeLapContactFraction = _drapeSamples > 0 ? _drapeLapContactSamples / (float)_drapeSamples : 0f,
                drapeFloorContactSamples = _drapeFloorContactSamples,
                drapeFloorContactFraction = _drapeSamples > 0 ? _drapeFloorContactSamples / (float)_drapeSamples : 0f,
                waistbandPinCompliance = PinCompliance,
                waistbandMaxDisplacementM = _waistbandMaxDisplacement,
                waistbandMeanDisplacementM = _waistbandDisplacementSamples > 0 ? (float)(_waistbandSumDisplacement / _waistbandDisplacementSamples) : 0f,
                waistbandDisplacementSamples = _waistbandDisplacementSamples,
                pinCollisionFilter = PinCollisionFilterText(SkirtCloth.PinCollisionFilterMode),
                pinCollisionCategory = _pinCollisionCategory,
                pinCollisionMask = _pinCollisionMask,
                pinnedCollisionsSkipped = _pinnedCollisionsSkipped,
                pinSkinOffsetMaxM = _pinSkinOffsetMax,
                pinSkinOffsetWorstFrame = _pinSkinOffsetWorstFrame,
                pinSkinOffsetWorstParticle = _pinSkinOffsetWorstParticle,
                pinSkinOffsetMeanM = _pinSkinOffsetSamples > 0 ? (float)(_pinSkinOffsetSum / _pinSkinOffsetSamples) : 0f,
                pinSkinOffsetSamples = _pinSkinOffsetSamples,
                pinRingToBodySamples = _pinRingToBodySamples,
                pinRingToBodyInsideSamples = _pinRingToBodyInsideSamples,
                pinRingToBodyWorstInsideDepthM = _pinRingToBodyWorstInsideDepth,
                pinRingToBodyWorstInsideFrame = _pinRingToBodyWorstInsideFrame,
                pinRingToBodyWorstInsideParticle = _pinRingToBodyWorstInsideParticle,
                pinRingToBodyMeanDistanceM = _pinRingToBodySamples > 0 ? (float)(_pinRingToBodyDistanceSum / _pinRingToBodySamples) : 0f,
                pinRingToBodyMaxDistanceM = _pinRingToBodyMaxDistance,
                pinRingToBodyMaxDistanceFrame = _pinRingToBodyMaxDistanceFrame,
                limbMeshExtents = LimbExtentsText(),
                thighMeshVertices = _thighMeshVertices,
                thighMeshRadialMedianM = _thighMeshRadialMedian,
                thighMeshRadialP95M = _thighMeshRadialP95,
                thighMeshRadialMaxM = _thighMeshRadialMax,
                thighMeshRadialMaxCoveredM = _thighMeshRadialMaxCovered,
                thighMeshTMin = _thighMeshTMin,
                thighMeshTMax = _thighMeshTMax,
                waistbandRingRadiusMinM = float.IsInfinity(_waistbandRingRadiusMin) ? float.NaN : _waistbandRingRadiusMin,
                waistbandRingRadiusMedianM = _waistbandRingRadiusMedian,
                waistbandRingRadiusMaxM = _waistbandRingRadiusMax,
                meshSurfaceSubdivisions = MeshSurfaceSubdivisions,
                meshSurfaceSamplesPerTriangle = (MeshSurfaceSubdivisions + 1) * (MeshSurfaceSubdivisions + 2) / 2,
                meshSurfaceSamplesPerFrame = _surfaceSampleCount,
                meshSurfaceSamples = _surfaceSamples,
                meshSurfaceColliderTests = _surfaceTests,
                meshSurfaceOverlapSamples = _surfaceOverlapSamples,
                meshSurfaceOverlapPinnedSamples = _surfacePinnedSamples,
                meshSurfaceOverlapFreeSamples = _surfaceFreeSamples,
                meshSurfaceOverlapSamplesDeeperThan1cm = _surfaceDeeperThan1cm,
                meshSurfaceOverlapPinnedDeeperThan1cm = _surfacePinnedDeeperThan1cm,
                meshSurfaceOverlapFreeDeeperThan1cm = _surfaceFreeDeeperThan1cm,
                meshSurfaceOverlapSamplesDeeperThan2cm = _surfaceDeeperThan2cm,
                meshSurfaceOverlapFrames = _surfaceOverlapFrames,
                meshSurfaceOverlapFirstFrame = _surfaceFirstOverlapFrame,
                meshSurfaceOverlapLastFrame = _surfaceLastOverlapFrame,
                meshSurfaceOverlapFreeFrames = _surfaceFreeOverlapFrames,
                meshSurfaceWorstDepthM = _surfaceWorstDepth,
                meshSurfaceWorstDepthFrame = _surfaceWorstDepthFrame,
                meshSurfaceWorstDepthSample = _surfaceWorstDepthSample,
                meshSurfaceWorstDepthCollider = _surfaceWorstDepthCollider >= 0 && _surfaceWorstDepthCollider < _colliders.Count ? _colliders[_surfaceWorstDepthCollider].Name : string.Empty,
                meshSurfaceWorstDepthPinned = _surfaceWorstDepthPinned,
                meshSurfaceWorstFreeDepthM = _surfaceWorstFreeDepth,
                meshSurfaceWorstFreeFrame = _surfaceWorstFreeFrame,
                meshSurfaceWorstFreeSample = _surfaceWorstFreeSample,
                meshSurfaceWorstFreeCollider = _surfaceWorstFreeCollider >= 0 && _surfaceWorstFreeCollider < _colliders.Count ? _colliders[_surfaceWorstFreeCollider].Name : string.Empty,
                meshSurfaceWorstPinnedDepthM = _surfaceWorstPinnedDepth,
                meshSurfaceWorstPinnedFrame = _surfaceWorstPinnedFrame,
                meshSurfaceWorstPinnedSample = _surfaceWorstPinnedSample,
                meshSurfaceWorstPinnedCollider = _surfaceWorstPinnedCollider >= 0 && _surfaceWorstPinnedCollider < _colliders.Count ? _colliders[_surfaceWorstPinnedCollider].Name : string.Empty,
                meshSurfaceOverlapsByCollider = SurfaceByColliderText(),
                meshSurfaceMaxDepthByCollider = SurfaceMaxDepthByColliderText(),
                meshSurfaceMinClearanceM = float.IsInfinity(_surfaceMinClearance) ? float.NaN : _surfaceMinClearance,
                meshSurfaceMinClearanceFrame = _surfaceMinClearanceFrame,
                meshSurfaceMinClearanceCollider = _surfaceMinClearanceCollider >= 0 && _surfaceMinClearanceCollider < _colliders.Count ? _colliders[_surfaceMinClearanceCollider].Name : string.Empty,
                bodyMeshSurfaceTriangles = _bodyTriangleCount,
                bodyMeshSurfaceVertices = _bodyVertexCount,
                bodyMeshSurfaceWeldedVertices = _bodyMeshWeldedVertices,
                bodyMeshSurfaceComponents = _bodyMeshComponents,
                bodyMeshSurfaceBoundaryEdges = _bodyMeshBoundaryEdges,
                bodyMeshSurfaceNonManifoldEdges = _bodyMeshNonManifoldEdges,
                bodyMeshSurfaceSamplesPerFrame = _surfaceSampleCount,
                bodyMeshSurfaceSamples = _bodyMeshSamples,
                bodyMeshSurfaceInsideSamples = _bodyMeshInsideSamples,
                bodyMeshSurfaceInsidePinnedSamples = _bodyMeshInsidePinnedSamples,
                bodyMeshSurfaceInsideFreeSamples = _bodyMeshInsideFreeSamples,
                bodyMeshSurfaceInsideSamplesDeeperThan1cm = _bodyMeshInsideDeeperThan1cm,
                bodyMeshSurfaceInsidePinnedDeeperThan1cm = _bodyMeshInsidePinnedDeeperThan1cm,
                bodyMeshSurfaceInsideFreeDeeperThan1cm = _bodyMeshInsideFreeDeeperThan1cm,
                bodyMeshSurfaceInsideSamplesDeeperThan2cm = _bodyMeshInsideDeeperThan2cm,
                bodyMeshSurfaceInsideFrames = _bodyMeshInsideFrames,
                bodyMeshSurfaceInsideFirstFrame = _bodyMeshInsideFirstFrame,
                bodyMeshSurfaceInsideLastFrame = _bodyMeshInsideLastFrame,
                bodyMeshSurfaceWorstDepthM = _bodyMeshWorstDepth,
                bodyMeshSurfaceWorstDepthFrame = _bodyMeshWorstDepthFrame,
                bodyMeshSurfaceWorstDepthSample = _bodyMeshWorstDepthSample,
                bodyMeshSurfaceWorstDepthPinned = _bodyMeshWorstDepthPinned,
                bodyMeshSurfaceWorstFreeDepthM = _bodyMeshWorstFreeDepth,
                bodyMeshSurfaceWorstFreeFrame = _bodyMeshWorstFreeFrame,
                bodyMeshSurfaceWorstFreeSample = _bodyMeshWorstFreeSample,
                bodyMeshSurfaceWorstPinnedDepthM = _bodyMeshWorstPinnedDepth,
                bodyMeshSurfaceWorstPinnedFrame = _bodyMeshWorstPinnedFrame,
                bodyMeshSurfaceWorstPinnedSample = _bodyMeshWorstPinnedSample,
                bodyMeshSurfaceWorstWinding = _bodyMeshWorstWinding,
                bodyMeshSurfaceWorstWindingFrame = _bodyMeshWorstWindingFrame,
                bodyMeshSurfaceRayCount = BodyMeshRayCount,
                bodyMeshSurfaceMethod = "the actual animated body mesh: the Body renderer's baked skinned mesh (BakeMesh in the renderer's local space, then localToWorld) without the skirt's 220 triangles (10774 triangles, 6642 vertices); inside = the algebraic ray-crossing count averaged over 24 fixed directions (the Moller-Trumbore algebraic crossing number is the winding number for a closed oriented mesh) above 0.5, which handles the mesh's open components (the top's open hem, the body skin's open edges) as a mean solid angle fraction instead of a half-space sign; depth = distance from the sample to the nearest body triangle; the exact generalized winding number of the whole mesh at the worst sample of each frame is the independent check",
                bodyMeshSurfaceFrames = BodyMeshSurfaceFrames(),
                bodyMeshLayerMethod = string.Format(
                    CultureInfo.InvariantCulture,
                    "layer split: the Body renderer's sub-meshes classified by material name - skin layer = every sub-mesh whose material name contains SKIN ({0}: {1} triangles, {2} vertices); clothing layer = every other sub-mesh of the renderer ({3}: {4} triangles, {5} vertices); skin triangles are stored first, so the whole-mesh vote and winding are the exact sum of the two layer votes and windings; a sample is inside a layer when that layer's own 24-direction algebraic crossing vote is above 0.5; depth = distance to the nearest triangle of the same layer; the exact winding number of the layer at the worst sample of each frame is the independent check; the layers are not a partition: a sample can be inside both layer votes or inside neither while the summed whole vote crosses 0.5, and layerOnly counts the samples whose single layer vote is above 0.5 while the summed vote is not, so the clip counts satisfy whole = skin + clothing - both + neither - layerOnly: {6} = {7} + {8} - {9} + {10} - {11}",
                    _bodySkinMaterialNames,
                    _bodySkinTriangleCount,
                    _bodySkinVertexCount,
                    _bodyClothMaterialNames,
                    _bodyClothTriangleCount,
                    _bodyClothVertexCount,
                    _bodyMeshInsideSamples,
                    _bodySkinInsideSamples,
                    _bodyClothInsideSamples,
                    _bodyMeshInsideBothLayersSamples,
                    _bodyMeshInsideNeitherLayerSamples,
                    _bodyMeshLayerOnlySamples),
                bodyMeshSkinSurfaceTriangles = _bodySkinTriangleCount,
                bodyMeshSkinSurfaceVertices = _bodySkinVertexCount,
                bodyMeshSkinSurfaceMaterials = _bodySkinMaterialNames,
                bodyMeshSkinSurfaceInsideSamples = _bodySkinInsideSamples,
                bodyMeshSkinSurfaceInsidePinnedSamples = _bodySkinInsidePinnedSamples,
                bodyMeshSkinSurfaceInsideFreeSamples = _bodySkinInsideFreeSamples,
                bodyMeshSkinSurfaceInsideSamplesDeeperThan1cm = _bodySkinInsideDeeperThan1cm,
                bodyMeshSkinSurfaceInsidePinnedDeeperThan1cm = _bodySkinInsidePinnedDeeperThan1cm,
                bodyMeshSkinSurfaceInsideFreeDeeperThan1cm = _bodySkinInsideFreeDeeperThan1cm,
                bodyMeshSkinSurfaceInsideSamplesDeeperThan2cm = _bodySkinInsideDeeperThan2cm,
                bodyMeshSkinSurfaceInsideFrames = _bodySkinInsideFrames,
                bodyMeshSkinSurfaceInsideFirstFrame = _bodySkinInsideFirstFrame,
                bodyMeshSkinSurfaceInsideLastFrame = _bodySkinInsideLastFrame,
                bodyMeshSkinSurfaceWorstDepthM = _bodySkinWorstDepth,
                bodyMeshSkinSurfaceWorstDepthFrame = _bodySkinWorstDepthFrame,
                bodyMeshSkinSurfaceWorstDepthSample = _bodySkinWorstDepthSample,
                bodyMeshSkinSurfaceWorstDepthPinned = _bodySkinWorstDepthPinned,
                bodyMeshSkinSurfaceWorstFreeDepthM = _bodySkinWorstFreeDepth,
                bodyMeshSkinSurfaceWorstFreeFrame = _bodySkinWorstFreeFrame,
                bodyMeshSkinSurfaceWorstFreeSample = _bodySkinWorstFreeSample,
                bodyMeshSkinSurfaceWorstPinnedDepthM = _bodySkinWorstPinnedDepth,
                bodyMeshSkinSurfaceWorstPinnedFrame = _bodySkinWorstPinnedFrame,
                bodyMeshSkinSurfaceWorstPinnedSample = _bodySkinWorstPinnedSample,
                bodyMeshSkinSurfaceWorstWinding = _bodySkinWorstWinding,
                bodyMeshSkinSurfaceWorstWindingFrame = _bodySkinWorstWindingFrame,
                bodyMeshClothSurfaceTriangles = _bodyClothTriangleCount,
                bodyMeshClothSurfaceVertices = _bodyClothVertexCount,
                bodyMeshClothSurfaceMaterials = _bodyClothMaterialNames,
                bodyMeshClothSurfaceInsideSamples = _bodyClothInsideSamples,
                bodyMeshClothSurfaceInsidePinnedSamples = _bodyClothInsidePinnedSamples,
                bodyMeshClothSurfaceInsideFreeSamples = _bodyClothInsideFreeSamples,
                bodyMeshClothSurfaceInsideSamplesDeeperThan1cm = _bodyClothInsideDeeperThan1cm,
                bodyMeshClothSurfaceInsidePinnedDeeperThan1cm = _bodyClothInsidePinnedDeeperThan1cm,
                bodyMeshClothSurfaceInsideFreeDeeperThan1cm = _bodyClothInsideFreeDeeperThan1cm,
                bodyMeshClothSurfaceInsideSamplesDeeperThan2cm = _bodyClothInsideDeeperThan2cm,
                bodyMeshClothSurfaceInsideFrames = _bodyClothInsideFrames,
                bodyMeshClothSurfaceInsideFirstFrame = _bodyClothInsideFirstFrame,
                bodyMeshClothSurfaceInsideLastFrame = _bodyClothInsideLastFrame,
                bodyMeshClothSurfaceWorstDepthM = _bodyClothWorstDepth,
                bodyMeshClothSurfaceWorstDepthFrame = _bodyClothWorstDepthFrame,
                bodyMeshClothSurfaceWorstDepthSample = _bodyClothWorstDepthSample,
                bodyMeshClothSurfaceWorstDepthPinned = _bodyClothWorstDepthPinned,
                bodyMeshClothSurfaceWorstFreeDepthM = _bodyClothWorstFreeDepth,
                bodyMeshClothSurfaceWorstFreeFrame = _bodyClothWorstFreeFrame,
                bodyMeshClothSurfaceWorstFreeSample = _bodyClothWorstFreeSample,
                bodyMeshClothSurfaceWorstPinnedDepthM = _bodyClothWorstPinnedDepth,
                bodyMeshClothSurfaceWorstPinnedFrame = _bodyClothWorstPinnedFrame,
                bodyMeshClothSurfaceWorstPinnedSample = _bodyClothWorstPinnedSample,
                bodyMeshClothSurfaceWorstWinding = _bodyClothWorstWinding,
                bodyMeshClothSurfaceWorstWindingFrame = _bodyClothWorstWindingFrame,
                bodyMeshSurfaceInsideBothLayersSamples = _bodyMeshInsideBothLayersSamples,
                bodyMeshSurfaceInsideNeitherLayerSamples = _bodyMeshInsideNeitherLayerSamples,
                bodyMeshSurfaceLayerOnlySamples = _bodyMeshLayerOnlySamples,
                meshSurfaceArmOverlapFrames = _surfaceArmOverlapFrames,
                meshSurfaceArmOverlapFirstFrame = _surfaceArmOverlapFirstFrame,
                meshSurfaceArmOverlapLastFrame = _surfaceArmOverlapLastFrame,
                meshSurfaceArmOverlapSamples = _surfaceArmOverlapSamples,
                meshSurfaceArmSamplesDeeperThan1cm = _surfaceArmDeeperThan1cmSamples,
                meshSurfaceArmDeeperThan1cmFrames = _surfaceArmDeeperThan1cmFrames,
                meshSurfaceArmWorstDepthM = _surfaceArmWorstDepth,
                meshSurfaceArmWorstDepthFrame = _surfaceArmWorstDepthFrame,
                meshSurfaceArmWorstDepthCollider = ArmLimbName(_surfaceArmWorstDepthLimb),
                meshSurfaceArmLongestRunFrames = _surfaceArmLongestRunFrames,
                meshSurfaceArmLongestRunFirstFrame = _surfaceArmLongestRunFirstFrame,
                meshSurfaceArmLongestRunLastFrame = _surfaceArmLongestRunLastFrame,
                meshSurfaceArmLongestRunSamples = _surfaceArmLongestRunSamples,
                meshSurfaceArmLongestRunMaxDepthM = _surfaceArmLongestRunMaxDepth,
                meshSurfaceArmSqueezedSamples = _surfaceArmSqueezedSamples,
                meshSurfaceArmSqueezedFrames = _surfaceArmSqueezedFrames,
                meshSurfaceArmMinEffectiveGapM = float.IsInfinity(_surfaceArmMinEffectiveGap) ? float.NaN : _surfaceArmMinEffectiveGap,
                meshSurfaceArmMinEffectiveGapFrame = _surfaceArmMinEffectiveGapFrame,
                meshSurfaceArmMinEffectiveGapPair = ArmGapPairName(_surfaceArmMinEffectiveGapLimb, _surfaceArmMinEffectiveGapCollider),
                meshSurfaceArmByLimb = ArmLimbStatsText(),
                meshSurfaceArmFrames = ArmSurfaceFrames(),
                clothMeshMaxEdgeStretchRatio = _maxEdgeStretch,
                clothMeshMaxEdgeStretchFrame = _maxEdgeStretchFrame,
                clothMeshMaxDeformedEdgeM = _maxDeformedEdge,
                clothMeshMaxDeformedEdgeFrame = _maxDeformedEdgeFrame,
                clothMeshStretchEdgesOver15x = _stretchCountOver15AtMax,
                clothMeshStretchEdgesOver2x = _stretchCountOver2AtMax,
                solveFrames = _solveFrames,
                solveSubsteps = Substeps,
                solveTotalMs = (float)_solveTotalMs,
                solveMeanMsPerFrame = _solveFrames > 0 ? (float)(_solveTotalMs / _solveFrames) : 0f,
                solveMinMsPerFrame = _solveFrames > 0 ? (float)_solveMinMs : 0f,
                solveMinMsFrame = _solveMinMsFrame,
                solveMaxMsPerFrame = _solveFrames > 0 ? (float)_solveMaxMs : 0f,
                solveMaxMsFrame = _solveMaxMsFrame,
                solveWarmupMs = (float)_solveWarmupMs,
                solveWarmupSteps = _solveWarmupStepsMeasured,
                solveWarmupMeanMsPerStep = _solveWarmupStepsMeasured > 0 ? (float)(_solveWarmupMs / _solveWarmupStepsMeasured) : 0f,
                armEndMaxFrameMoveM = _armEndMaxFrameMoveM,
                armEndMaxFrameMoveFrame = _armEndMaxFrameMoveFrame,
                armEndMaxFrameMoveCollider = _armEndMaxFrameMoveCollider,
                armEndWorstSubstepMoveM = _armEndMaxFrameMoveM / Substeps,
                armEndSubstepOverParticleRadius = _armEndMaxFrameMoveM / Substeps / ParticleCollisionRadiusM,
                restEdgeMinM = _restEdgeMinM,
                restEdgeMedianM = _restEdgeMedianM,
                armEndSubstepOverRestEdgeMin = _armEndMaxFrameMoveM / Substeps / _restEdgeMinM,
                armEndSubstepOverRestEdgeMedian = _armEndMaxFrameMoveM / Substeps / _restEdgeMedianM,
                armEndMinClearanceM = float.IsInfinity(_armEndMinClearance) ? float.NaN : _armEndMinClearance,
                armEndMinClearanceFrame = _armEndMinClearanceFrame,
                armEndMinClearanceCollider = _armEndMinClearanceCollider,
                armEndContactBandM = ArmContactBandM,
                armEndContactFrames = _armContactFrames,
                armEndContactLongestRunFrames = _armContactLongestRun,
                armEndContactLongestRunFirstFrame = _armContactLongestFirst,
                armEndContactLongestRunLastFrame = _armContactLongestLast,
                armSweepNearFrames = _sweepNearFrames,
                armSweepEdgeTests = _sweepEdgeTests,
                armSweepCrossings = _sweepCrossings,
                armSweepFirstCrossingFrame = _sweepFirstCrossingFrame,
                armSweepFirstCrossingCollider = _sweepFirstCrossingCollider,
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
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH hand overlaps (particle centre within hand capsule radius {0:0.000} m): {1} samples in {2} frames ({3}..{4}); left {5}, right {6}; pinned {11}, free {12} in {17} frames; worst depth {7:0.000} m @ frame {8} particle {9} ({10}); worst free depth {13:0.000} m @ frame {14} particle {15} ({16})",
                HandRadiusM,
                _handOverlapSamples,
                _handOverlapFrames,
                _handOverlapFirstFrame,
                _handOverlapLastFrame,
                _handOverlapLeftSamples,
                _handOverlapRightSamples,
                _worstHandOverlapDepth,
                _worstHandOverlapFrame,
                _worstHandOverlapParticle,
                _worstHandOverlapHand,
                _handOverlapPinnedSamples,
                _handOverlapFreeSamples,
                _worstFreeHandOverlapDepth,
                _worstFreeHandOverlapFrame,
                _worstFreeHandOverlapParticle,
                _worstFreeHandOverlapHand,
                _handOverlapFreeFrames));
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH sync proof: order {0}; {1} frames, {2} collider checks ({3} moved between frames); max distance to the same frame's bone centre: transform {4:0.000000} m (frame {5}), Unity physics shape (CapsuleCollider.bounds) {6:0.000000} m (frame {7}), Obi collider world transform {8:0.000000} m (frame {9}), Obi collider AABB {10:0.000000} m (frame {11}); stale reads (a read-back still holding the previous frame's centre while the bone moved) {12}; max bone motion of a collider centre {13:0.000} m @ frame {14}",
                SyncOrderText, _syncFrames, _syncChecks, _syncMovedChecks,
                _syncMaxColliderToBone, _syncMaxColliderToBoneFrame,
                _syncMaxPhysicsBoundsToBone, _syncMaxPhysicsBoundsToBoneFrame,
                _syncMaxObiWorldToBone, _syncMaxObiWorldToBoneFrame,
                _syncMaxObiAabbToBone, _syncMaxObiAabbToBoneFrame,
                _syncStaleReads, _syncMaxMove, _syncMaxMoveFrame));
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH proxies: {0} joint/palm/pelvis capsules; mesh coverage at rest {1}/{2} -> {3}/{2}; adjacent proxy overlap (axis distance minus radii, larger = closer to a gap) worst {4:0.000} m @ frame {5} ({6}); per pair: {7}",
                _jointProxies.Count,
                _proxyCoverageBefore,
                _proxyCoverageVertices,
                _proxyCoverageAfter,
                float.IsInfinity(_proxyMaxAdjacentGap) ? float.NaN : _proxyMaxAdjacentGap,
                _proxyMaxAdjacentGapFrame,
                _proxyMaxAdjacentGapPair,
                ProxyAdjacentGapText()));
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH collision: {0} collider contacts in the last step, {1} colliders; collider transforms synced with Physics.SyncTransforms before each collider-world update",
                _solver.contactCount,
                _colliders.Count));
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH collision parameters: surface collisions {0}; simplices {1} (point {2}, edge {3}, triangle {4}); collision margin {5:0.000} m, max depenetration {6:0.0} m/s, collider CCD {7:0.0}, particle CCD {8:0.0}, surface collision iterations {9}, tolerance {10:0.000}; groups: distance {11} {12} x{13}, bending {14} {15} x{16}, skin {17} {18} x{19}, collision {20} {21} x{22}, particle collision {23} {24} x{25}, pin {26} {27} x{28}",
                report.surfaceCollisions,
                report.simplexCount,
                report.simplexPointCount,
                report.simplexEdgeCount,
                report.simplexTriangleCount,
                report.collisionMargin,
                report.maxDepenetration,
                report.colliderCCD,
                report.particleCCD,
                report.surfaceCollisionIterations,
                report.surfaceCollisionTolerance,
                report.distanceConstraintEnabled ? "on" : "off",
                report.distanceEvaluationOrder,
                report.distanceIterations,
                report.bendingConstraintEnabled ? "on" : "off",
                report.bendingEvaluationOrder,
                report.bendingIterations,
                report.skinConstraintEnabled ? "on" : "off",
                report.skinEvaluationOrder,
                report.skinIterations,
                report.collisionConstraintEnabled ? "on" : "off",
                report.collisionEvaluationOrder,
                report.collisionIterations,
                report.particleCollisionConstraintEnabled ? "on" : "off",
                report.particleCollisionEvaluationOrder,
                report.particleCollisionIterations,
                report.pinConstraintEnabled ? "on" : "off",
                report.pinEvaluationOrder,
                report.pinIterations));
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH obstacles: {0} ({1}); prop/floor overlap samples {2} ({3} free, {4} pinned; {5} near within {6:0.000} m) in {7} frames ({8}..{9}); worst depth {10:0.000} m @ frame {11} particle {12} collider {13}; by collider: {14}; non-finite particle samples {15}, particle height range {16:0.000}..{17:0.000} m",
                report.obstacleColliders,
                report.obstacleNames,
                report.propOverlapSamples,
                report.propOverlapFreeSamples,
                report.propOverlapPinnedSamples,
                report.propNearSamples,
                PropNearThresholdM,
                report.propOverlapFrames,
                report.propOverlapFirstFrame,
                report.propOverlapLastFrame,
                report.worstPropOverlapDepthM,
                report.worstPropOverlapFrame,
                report.worstPropOverlapParticle,
                report.worstPropOverlapCollider,
                report.propOverlapsByCollider,
                report.nonFiniteParticleSamples,
                report.minParticleHeightM,
                report.maxParticleHeightM));
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH skin radius restore: {0}; applied minimum {1:0.000} m @ frame {2}; prop/floor overlap frames: {3}",
                report.skinRadiusRestore,
                report.skinRadiusRestoreAppliedMinM,
                report.skinRadiusRestoreAppliedMinFrame,
                report.propOverlapFrameList));
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH hem ring: {0} particles; max mean lift {1:0.000} m @ frame {2}, min mean radial change {3:0.000} m @ frame {4}; last {5} frames mean lift {6:0.000} m, radial change {7:0.000} m",
                report.hemRingParticles,
                report.hemMaxLiftM,
                report.hemMaxLiftFrame,
                report.hemMinRadialChangeM,
                report.hemMinRadialChangeFrame,
                report.hemTailFrames,
                report.hemTailMeanLiftM,
                report.hemTailMeanRadialChangeM));
            if (report.drapeLyingFrames > 0)
            {
                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "SKIRT-CLOTH drape: {0} lying frames ({1}..{2}, hips and chest below {3:0.000} m); {4} free-particle samples: height mean {5:0.000} m, max {6:0.000} m, min {7:0.000} m (rigid skinned mean {8:0.000} m); lap contact (within {9:0.000} m of the thigh capsules) {10}/{4} = {11:0.0}%; floor contact (within {12:0.000} m of y = 0) {13}/{4} = {14:0.0}%",
                    report.drapeLyingFrames,
                    report.drapeLyingFirstFrame,
                    report.drapeLyingLastFrame,
                    report.drapeLyingHeightM,
                    report.drapeSamples,
                    report.drapeMeanHeightM,
                    report.drapeMaxHeightM,
                    report.drapeMinHeightM,
                    report.drapeRigidMeanHeightM,
                    report.drapeLapContactThresholdM,
                    report.drapeLapContactSamples,
                    report.drapeLapContactFraction * 100f,
                    FloorContactThresholdM,
                    report.drapeFloorContactSamples,
                    report.drapeFloorContactFraction * 100f));
            }
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH mesh surface: {0} subdivisions, {1} samples/triangle, {2} samples/frame, {3} samples, {4} collider tests; overlaps {5} (pinned {6}, free {7}) in {8} frames ({9}..{10}); deeper than 1 cm {11} (pinned {12}, free {13}), 2 cm {14}; worst {15:0.000} m @ frame {16} sample {17} collider {18} (pinned {19}); worst free {20:0.000} m @ frame {21} sample {22} collider {23}; worst pinned {24:0.000} m @ frame {25} sample {26} collider {27}; min clearance {28:0.000} m @ frame {29} collider {30}; by collider: {31}; max depth by collider: {32}",
                report.meshSurfaceSubdivisions,
                report.meshSurfaceSamplesPerTriangle,
                report.meshSurfaceSamplesPerFrame,
                report.meshSurfaceSamples,
                report.meshSurfaceColliderTests,
                report.meshSurfaceOverlapSamples,
                report.meshSurfaceOverlapPinnedSamples,
                report.meshSurfaceOverlapFreeSamples,
                report.meshSurfaceOverlapFrames,
                report.meshSurfaceOverlapFirstFrame,
                report.meshSurfaceOverlapLastFrame,
                report.meshSurfaceOverlapSamplesDeeperThan1cm,
                report.meshSurfaceOverlapPinnedDeeperThan1cm,
                report.meshSurfaceOverlapFreeDeeperThan1cm,
                report.meshSurfaceOverlapSamplesDeeperThan2cm,
                report.meshSurfaceWorstDepthM,
                report.meshSurfaceWorstDepthFrame,
                report.meshSurfaceWorstDepthSample,
                report.meshSurfaceWorstDepthCollider,
                report.meshSurfaceWorstDepthPinned,
                report.meshSurfaceWorstFreeDepthM,
                report.meshSurfaceWorstFreeFrame,
                report.meshSurfaceWorstFreeSample,
                report.meshSurfaceWorstFreeCollider,
                report.meshSurfaceWorstPinnedDepthM,
                report.meshSurfaceWorstPinnedFrame,
                report.meshSurfaceWorstPinnedSample,
                report.meshSurfaceWorstPinnedCollider,
                report.meshSurfaceMinClearanceM,
                report.meshSurfaceMinClearanceFrame,
                report.meshSurfaceMinClearanceCollider,
                report.meshSurfaceOverlapsByCollider,
                report.meshSurfaceMaxDepthByCollider));
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH body mesh surface: {0} samples/frame, {1} samples; {2} inside the body mesh ({3} pinned, {4} free) in {5} frames ({6}..{7}), deeper than 1 cm {8} (pinned {9}, free {10}), 2 cm {11}; worst {12:0.000} m @ frame {13} sample {14} (pinned {15}); worst free {16:0.000} m @ frame {17} sample {18}; worst pinned {19:0.000} m @ frame {20} sample {21}; exact winding number at the worst sample {22:0.00}",
                _surfaceSampleCount,
                _bodyMeshSamples,
                _bodyMeshInsideSamples,
                _bodyMeshInsidePinnedSamples,
                _bodyMeshInsideFreeSamples,
                _bodyMeshInsideFrames,
                _bodyMeshInsideFirstFrame,
                _bodyMeshInsideLastFrame,
                _bodyMeshInsideDeeperThan1cm,
                _bodyMeshInsidePinnedDeeperThan1cm,
                _bodyMeshInsideFreeDeeperThan1cm,
                _bodyMeshInsideDeeperThan2cm,
                _bodyMeshWorstDepth,
                _bodyMeshWorstDepthFrame,
                _bodyMeshWorstDepthSample,
                _bodyMeshWorstDepthPinned,
                _bodyMeshWorstFreeDepth,
                _bodyMeshWorstFreeFrame,
                _bodyMeshWorstFreeSample,
                _bodyMeshWorstPinnedDepth,
                _bodyMeshWorstPinnedFrame,
                _bodyMeshWorstPinnedSample,
                _bodyMeshWorstWinding));
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH body mesh layers: skin [{0}] {1} triangles, {2} vertices: {3} samples inside ({4} pinned, {5} free) in {6} frames, deeper than 1 cm {7} (pinned {8}, free {9}), 2 cm {10}; worst {11:0.000} m @ frame {12} sample {13} (pinned {14}); worst winding {15:0.00}; clothing [{16}] {17} triangles, {18} vertices: {19} samples inside ({20} pinned, {21} free) in {22} frames, deeper than 1 cm {23} (pinned {24}, free {25}), 2 cm {26}; worst {27:0.000} m @ frame {28} sample {29} (pinned {30}); worst winding {31:0.00}; both layers inside {32}, whole-only (neither layer above 0.5) {33}, layerOnly (one layer above 0.5, whole at or below 0.5) {34}",
                _bodySkinMaterialNames,
                _bodySkinTriangleCount,
                _bodySkinVertexCount,
                _bodySkinInsideSamples,
                _bodySkinInsidePinnedSamples,
                _bodySkinInsideFreeSamples,
                _bodySkinInsideFrames,
                _bodySkinInsideDeeperThan1cm,
                _bodySkinInsidePinnedDeeperThan1cm,
                _bodySkinInsideFreeDeeperThan1cm,
                _bodySkinInsideDeeperThan2cm,
                _bodySkinWorstDepth,
                _bodySkinWorstDepthFrame,
                _bodySkinWorstDepthSample,
                _bodySkinWorstDepthPinned,
                _bodySkinWorstWinding,
                _bodyClothMaterialNames,
                _bodyClothTriangleCount,
                _bodyClothVertexCount,
                _bodyClothInsideSamples,
                _bodyClothInsidePinnedSamples,
                _bodyClothInsideFreeSamples,
                _bodyClothInsideFrames,
                _bodyClothInsideDeeperThan1cm,
                _bodyClothInsidePinnedDeeperThan1cm,
                _bodyClothInsideFreeDeeperThan1cm,
                _bodyClothInsideDeeperThan2cm,
                _bodyClothWorstDepth,
                _bodyClothWorstDepthFrame,
                _bodyClothWorstDepthSample,
                _bodyClothWorstDepthPinned,
                _bodyClothWorstWinding,
                _bodyMeshInsideBothLayersSamples,
                _bodyMeshInsideNeitherLayerSamples,
                _bodyMeshLayerOnlySamples));
            foreach (var record in _bodyMeshFrames)
            {
                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "SKIRT-CLOTH body frame {0}: proxy {1} samples ({2} pinned), max {3:0.000} m {4}; body mesh {5} samples ({6} pinned, {7} free), max {8:0.000} m (sample {9}, pinned {10}), winding {11:0.00}; capsule intersection {12:0.000} m ({13}); capsules {14}; min effective gap {15:0.000} m ({16}); squeezed {17} samples ({18} pinned), {19} particles ({20} pinned)",
                    record.Frame,
                    record.ProxySamples,
                    record.ProxyPinnedSamples,
                    record.ProxyMaxDepth,
                    record.ProxyDeepestCollider >= 0 && record.ProxyDeepestCollider < _colliders.Count ? _colliders[record.ProxyDeepestCollider].Name : "-",
                    record.BodySamples,
                    record.BodyPinnedSamples,
                    record.BodyFreeSamples,
                    record.BodyMaxDepth,
                    record.BodyWorstSample,
                    record.BodyWorstPinned,
                    record.Winding,
                    record.CapsuleIntersection,
                    string.IsNullOrEmpty(record.CapsuleIntersectionPair) ? "-" : record.CapsuleIntersectionPair,
                    string.IsNullOrEmpty(record.CapsuleIntersections) ? "-" : record.CapsuleIntersections,
                    record.MinEffectiveGap,
                    record.MinEffectiveGapPair,
                    record.SqueezedSamples,
                    record.SqueezedPinnedSamples,
                    record.SqueezedParticles,
                    record.SqueezedPinnedParticles));
            }

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH cloth edges: max deformed edge {0:0.000} m @ frame {1}, max stretch {2:0.00}x rest @ frame {3}; {4} fine triangles, rest edges at most {5:0.000} m",
                _maxDeformedEdge,
                _maxDeformedEdgeFrame,
                _maxEdgeStretch,
                _maxEdgeStretchFrame,
                _fineTriangles.Length / 3,
                _restEdgeMaxM));
            if (_maxStretchVertexA >= 0 && _maxStretchVertexB >= 0)
            {
                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "SKIRT-CLOTH max stretch edge: frame {12}, vertices {0} and {1} (rest {2:0.0000} m, deformed {3:0.0000} m); A rest {4} deformed {5} (pinned {13}, nearest {14} clearance {15:0.000} m) B rest {6} deformed {7} (pinned {16}, nearest {17} clearance {18:0.000} m); underlying particles A {10} B {11}",
                    _maxStretchVertexA,
                    _maxStretchVertexB,
                    _maxStretchRest,
                    _maxStretchDeformed,
                    _skirtVertices[_maxStretchVertexA],
                    _maxStretchPosA,
                    _skirtVertices[_maxStretchVertexB],
                    _maxStretchPosB,
                    VertexInfluenceWeight(_maxStretchVertexA),
                    VertexInfluenceWeight(_maxStretchVertexB),
                    VertexParticleIndex(_maxStretchVertexA),
                    VertexParticleIndex(_maxStretchVertexB),
                    _maxEdgeStretchFrame,
                    _maxStretchPinnedA,
                    _maxStretchColliderA,
                    _maxStretchClearanceA,
                    _maxStretchPinnedB,
                    _maxStretchColliderB,
                    _maxStretchClearanceB));
            }
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH mesh surface arm ends (hands and forearms): {0} frames ({1}..{2}) in {3} runs, {4} samples; deeper than 1 cm {5} samples in {6} frames; worst {7:0.000} m @ frame {8} {9}; longest run {10} frames ({11}..{12}), {13} samples, max {14:0.000} m; squeezed (inside an arm capsule and another body capsule) {15} samples in {16} frames; min effective gap {17:0.000} m @ frame {18} ({19}); by limb: {20}; surface samples inside two or more colliders: {21}",
                _surfaceArmOverlapFrames,
                _surfaceArmOverlapFirstFrame,
                _surfaceArmOverlapLastFrame,
                _surfaceArmRuns + (_surfaceArmCurrentRunFrames > 0 ? 1 : 0),
                _surfaceArmOverlapSamples,
                _surfaceArmDeeperThan1cmSamples,
                _surfaceArmDeeperThan1cmFrames,
                _surfaceArmWorstDepth,
                _surfaceArmWorstDepthFrame,
                ArmLimbName(_surfaceArmWorstDepthLimb),
                _surfaceArmLongestRunFrames,
                _surfaceArmLongestRunFirstFrame,
                _surfaceArmLongestRunLastFrame,
                _surfaceArmLongestRunSamples,
                _surfaceArmLongestRunMaxDepth,
                _surfaceArmSqueezedSamples,
                _surfaceArmSqueezedFrames,
                float.IsInfinity(_surfaceArmMinEffectiveGap) ? 0f : _surfaceArmMinEffectiveGap,
                _surfaceArmMinEffectiveGapFrame,
                ArmGapPairName(_surfaceArmMinEffectiveGapLimb, _surfaceArmMinEffectiveGapCollider),
                report.meshSurfaceArmByLimb,
                _surfaceMultiColliderSamples));
            foreach (var record in _armSurfaceFrames)
            {
                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "SKIRT-CLOTH arm frame {0}: {1} samples ({2} pinned, {3} free), max {4:0.000} m {5} (sample {6}, pinned {7}, vertex min axis {8:0.000} m / clearance {9:0.000} m, tri max edge {10:0.000} m); leftHand {11} ({12:0.000}), rightHand {13} ({14:0.000}), leftForearm {15} ({16:0.000}), rightForearm {17} ({18:0.000}); leftWrist {23} ({24:0.000}), rightWrist {25} ({26:0.000}), leftPalm {27} ({28:0.000}), rightPalm {29} ({30:0.000}), leftElbow {31} ({32:0.000}), rightElbow {33} ({34:0.000}); squeezed {19} (pinned {20}); gap {21:0.000} m ({22})",
                    record.Frame,
                    record.Samples,
                    record.PinnedSamples,
                    record.FreeSamples,
                    record.MaxDepth,
                    ArmLimbName(record.DeepestLimb),
                    record.DeepestSample,
                    record.DeepestPinned,
                    record.DeepestVertexMinAxis,
                    record.DeepestVertexMinClearance,
                    record.DeepestTriangleMaxEdge,
                    record.LimbSamples[0],
                    record.LimbMaxDepth[0],
                    record.LimbSamples[1],
                    record.LimbMaxDepth[1],
                    record.LimbSamples[2],
                    record.LimbMaxDepth[2],
                    record.LimbSamples[3],
                    record.LimbMaxDepth[3],
                    record.LimbSamples[4],
                    record.LimbMaxDepth[4],
                    record.LimbSamples[5],
                    record.LimbMaxDepth[5],
                    record.LimbSamples[6],
                    record.LimbMaxDepth[6],
                    record.LimbSamples[7],
                    record.LimbMaxDepth[7],
                    record.LimbSamples[8],
                    record.LimbMaxDepth[8],
                    record.LimbSamples[9],
                    record.LimbMaxDepth[9],
                    record.SqueezedSamples,
                    record.SqueezedPinnedSamples,
                    float.IsInfinity(record.MinEffectiveGap) ? 0f : record.MinEffectiveGap,
                    ArmGapPairName(record.GapLimb, record.GapCollider)));
            }

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH waistband: {0} pinned particles, max displacement {1:0.000} m, mean {2:0.000} m; thigh mesh extent: {3} vertices, radial median {4:0.000} p95 {5:0.000} max {6:0.000} m (covered {7:0.000} m), t {8:0.00}..{9:0.00}; waistband ring radius {10:0.000}/{11:0.000}/{12:0.000} m (min/median/max), distance to the thigh segments {14:0.000}/{15:0.000} m (min/median); limb mesh extents: {13}",
                report.pinnedParticles,
                report.waistbandMaxDisplacementM,
                report.waistbandMeanDisplacementM,
                report.thighMeshVertices,
                report.thighMeshRadialMedianM,
                report.thighMeshRadialP95M,
                report.thighMeshRadialMaxM,
                report.thighMeshRadialMaxCoveredM,
                report.thighMeshTMin,
                report.thighMeshTMax,
                report.waistbandRingRadiusMinM,
                report.waistbandRingRadiusMedianM,
                report.waistbandRingRadiusMaxM,
                report.limbMeshExtents,
                _waistbandThighMin,
                _waistbandThighMedian));

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH pin sweep: pin compliance {0:0.000}; collision filter {1} (pinned category {2}, {3}); pinned collisions skipped against {4}; skin-relative pin offset max {5:0.000} m @ frame {6} (particle {7}), mean {8:0.000} m ({9} samples)",
                report.waistbandPinCompliance,
                report.pinCollisionFilter,
                report.pinCollisionCategory,
                report.pinCollisionMask,
                report.pinnedCollisionsSkipped,
                report.pinSkinOffsetMaxM,
                report.pinSkinOffsetWorstFrame,
                report.pinSkinOffsetWorstParticle,
                report.pinSkinOffsetMeanM,
                report.pinSkinOffsetSamples));

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH pin rest ring vs posed skinned waist: pin target to the skinned skirt waistband max {0:0.000000} m, mean {1:0.000000} m ({2} samples); pin target ring against the body mesh: {3} samples inside the waist skin of {4} ({5:0.000} m worst @ frame {6}, particle {7}), mean distance {8:0.000} m, max {9:0.000} m @ frame {10}",
                report.pinSkinOffsetMaxM,
                report.pinSkinOffsetMeanM,
                report.pinSkinOffsetSamples,
                report.pinRingToBodyInsideSamples,
                report.pinRingToBodySamples,
                report.pinRingToBodyWorstInsideDepthM,
                report.pinRingToBodyWorstInsideFrame,
                report.pinRingToBodyWorstInsideParticle,
                report.pinRingToBodyMeanDistanceM,
                report.pinRingToBodyMaxDistanceM,
                report.pinRingToBodyMaxDistanceFrame));

            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH solve cost: {0} frames x {1} substeps, {2} solver steps ({1} substeps x {13} contact passes per frame); solve wall time mean {3:0.00} ms/frame, min {4:0.00} ms @ frame {5}, max {6:0.00} ms @ frame {7}; warm-up {8} steps {9:0.0} ms ({10:0.00} ms/step); fine mesh {11} particles, {12} triangles",
                _solveFrames,
                Substeps,
                _solverSteps,
                report.solveMeanMsPerFrame,
                report.solveMinMsPerFrame,
                report.solveMinMsFrame,
                report.solveMaxMsPerFrame,
                report.solveMaxMsFrame,
                _solveWarmupStepsMeasured,
                report.solveWarmupMs,
                report.solveWarmupMeanMsPerStep,
                _particleCount,
                _fineTriangles.Length / 3,
                ContactPasses));
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH fast-hand tunnelling check: worst arm-end capsule move {0:0.0000} m/frame @ frame {1} ({2}) = {3:0.0000} m/substep; particle radius {4:0.000} m (substep / radius {5:0.00}); rest edge min/median/max {6:0.000}/{7:0.000}/{8:0.000} m (substep / min edge {9:0.00}, / median {10:0.00}); closest arm-end surface sample clearance {14:0.000} m @ frame {15} ({16}); swept-segment/edge test on {11} near frames ({12} fine edges tested): {13} cloth edges crossed",
                _armEndMaxFrameMoveM,
                _armEndMaxFrameMoveFrame,
                _armEndMaxFrameMoveCollider,
                report.armEndWorstSubstepMoveM,
                ParticleCollisionRadiusM,
                report.armEndSubstepOverParticleRadius,
                _restEdgeMinM,
                _restEdgeMedianM,
                _restEdgeMaxM,
                report.armEndSubstepOverRestEdgeMin,
                report.armEndSubstepOverRestEdgeMedian,
                _sweepNearFrames,
                _sweepEdgeTests,
                _sweepCrossings,
                float.IsInfinity(_armEndMinClearance) ? float.NaN : _armEndMinClearance,
                _armEndMinClearanceFrame,
                _armEndMinClearanceCollider));
            Console.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "SKIRT-CLOTH arm-end contact: {0} frames within {1:0.000} m of the cloth, longest run {2} frames ({3}..{4})",
                _armContactFrames,
                ArmContactBandM,
                _armContactLongestRun,
                _armContactLongestFirst,
                _armContactLongestLast));
            return report;
        }

        private SequenceSkirtClothReport.BodyMeshSurfaceFrame[] BodyMeshSurfaceFrames()
        {
            var frames = new SequenceSkirtClothReport.BodyMeshSurfaceFrame[_bodyMeshFrames.Count];
            for (var i = 0; i < frames.Length; i++)
            {
                var record = _bodyMeshFrames[i];
                frames[i] = new SequenceSkirtClothReport.BodyMeshSurfaceFrame
                {
                    frame = record.Frame,
                    proxySamples = record.ProxySamples,
                    proxyPinnedSamples = record.ProxyPinnedSamples,
                    proxyMaxDepthM = record.ProxyMaxDepth,
                    proxyDeepestCollider = record.ProxyDeepestCollider >= 0 && record.ProxyDeepestCollider < _colliders.Count ? _colliders[record.ProxyDeepestCollider].Name : string.Empty,
                    bodySamples = record.BodySamples,
                    bodyPinnedSamples = record.BodyPinnedSamples,
                    bodyFreeSamples = record.BodyFreeSamples,
                    bodyMaxDepthM = record.BodyMaxDepth,
                    bodyWorstSample = record.BodyWorstSample,
                    bodyWorstPinned = record.BodyWorstPinned,
                    bodyWorstWinding = record.Winding,
                    capsuleIntersectionM = record.CapsuleIntersection,
                    capsuleIntersectionPair = record.CapsuleIntersectionPair,
                    capsuleIntersections = record.CapsuleIntersections,
                    minEffectiveGapM = float.IsInfinity(record.MinEffectiveGap) ? float.NaN : record.MinEffectiveGap,
                    minEffectiveGapPair = record.MinEffectiveGapPair,
                    squeezedSamples = record.SqueezedSamples,
                    squeezedPinnedSamples = record.SqueezedPinnedSamples,
                    squeezedParticles = record.SqueezedParticles,
                    squeezedPinnedParticles = record.SqueezedPinnedParticles,
                    skinSamples = record.SkinSamples,
                    skinPinnedSamples = record.SkinPinnedSamples,
                    skinFreeSamples = record.SkinFreeSamples,
                    skinMaxDepthM = record.SkinMaxDepth,
                    skinWorstSample = record.SkinWorstSample,
                    skinWorstWinding = record.SkinWorstWinding,
                    clothSamples = record.ClothSamples,
                    clothPinnedSamples = record.ClothPinnedSamples,
                    clothFreeSamples = record.ClothFreeSamples,
                    clothMaxDepthM = record.ClothMaxDepth,
                    clothWorstSample = record.ClothWorstSample,
                    clothWorstWinding = record.ClothWorstWinding,
                    skinClothBothSamples = record.SkinClothBothSamples,
                    skinClothNeitherSamples = record.SkinClothNeitherSamples,
                    layerOnlySamples = record.LayerOnlySamples,
                };
            }

            return frames;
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

        private string ColliderThicknessText()
        {
            var parts = new List<string>();
            for (var i = 0; i < _colliders.Count; i++)
            {
                parts.Add(_colliders[i].Name + " " + _colliders[i].Collider.Thickness.ToString("0.000", CultureInfo.InvariantCulture));
            }

            return string.Join(", ", parts);
        }

        private static string SkinRadiusRestoreText()
        {
            if (SkirtCloth.SkinRadiusRestoreFrames <= 0 || SkirtCloth.SkinRadiusRestoreStart < 0)
            {
                return string.Format(
                    CultureInfo.InvariantCulture,
                    "off (skin radius {0:0.00} m on every frame; global value unchanged)",
                    SkinRadiusValue);
            }

            return string.Format(
                CultureInfo.InvariantCulture,
                "frames {0}..{1} ({2} frames): skin radius {3:0.00} m -> {4:0.00} m at the midpoint -> {3:0.00} m (cosine-eased ramp; the global {3:0.00} m is unchanged)",
                SkirtCloth.SkinRadiusRestoreStart,
                SkirtCloth.SkinRadiusRestoreStart + SkirtCloth.SkinRadiusRestoreFrames - 1,
                SkirtCloth.SkinRadiusRestoreFrames,
                SkinRadiusValue,
                SkirtCloth.SkinRadiusRestoreMinM);
        }

        private string ObstacleNames()
        {
            var names = new List<string>();
            for (var i = 0; i < _obstacles.Count; i++)
            {
                names.Add(_obstacles[i].Name);
            }

            return string.Join(", ", names);
        }

        private string PropOverlapsByCollider()
        {
            var parts = new List<string>();
            for (var i = 0; i < _obstacles.Count; i++)
            {
                parts.Add(_obstacles[i].Name + " " + _propOverlapsByCollider[i]);
            }

            return string.Join(", ", parts);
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

            for (var i = 0; i < _obstacles.Count; i++)
            {
                if (_obstacles[i].Object != null)
                {
                    UnityEngine.Object.DestroyImmediate(_obstacles[i].Object);
                }
            }

            _obstacles.Clear();

            for (var i = 0; i < _colliders.Count; i++)
            {
                if (_colliders[i].Object != null)
                {
                    UnityEngine.Object.DestroyImmediate(_colliders[i].Object);
                }
            }

            _colliders.Clear();
            for (var i = 0; i < _profileColliders.Count; i++)
            {
                if (_profileColliders[i].Object != null)
                {
                    UnityEngine.Object.DestroyImmediate(_profileColliders[i].Object);
                }
            }

            _profileColliders.Clear();

            if (_pinTargetGo != null)
            {
                UnityEngine.Object.DestroyImmediate(_pinTargetGo);
            }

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

            if (_sourceSkirtMesh != null)
            {
                UnityEngine.Object.DestroyImmediate(_sourceSkirtMesh);
            }
        }
    }
}
#endif
