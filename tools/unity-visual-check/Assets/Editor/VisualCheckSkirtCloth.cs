using System;
using System.Collections.Generic;
using UnityEngine;
using UniVRM10;

namespace UnityVisualCheck.Editor
{
    /// <summary>
    /// One solid obstacle the cloth collides with besides the character's own body capsules: a
    /// prop box of a demo clip or the studio floor. The sequence renderer builds one per prop
    /// box (with its visible frame range) and one for the floor (always visible); the local Obi
    /// rig mirrors each one into a world-space box collider every frame while it is active.
    /// </summary>
    public sealed class ClothObstacle
    {
        /// <summary>The obstacle name (<c>floor</c> or the prop's <c>name</c>), used in the report.</summary>
        public string Name;

        /// <summary>The Unity box collider that describes the obstacle's world box (a prop cube's BoxCollider or the floor box).</summary>
        public BoxCollider Box;

        /// <summary>First clip frame the obstacle is present (inclusive).</summary>
        public int VisibleFrom;

        /// <summary>Last clip frame the obstacle is present (inclusive).</summary>
        public int VisibleTo;

        /// <summary>True for the floor: present on every frame.</summary>
        public bool AlwaysVisible;

        public bool IsActive(int frame)
        {
            return AlwaysVisible || (frame >= VisibleFrom && frame <= VisibleTo);
        }
    }

    /// <summary>
    /// The Obi-free seam between the sequence renderer and the local-only Obi skirt cloth rig.
    ///
    /// Obi is a paid Unity Asset Store package and is not part of this repository, so the committed
    /// editor assembly cannot reference an Obi type. The rig lives in the local editor assembly
    /// (Assets/ObiSmoke/Editor/ObiSkirtClothRig.cs, compiled only when OBI_PRESENT is defined and
    /// absent from a clean checkout) and registers itself into <see cref="SkirtCloth.Factory"/> on
    /// editor load. Without that assembly the factory stays null, the sequence renderer keeps the
    /// VRM spring-bone skirt and <c>-vcSkirtCloth obi</c> exits with a message pointing at the
    /// README ("Obi cloth (local, not distributed)").
    /// </summary>
    public interface ISkirtClothRig : IDisposable
    {
        /// <summary>
        /// Advances the cloth one fixed clip step (the clips are 30 fps) and records the frame's
        /// measurements. Called once per clip frame, after the frame's pose has been applied and
        /// the spring-bone simulation has been stepped, and before the meshes are baked.
        /// </summary>
        void Step(int frame);

        /// <summary>
        /// Moves the skirt vertices of a world-space snapshot mesh to the cloth deformation. Does
        /// nothing when <paramref name="renderer"/> is not the renderer the skirt was cut from.
        /// </summary>
        void WriteSkirtVertices(SkinnedMeshRenderer renderer, Mesh worldMesh);

        /// <summary>The per-character skirt cloth numbers for the sequence report.</summary>
        SequenceSkirtClothReport ToReport();

        /// <summary>
        /// Called after <see cref="Step"/> for every frame that is about to be rendered when the
        /// cloth debug visualisation is on (<c>-vcDebugCloth on</c>). Compares the frame's
        /// mesh-surface penetration - the deepest skirt-surface sample inside a body capsule,
        /// then the smallest clearance - against the frames offered so far and returns true when
        /// this frame is the worst so far; the caller then reads <see cref="DebugFrame"/> and
        /// draws the overlay, so the last image written is the clip's worst frame (for a clip
        /// with no penetration, the frame whose cloth comes closest to a capsule).
        /// </summary>
        bool OfferDebugFrame(int frame);

        /// <summary>The debug geometry of the frame <see cref="OfferDebugFrame"/> just accepted, in world space.</summary>
        SkirtClothDebugFrame DebugFrame { get; }

        /// <summary>the diagnostic debug geometry of the frame just stepped (skin and
        /// clothing penetration markers separately, the worst skin sample's nearest skin triangle
        /// and capsule, the body-mesh layer boundary edges) when -vcPenetrationDiagnostics is on;
        /// null otherwise.</summary>
        SkirtClothDebugFrame CaptureDiagnosticFrame(int frame);
    }

    /// <summary>
    /// One frame's cloth debug geometry in world space, for the overlay drawn by
    /// <see cref="ClothDebugOverlay"/>: the eleven body capsules, every cloth particle (pinned or
    /// free), and one marker per skirt-surface sample that is inside at least one capsule (its
    /// position and its deepest depth). Written by the local Obi rig; the committed editor
    /// assembly only holds the plain data and the drawing code.
    /// </summary>
    public sealed class SkirtClothDebugFrame
    {
        public int Frame;
        public float MaxPenetrationM;
        public float MinClearanceM;
        public int SurfaceSamples;
        public Vector3[] ParticlePositions;
        public bool[] ParticlePinned;
        public Vector3[] ColliderHeads;
        public Vector3[] ColliderTails;
        public float[] ColliderRadii;
        public float[] ColliderThicknessM;
        public string[] ColliderNames;
        public Vector3[] MarkerPositions;
        public float[] MarkerDepths;
        public bool[] MarkerPinned;
        public Vector3[] BodyMarkerPositions;
        public float[] BodyMarkerDepths;
        public bool[] BodyMarkerPinned;

        // spatial skin-penetration diagnostic penetration diagnostics overlay data (null in a run without
        // -vcPenetrationDiagnostics on, so the existing overlay path is unchanged):
        // skin markers are the samples whose skin-layer vote is above 0.5 (region name and
        // coverage cause per marker), clothing markers the samples whose clothing-layer vote
        // is above 0.5, layer boundary segments are the body-mesh skin and clothing boundary
        // edges in world space, and the worst skin sample fields describe the frame's deepest
        // skin sample and its nearest skin triangle.
        public Vector3[] SkinMarkerPositions;
        public float[] SkinMarkerDepths;
        public bool[] SkinMarkerPinned;
        public string[] SkinMarkerRegions;
        public bool[] SkinMarkerOutsideAllCapsules;
        public Vector3[] ClothMarkerPositions;
        public float[] ClothMarkerDepths;
        public bool[] ClothMarkerPinned;
        public Vector3[] SkinBoundarySegments;
        public Vector3[] ClothBoundarySegments;
        public Vector3[] SkinWorstTriangle;
        public int SkinWorstSample = -1;
        public float SkinWorstDepthM;
        public string SkinWorstRegion;
        public string SkinWorstCapsule;
        public string SkinWorstJoint;
        public float SkinWorstJointDistanceM;
        public float SkinWorstCapsuleSignedDistanceM;
        public int SkinWorstInfluenceCount;
        public float SkinWorstDominantWeight;
    }

    /// <summary>
    /// Which body capsules the pinned waistband particles are filtered out of (/// <c>-vcPinCollisionFilter</c>): the pinned particles carry their own Obi collision category
    /// and the named colliders' masks drop it, so those colliders generate no contacts with the
    /// pin ring. <see cref="Off"/> keeps the compiled-in behaviour (no filter).
    /// </summary>
    public enum PinCollisionFilter
    {
        Off = 0,
        Hips = 1,
        HipsThighs = 2,
        All = 3,
    }

    /// <summary>Skirt cloth option values and the factory the local Obi rig registers.</summary>
    public static class SkirtCloth
    {
        public const string Off = "off";
        public const string Obi = "obi";

        public const string OffDescription =
            "off (the VRM spring-bone simulation moves the skirt; no cloth solver)";

        public const string ObiDescription =
            "obi (local Obi 7.2 skinned cloth on the skirt sub-mesh; the skirt VRM spring joints are held at rest local rotation so the cloth is the only skirt simulation)";

        /// <summary>
        /// Set by the local-only Obi rig when the editor loads (an [InitializeOnLoad] class in the
        /// assembly that holds the rig); null in a build without Obi. Signature:
        /// (instance, renderers, characterName, obstacles) -> rig, or null when the character has
        /// no skirt. The obstacles are the clip's prop boxes and the floor, in the order the
        /// report lists them.
        /// </summary>
        public static Func<Vrm10Instance, SkinnedMeshRenderer[], string, IReadOnlyList<ClothObstacle>, ISkirtClothRig> Factory;

        /// <summary>
        /// Contact passes per clip step for the local Obi rig, set from -vcClothContactPasses (1 by
        /// default). Obi generates collider contacts once per solver step from the positions at its
        /// start and keeps them fixed through the substeps; a value of 2 runs the step as two
        /// half-steps (same substep count and substep length) and refreshes the contacts mid-step.
        /// The seated scenarios use 2: a free-falling skirt hem strikes the floor at 2.2 m/s while
        /// the seated pose lands and with one pass is 3 cm deep in the floor for a frame.
        /// </summary>
        public static int ContactPasses = 1;

        /// <summary>
        /// Self-collision between the cloth's own particles, set from -vcClothSelfCollisions (off
        /// by default). Obi's ObiActor.SetSelfCollisions only sets the solver phases when
        /// Application.isPlaying, so in a batch-mode edit-mode session the local rig sets the
        /// SelfCollide flag of its particles' solver phases itself; the report's
        /// selfCollisionParticles counts the flagged particles.
        /// </summary>
        public static bool SelfCollisions = false;

        /// <summary>
        /// The cloth debug visualisation, set from -vcDebugCloth (off by default): the local rig
        /// records the worst mesh-surface penetration frame of the clip (body capsules, cloth
        /// particles, pin points and red penetration markers) and the sequence renderer draws
        /// the overlay onto that rendered frame (debug-&lt;clip&gt;.png). Needs -vcSkirtCloth obi.
        /// </summary>
        public static bool DebugCloth = false;

        /// <summary>Hips capsule radius override for the collision-coverage sweep (-vcHipsRadius),
        /// metres: 0 keeps the rig's default radius.</summary>
        public static float HipsRadiusOverride = 0f;

        /// <summary>Lower-leg capsule radius override for the targeted-capsule sweep (-vcLowerLegRadius),
        /// metres: 0 keeps the rig's default radius (0.050 m). Both lower-leg capsules use it.</summary>
        public static float LowerLegRadiusOverride = 0f;

        /// <summary>Hand capsule extension for the targeted-capsule sweep (-vcHandCapsuleExtension), metres:
        /// the hand capsule tail moves this far past its current end (the middle-finger proximal
        /// bone, or the fallback length along the forearm); 0 keeps the current end.</summary>
        public static float HandCapsuleExtensionM = 0f;

        /// <summary>Pelvis proxy override for the collision-coverage sweep (-vcPelvisProxy): NaN keeps
        /// the rig's default, 0 disables the proxy, a negative value sizes the capsule from the
        /// mesh-measured p95 radial extent (the skinned-mesh collision pelvis band p95), a positive value is the
        /// capsule radius in metres. The pelvis capsule runs from the Hips bone down to the crotch.</summary>
        public static float PelvisProxyRadius = float.NaN;

        /// <summary>Torso capsule override for the collision-coverage sweep (-vcTorsoProxy), metres:
        /// NaN keeps the rig's default, 0 disables the capsule, a positive value is the radius of
        /// the Spine -> Chest capsule.</summary>
        public static float TorsoProxyRadius = float.NaN;

        /// <summary>Waistband pin compliance override for the waistband-pin sweep sweep (-vcWaistbandPinCompliance),
        /// metres/newton: NaN keeps the rig's compiled-in value (2.0). The pin constraints are the
        /// dynamic ObiPinConstraintsBatch the rig adds on the Hips bone; a larger compliance is a
        /// softer hold (the ring yields further to a collision before the pin pulls it back).</summary>
        public static float WaistbandPinComplianceOverride = float.NaN;

        /// <summary>Pin collision filter for the waistband-pin sweep sweep (-vcPinCollisionFilter): which body
        /// capsules skip contacts with the pinned waistband particles. The pinned particles get
        /// their own Obi collision category and the named colliders' masks drop it; Off keeps the
        /// compiled-in behaviour (no filter, every pinned particle collides with every capsule).</summary>
        public static PinCollisionFilter PinCollisionFilterMode = PinCollisionFilter.Off;

        /// <summary>Surface-collision switch for the surface-collision sweep sweep (-vcClothSurfaceCollisions
        /// on|off, off by default): sets ObiActor.surfaceCollisions on the local Obi skirt cloth,
        /// so the solver tests the skirt's 3,520 triangles instead of its 1,848 particle points.
        /// The property marks solver.dirtySimplices; the solver rebuilds its simplex list and
        /// simplexCounts in PushSimplices on the next StartSimulation.</summary>
        public static bool SurfaceCollisions = false;

        /// <summary>Surface-collision solver iterations for the surface-collision sweep sweep
        /// (-vcClothSurfaceIterations, 1..32, default 8 = Obi's default).</summary>
        public static int SurfaceCollisionIterations = 8;

        /// <summary>Surface-collision solver tolerance for the surface-collision sweep sweep
        /// (-vcClothSurfaceTolerance, metres, default 0.005 = Obi's default).</summary>
        public static float SurfaceCollisionTolerance = 0.005f;

        /// <summary>Max depenetration for the depenetration/margin sweep sweep (-vcMaxDepenetration), metres per
        /// second: the solver's velocity cap on one-step depenetration of a particle that starts
        /// a step inside a collider. Obi's default is 10 m/s and the collider path applies it
        /// with the full step time (10 x 1/30 s = 0.333 m/step at the rig's 30 fps); the rig
        /// sets it explicitly so the reported value and the sweep value come from the same
        /// path. The rig's deepest measured penetration (0.037 m proxy, 0.063 m body mesh) is
        /// far below that cap.</summary>
        public static float MaxDepenetration = 10f;

        /// <summary>Collision margin for the depenetration/margin sweep sweep (-vcCollisionMargin), metres: the
        /// solver's contact-generation band (broadphase box expansion and narrowphase contact
        /// distance) around each particle sphere. Obi's default is 0.02 m; the rig sets it
        /// explicitly so the reported value and the sweep value come from the same path.</summary>
        public static float CollisionMargin = 0.02f;

        /// <summary>Character collision profile for the collision-profile prototype prototype (-vcCollisionProfile),
        /// path to a character-collision-profile/1 JSON file; empty keeps the eleven capsules.
        /// The profile primitives are added on top of the base capsules (never replace them)
        /// and follow their humanoid bones through the local Obi collider adapter.</summary>
        public static string CollisionProfilePath = string.Empty;

        /// <summary>Primitive selection for the loaded profile (-vcCollisionProfilePrimitives):
        /// comma-separated primitive ids or region names (pelvis, torso, ...) or "all".</summary>
        public static string CollisionProfileSelection = string.Empty;

        /// <summary>Skin-penetration spatial and temporal diagnostics (-vcPenetrationDiagnostics on|off,
        /// off by default): classifies every skin-layer penetration sample by anatomical
        /// region, nearest existing capsule and coverage cause, skinning evidence and frame, and
        /// writes the per-frame report plus a per-sample CSV into the output directory. Read-only:
        /// it never changes a collider, the solver or the metric. False leaves the rig and the report
        /// path untouched.</summary>
        public static bool PenetrationDiagnostics = false;

        /// <summary>Absolute output directory for the penetration diagnostics artefacts, set by the
        /// sequence renderer from -vcOut when -vcPenetrationDiagnostics is on.</summary>
        public static string OutputDirectory = string.Empty;

        /// <summary>Cloth obstacle names left out of the local Obi rig's obstacle colliders
        /// (-vcClothSkipObstacles, comma separated, e.g. vault_box): the prop still renders and is
        /// measured for its viewport margin, but the cloth collides with the remaining boxes and
        /// the floor only. Empty keeps every obstacle. Used to isolate one obstacle's contribution
        /// to the cloth state.</summary>
        public static string ObstacleSkipNames = string.Empty;

        /// <summary>First clip frame of the scheduled skin-radius restore (-vcSkinRadiusRestoreStart,
        /// -1 = off): from this frame a window of <see cref="SkinRadiusRestoreFrames"/> frames ramps
        /// the skin-constraint radius from SkinRadiusM down to <see cref="SkinRadiusRestoreMinM"/> and
        /// back to SkinRadiusM, pulling a stretched hem back toward its skinned position after it
        /// leaves an obstacle. SkinRadiusM itself is never changed, so the lying drape keeps its
        /// loose radius.</summary>
        public static int SkinRadiusRestoreStart = -1;

        /// <summary>Length of the scheduled skin-radius restore window in clip frames
        /// (-vcSkinRadiusRestoreFrames, 0 = off): number of consecutive frames over which the skin
        /// radius goes SkinRadiusM -> SkinRadiusRestoreMinM -> SkinRadiusM (triangular ramp, the
        /// minimum at the window's midpoint).</summary>
        public static int SkinRadiusRestoreFrames = 0;

        /// <summary>Smallest skin-constraint radius of the restore window (-vcSkinRadiusRestoreMin,
        /// default 0.08 m): must be > 0 and <= SkinRadiusM.</summary>
        public static float SkinRadiusRestoreMinM = 0.08f;

        /// <summary>Skin-constraint compliance override for the grounded sit_floor / skin-compliance sweep (-vcSkinCompliance,
        /// Obi compliance units): NaN keeps the rig's compiled-in SkinCompliance (0.05). The solver
        /// time-scales it by the substep (compliance / dt^2), so a smaller value is a stiffer tie
        /// to the rigid skinned skirt shape and 0 is a hard limit at the radius.</summary>
        public static float SkinComplianceOverride = float.NaN;

        /// <summary>Skin-constraint radius override for the grounded sit_floor / skin-compliance sweep (-vcSkinRadius, metres):
        /// 0 keeps the rig's compiled-in SkinRadiusM (0.50 m). A smaller radius confines every
        /// particle closer to its rigid skinned position.</summary>
        public static float SkinRadiusOverride = 0f;

        /// <summary>Cloth collision-material friction override for the cloth-friction and leash sweep
        /// (-vcClothFriction, Coulomb coefficient >= 0): an Obi collider material assigned to the
        /// cloth actor with this static and dynamic friction. The rig otherwise leaves the cloth
        /// and every collider without a collision material, which is Obi's zero-friction default
        /// struct, so every cloth-body and cloth-floor contact is frictionless. NaN keeps the rig
        /// unchanged.</summary>
        public static float ClothFrictionOverride = float.NaN;

        /// <summary>Static friction of the cloth material (-vcClothStaticFriction): NaN keeps the
        /// ClothFrictionOverride value (set apart so the static and the dynamic friction can be
        /// swept separately).</summary>
        public static float ClothStaticFrictionOverride = float.NaN;

        /// <summary>Dynamic friction of the cloth material (-vcClothDynamicFriction): NaN keeps the
        /// ClothFrictionOverride value.</summary>
        public static float ClothDynamicFrictionOverride = float.NaN;

        /// <summary>Adhesion of the cloth material (-vcClothStickiness, 0 = none): Obi's sticky
        /// contact pull, active within <see cref="ClothStickDistance"/> metres of the collider.</summary>
        public static float ClothStickiness = 0f;

        /// <summary>Reach of the cloth material's adhesion (-vcClothStickDistance, metres).</summary>
        public static float ClothStickDistance = 0f;

        /// <summary>Body capsule collision-material friction override (-vcBodyFriction, Coulomb
        /// coefficient >= 0): the same material put on the body capsules only (the cloth and the
        /// floor keep their zero-friction default), so the sweep separates cloth-body friction
        /// from cloth-floor friction. NaN keeps the rig unchanged.</summary>
        public static float BodyFrictionOverride = float.NaN;

        /// <summary>Garment behaviour map mode for the garment behaviour-map experiment (-vcBehaviourMap
        /// off|ramp|step, default off): off keeps the single global constraint values; "ramp"
        /// classifies every particle by its rest height into the pinned waistband, the leashed
        /// hip/upper-thigh region and the free lower skirt/hem, and applies a per-particle,
        /// constraint-specific weight with a continuous ramp across the region boundaries;
        /// "step" uses the same weights with a hard boundary instead of the ramp. The weight
        /// semantics are per constraint: skin (leash radius and compliance), pin (soft-pin
        /// linear compliance below the waistband), distance (compression slack) and bending
        /// (compliance and max bending). The formulas are the rig's Behaviour* constants and the
        /// report's behaviourMapMethod text.</summary>
        public static string BehaviourMapMode = "off";

        /// <summary>Region-limited sticking constraint for the garment behaviour-map experiment
        /// (-vcRegionSticking on|off, default off): a positional pin constraint limited to the
        /// top-facing thigh and knee collar bands, created when a free particle first comes
        /// within the lap-contact band of the sticky region and released when the particle is
        /// pulled beyond <see cref="StickReleaseM"/> from the recorded target or held longer
        /// than <see cref="StickMaxFrames"/> frames (0 = no age limit).</summary>
        public static bool RegionSticking = false;

        /// <summary>Linear compliance of the sticking pin constraints (-vcStickCompliance,
        /// metres/newton, default 0.001): the pin compliance is divided by the substep squared,
        /// so 0.001 is a near-hard hold at the 1/360 s substep.</summary>
        public static float StickCompliance = 0.001f;

        /// <summary>Release distance of a sticking constraint (-vcStickRelease, metres, default
        /// 0.05): the distance between a stuck particle and its recorded target beyond which the
        /// sticking constraint is released.</summary>
        public static float StickReleaseM = 0.05f;

        /// <summary>Maximum hold of a sticking constraint (-vcStickMaxFrames, clip frames, default
        /// 0 = no limit): a stuck particle is released after holding this many frames.</summary>
        public static int StickMaxFrames = 0;

        /// <summary>Obstacle collision-material friction override (-vcObstacleFriction, Coulomb
        /// coefficient 0..2): the same material put on the floor and prop obstacle colliders only
        /// (the body capsules and the cloth keep their zero-friction default), so the sweep
        /// separates cloth-floor friction from cloth-body friction. NaN keeps the rig
        /// unchanged.</summary>
        public static float ObstacleFrictionOverride = float.NaN;

        /// <summary>Distance-constraint compression allowance override (-vcMaxCompression, 0..1):
        /// NaN keeps the compiled-in MaxCompression (1.0). Smaller values resist edge shortening more
        /// (Obi's 0 treats the cloth as an incompressible shell; 1 lets an edge shorten freely).</summary>
        public static float MaxCompressionOverride = float.NaN;

        /// <summary>Tether scale override (-vcTetherScale, 0.1..2; 0 = off): a positive value enables
        /// the tether constraints at that scale (Obi's default is 1; the recorded 1.02 froze the hem,
        /// 1.2 is the test value). 0 keeps the compiled-in TethersEnabled (off).</summary>
        public static float TetherScale = 0f;

        /// <summary>Actor-wide bending constraint slack override (-vcMaxBending, metres, 0..0.5):
        /// NaN keeps the compiled-in MaxBending (0.08 m).</summary>
        public static float MaxBendingOverride = float.NaN;

        /// <summary>Actor-wide bending compliance override (-vcBendCompliance, 0..1):
        /// NaN keeps the compiled-in BendCompliance (0.05).</summary>
        public static float BendComplianceOverride = float.NaN;

        /// <summary>Behaviour-map leashed skin radius override (-vcBehaviourLeashRadius, metres):
        /// NaN keeps BehaviourLeashRadiusM (0.15 m).</summary>
        public static float BehaviourLeashRadiusOverride = float.NaN;

        /// <summary>Behaviour-map leashed skin compliance override (-vcBehaviourLeashCompliance):
        /// NaN keeps BehaviourLeashCompliance (0.0005).</summary>
        public static float BehaviourLeashComplianceOverride = float.NaN;

        /// <summary>Behaviour-map lower ramp boundary override (-vcBehaviourLeashBottom, 0..1):
        /// NaN keeps BehaviourLeashBottom (0.42).</summary>
        public static float BehaviourLeashBottomOverride = float.NaN;

        /// <summary>Behaviour-map upper ramp boundary override (-vcBehaviourLeashTop, 0..1):
        /// NaN keeps BehaviourLeashTop (0.62).</summary>
        public static float BehaviourLeashTopOverride = float.NaN;

        /// <summary>Behaviour-map soft-pin lower boundary override (-vcBehaviourPinBottom, 0..1.1):
        /// NaN keeps BehaviourPinBottom (0.82); values >= 1 disable extra soft pins below the waistband.</summary>
        public static float BehaviourPinBottomOverride = float.NaN;

        /// <summary>Behaviour-map minimum distance compression slack fraction at full leash weight
        /// (-vcBehaviourDistanceMinSlack, 0..1): NaN keeps 0 (incompressible at full leash weight);
        /// 1 keeps full baseline MaxCompression buckling slack.</summary>
        public static float BehaviourDistanceMinSlackOverride = float.NaN;

        /// <summary>Behaviour-map leashed max-bending override (-vcBehaviourMaxBending, metres):
        /// NaN keeps BehaviourLeashMaxBending (0.02 m).</summary>
        public static float BehaviourMaxBendingOverride = float.NaN;

        /// <summary>Behaviour-map leashed bend-compliance override (-vcBehaviourBendCompliance):
        /// NaN keeps BehaviourLeashBendCompliance (0.005).</summary>
        public static float BehaviourBendComplianceOverride = float.NaN;
    }

    /// <summary>
    /// The skirt cloth numbers of one character in the sequence report: the rig (counts, colliders,
    /// material, solver), what the simulation did (displacement of the cloth particles from the
    /// rigid skinned skirt, max and p99, and the smallest clearance between a particle and a body
    /// collider), the hand-capsule overlap measurement (particle centre within a hand capsule
    /// radius), the prop/floor obstacle overlaps, the drape measurement over the clip's lying
    /// frames (free particle heights above the floor, lap contact fraction) and the gravity
    /// free-fall probe. Written by the local Obi rig; a character without a skirt (or a run with
    /// -vcSkirtCloth off) reports enabled false and a note.
    /// </summary>
    [Serializable]
    public class SequenceSkirtClothReport
    {
        public bool enabled;
        public string note;
        public string rig;
        public string backend;
        public int particles;
        public int pinnedParticles;
        public string pin;
        public int skirtVertices;
        public int skirtTriangles;
        public int colliders;
        public string colliderBones;
        public string colliderRadiiM;
        public string colliderThicknessesM;
        public int substeps;
        public int contactPasses;
        public float stepSeconds;
        public int solverSteps;
        public int warmupFrames;
        public float gravityY;
        public float damping;
        public float skinRadiusM;
        public float skinBackstopRadiusM;
        public float skinCompliance;
        public float clothFriction;
        public float clothStaticFriction;
        public float clothDynamicFriction;
        public float clothStickiness;
        public float clothStickDistance;
        public float bodyFriction;
        public float obstacleFriction;
        public float particleCollisionRadiusM;
        public float colliderThicknessM;
        public float stretchCompliance;
        public float maxCompression;
        public float bendingCompliance;
        public float maxBending;
        public float drag;
        public float lift;
        public bool tethers;
        public float tetherScale;
        public string skinRadiusRestore;
        public int skinRadiusRestoreStartFrame;
        public int skinRadiusRestoreFrames;
        public float skinRadiusRestoreMinM;
        public float skinRadiusRestoreAppliedMinM;
        public int skinRadiusRestoreAppliedMinFrame;
        public int hemRingParticles;
        public float hemRingRestHeightMinM;
        public float hemRingRestHeightMaxM;
        public float hemMaxLiftM;
        public int hemMaxLiftFrame;
        public float hemMinRadialChangeM;
        public int hemMinRadialChangeFrame;
        public int hemTailFrames;
        public float hemTailMeanLiftM;
        public float hemTailMeanRadialChangeM;
        public float[] hemMeanLiftByFrame;
        public float[] lapContactByFrame;
        public float[] floorContactByFrame;
        public float[] hemMeanRadialChangeByFrame;
        public float[] hemMeanDisplacementByFrame;
        public float[] hemMaxDisplacementByFrame;
        public bool selfCollisions;
        public int selfCollisionParticles;
        public int particleCollisionIterations;
        public int particleContacts;
        public int particleContactFrames;
        public int particleContactsMax;
        public int distanceIterations;
        public int bendingIterations;
        public int skinIterations;
        public int collisionIterations;

        // Collision and constraint configuration (collision-coverage sweep instrumentation; reported, not changed):
        // the surface-collision switch and simplex counts, the solver's collision parameters, and
        // the evaluation order / iterations of the constraint groups the rig configures.
        public bool surfaceCollisions;
        public int simplexCount;
        public int simplexPointCount;
        public int simplexEdgeCount;
        public int simplexTriangleCount;
        public float maxDepenetration;
        public float collisionMargin;
        public float colliderCCD;
        public float particleCCD;
        public int surfaceCollisionIterations;
        public float surfaceCollisionTolerance;
        public bool distanceConstraintEnabled;
        public string distanceEvaluationOrder;
        public bool bendingConstraintEnabled;
        public string bendingEvaluationOrder;
        public bool skinConstraintEnabled;
        public string skinEvaluationOrder;
        public bool collisionConstraintEnabled;
        public string collisionEvaluationOrder;
        public bool particleCollisionConstraintEnabled;
        public string particleCollisionEvaluationOrder;
        public bool pinConstraintEnabled;
        public string pinEvaluationOrder;
        public int pinIterations;
        public float maxDisplacementM;
        public int maxDisplacementFrame;
        public int maxDisplacementParticle;
        public float p99DisplacementM;
        public float meanDisplacementM;
        public long displacementSamples;
        public float minColliderClearanceM;
        public int minColliderClearanceFrame;
        public long colliderOverlapSamples;
        public long colliderOverlapPinnedSamples;
        public long colliderOverlapFreeSamples;
        public long colliderOverlapFreeDeeperThan1mm;
        public long colliderOverlapFreeDeeperThan1cm;
        public long colliderOverlapFreeDeeperThan2cm;
        public long overlapSamplesDeeperThan1cm;
        public long overlapSamplesDeeperThan2cm;
        public long overlapSamplesDeeperThan5cm;
        public long overlapSamplesDeeperThan8cm;
        public int overlapFrames;
        public int firstOverlapFrame;
        public int lastOverlapFrame;
        public float worstOverlapClearanceM;
        public int worstOverlapClearanceFrame;
        public int worstOverlapClearanceParticle;
        public string worstOverlapClearanceCollider;
        public float worstFreeOverlapClearanceM;
        public int worstFreeOverlapFrame;
        public int worstFreeOverlapParticle;
        public string worstFreeOverlapCollider;
        public float worstPinnedOverlapClearanceM;
        public int worstPinnedOverlapFrame;
        public string overlapsByCollider;
        public float rigidReferenceErrorM;
        public float gravityProbeMps2;
        public float gravityProbeDropM;
        public float gravityProbeExpectedDropM;
        public int gravityProbeSteps;
        public string gravityProbe;
        public long handOverlapSamples;
        public int handOverlapFrames;
        public int handOverlapFirstFrame;
        public int handOverlapLastFrame;
        public long handOverlapLeftSamples;
        public long handOverlapRightSamples;
        public long handOverlapPinnedSamples;
        public long handOverlapFreeSamples;
        public int handOverlapFreeFrames;
        public float worstHandOverlapDepthM;
        public int worstHandOverlapFrame;
        public int worstHandOverlapParticle;
        public string worstHandOverlapHand;
        public float worstFreeHandOverlapDepthM;
        public int worstFreeHandOverlapFrame;
        public int worstFreeHandOverlapParticle;
        public string worstFreeHandOverlapHand;
        public int colliderContacts;

        // Prop and floor obstacle colliders (the scene's solid objects) and their overlaps.
        public int obstacleColliders;
        public string obstacleNames;
        public long propOverlapSamples;
        public long propOverlapFreeSamples;
        public long propOverlapPinnedSamples;
        public long propOverlapFreeDeeperThan1mm;
        public long propOverlapFreeDeeperThan1cm;
        public long propNearSamples;
        public int propOverlapFrames;
        public int propOverlapFirstFrame;
        public int propOverlapLastFrame;
        public string propOverlapFrameList;
        public float worstPropOverlapDepthM;
        public int worstPropOverlapFrame;
        public int worstPropOverlapParticle;
        public string worstPropOverlapCollider;
        public float worstFreePropOverlapDepthM;
        public int worstFreePropOverlapFrame;
        public int worstFreePropOverlapParticle;
        public string worstFreePropOverlapCollider;
        public float worstPinnedPropOverlapDepthM;
        public int worstPinnedPropOverlapFrame;
        public string propOverlapsByCollider;

        // Stiffness / explosion guards over every particle sample.
        public long nonFiniteParticleSamples;
        public float minParticleHeightM;
        public float maxParticleHeightM;

        // Drape over the clip's lying frames (hips and chest below drapeLyingHeightM).
        public float drapeLyingHeightM;
        public int drapeLyingFrames;
        public int drapeLyingFirstFrame;
        public int drapeLyingLastFrame;
        public long drapeSamples;
        public float drapeMeanHeightM;
        public float drapeMaxHeightM;
        public float drapeMinHeightM;
        public float drapeRigidMeanHeightM;
        public float drapeLapContactThresholdM;
        public long drapeLapContactSamples;
        public float drapeLapContactFraction;
        public long drapeFloorContactSamples;
        public float drapeFloorContactFraction;

        // Waistband hold: dynamic pin constraints on the Hips bone (linear compliance > 0, the
        // particles keep their inverse mass) and the waistband particles' displacement from
        // their rigid skinned position.
        public float waistbandPinCompliance;
        public float waistbandMaxDisplacementM;
        public float waistbandMeanDisplacementM;
        public long waistbandDisplacementSamples;

        // Pin collision filter: the pinned particles' Obi collision category and mask,
        // and the body capsules whose masks exclude that category (pinned collisions skipped -
        // those colliders generate no contacts with the pin ring).
        public string pinCollisionFilter;
        public int pinCollisionCategory;
        public string pinCollisionMask;
        public string pinnedCollisionsSkipped;

        // Skin-relative pin offset: per pinned particle and frame, the distance between
        // the pin target (the rest ring carried rigidly by the Hips bone) and the posed skinned
        // (rigid) skirt position of the same particle - the rest ring's offset from the posed
        // skinned waist. Measured, not changed: the pin target still holds the rest offset.
        public float pinSkinOffsetMaxM;
        public int pinSkinOffsetWorstFrame;
        public int pinSkinOffsetWorstParticle;
        public float pinSkinOffsetMeanM;
        public long pinSkinOffsetSamples;

        // The rest ring (pin target) against the posed skinned body waist: the body-mesh inside
        // vote and nearest-triangle distance at the 212 pin target positions, every frame (the
        // same tests the skirt surface samples use). inside samples = pin target samples inside
        // the body mesh (in the waist skin), worst depth = their depth in the skin.
        public long pinRingToBodySamples;
        public long pinRingToBodyInsideSamples;
        public float pinRingToBodyWorstInsideDepthM;
        public int pinRingToBodyWorstInsideFrame;
        public int pinRingToBodyWorstInsideParticle;
        public float pinRingToBodyMeanDistanceM;
        public float pinRingToBodyMaxDistanceM;
        public int pinRingToBodyMaxDistanceFrame;

        // Limb mesh extents at rest (dominant-weight vertices, radial distance to the bone
        // segment) and the waistband ring radius around the hips capsule axis.
        public string limbMeshExtents;
        public int thighMeshVertices;
        public float thighMeshRadialMedianM;
        public float thighMeshRadialP95M;
        public float thighMeshRadialMaxM;
        public float thighMeshRadialMaxCoveredM;
        public float thighMeshTMin;
        public float thighMeshTMax;
        public float waistbandRingRadiusMinM;
        public float waistbandRingRadiusMedianM;
        public float waistbandRingRadiusMaxM;

        // Mesh-surface penetration: barycentric samples of the rendered skirt triangles against
        // the eleven body capsules (a sample is inside a capsule when its distance to the capsule
        // axis is below the capsule radius; depth = radius - distance). A sample is waistband
        // (pinned) when its triangle has a waistband vertex, else free.
        public int meshSurfaceSubdivisions;
        public int meshSurfaceSamplesPerTriangle;
        public int meshSurfaceSamplesPerFrame;
        public long meshSurfaceSamples;
        public long meshSurfaceColliderTests;
        public long meshSurfaceOverlapSamples;
        public long meshSurfaceOverlapPinnedSamples;
        public long meshSurfaceOverlapFreeSamples;
        public long meshSurfaceOverlapSamplesDeeperThan1cm;
        public long meshSurfaceOverlapPinnedDeeperThan1cm;
        public long meshSurfaceOverlapFreeDeeperThan1cm;
        public long meshSurfaceOverlapSamplesDeeperThan2cm;
        public int meshSurfaceOverlapFrames;
        public int meshSurfaceOverlapFirstFrame;
        public int meshSurfaceOverlapLastFrame;
        public int meshSurfaceOverlapFreeFrames;
        public float meshSurfaceWorstDepthM;
        public int meshSurfaceWorstDepthFrame;
        public int meshSurfaceWorstDepthSample;
        public string meshSurfaceWorstDepthCollider;
        public bool meshSurfaceWorstDepthPinned;
        public float meshSurfaceWorstFreeDepthM;
        public int meshSurfaceWorstFreeFrame;
        public int meshSurfaceWorstFreeSample;
        public string meshSurfaceWorstFreeCollider;
        public float meshSurfaceWorstPinnedDepthM;
        public int meshSurfaceWorstPinnedFrame;
        public int meshSurfaceWorstPinnedSample;
        public string meshSurfaceWorstPinnedCollider;
        public string meshSurfaceOverlapsByCollider;
        public string meshSurfaceMaxDepthByCollider;
        public float meshSurfaceMinClearanceM;
        public int meshSurfaceMinClearanceFrame;
        public string meshSurfaceMinClearanceCollider;

        // Actual body-mesh penetration: the same 9900 skirt-surface samples measured
        // against the actual animated body mesh - the Body renderer's baked skinned mesh without
        // its 220 skirt triangles (10774 triangles, 6642 vertices) - instead of the capsule
        // proxies. A sample is inside when the algebraic ray-crossing count averaged over 24 fixed
        // directions is above 0.5 (for a closed oriented mesh that count is the winding number, so
        // it reads 1 in the body skin and 2 in skin plus top; the open top and body-skin edges
        // are a mean solid-angle fraction instead of a half-space sign - the nearest-surface
        // normal sign fails at the top's open hem); depth = distance to the nearest body triangle.
        // bodyMeshSurfaceWorstWinding is the exact generalized winding number of the whole mesh at
        // the worst sample of each frame, the independent check of the vote.
        public int bodyMeshSurfaceTriangles;
        public int bodyMeshSurfaceVertices;
        public int bodyMeshSurfaceWeldedVertices;
        public int bodyMeshSurfaceComponents;
        public int bodyMeshSurfaceBoundaryEdges;
        public int bodyMeshSurfaceNonManifoldEdges;
        public int bodyMeshSurfaceSamplesPerFrame;
        public long bodyMeshSurfaceSamples;
        public long bodyMeshSurfaceInsideSamples;
        public long bodyMeshSurfaceInsidePinnedSamples;
        public long bodyMeshSurfaceInsideFreeSamples;
        public long bodyMeshSurfaceInsideSamplesDeeperThan1cm;
        public long bodyMeshSurfaceInsidePinnedDeeperThan1cm;
        public long bodyMeshSurfaceInsideFreeDeeperThan1cm;
        public long bodyMeshSurfaceInsideSamplesDeeperThan2cm;
        public int bodyMeshSurfaceInsideFrames;
        public int bodyMeshSurfaceInsideFirstFrame;
        public int bodyMeshSurfaceInsideLastFrame;
        public float bodyMeshSurfaceWorstDepthM;
        public int bodyMeshSurfaceWorstDepthFrame;
        public int bodyMeshSurfaceWorstDepthSample;
        public bool bodyMeshSurfaceWorstDepthPinned;
        public float bodyMeshSurfaceWorstFreeDepthM;
        public int bodyMeshSurfaceWorstFreeFrame;
        public int bodyMeshSurfaceWorstFreeSample;
        public float bodyMeshSurfaceWorstPinnedDepthM;
        public int bodyMeshSurfaceWorstPinnedFrame;
        public int bodyMeshSurfaceWorstPinnedSample;
        public float bodyMeshSurfaceWorstWinding;
        public int bodyMeshSurfaceWorstWindingFrame;
        public int bodyMeshSurfaceRayCount;
        public string bodyMeshSurfaceMethod;
        public BodyMeshSurfaceFrame[] bodyMeshSurfaceFrames;

        // Layer split of the body-mesh metric. The Body renderer's sub-meshes are
        // classified by material name: the skin layer is every sub-mesh whose material name
        // contains SKIN (the body skin), the clothing layer is every other sub-mesh of the same
        // renderer (the blouse top Tops_01_CLOTH, the shoes Shoes_01_CLOTH, the hair back
        // HairBack_00_HAIR). The skin triangles are stored first in the triangle list, so the
        // whole-mesh vote and winding above are the exact sum of the two layer votes and windings
        // and every bodyMeshSurface* number is unchanged. A sample is inside a layer when that
        // layer's own 24-direction vote is above 0.5; depth is the distance to the nearest
        // triangle of the same layer. The material names and the triangle / vertex counts identify
        // the layers; bodyMeshLayerMethod states the classification in words.
        public int bodyMeshSkinSurfaceTriangles;
        public int bodyMeshSkinSurfaceVertices;
        public string bodyMeshSkinSurfaceMaterials;
        public long bodyMeshSkinSurfaceInsideSamples;
        public long bodyMeshSkinSurfaceInsidePinnedSamples;
        public long bodyMeshSkinSurfaceInsideFreeSamples;
        public long bodyMeshSkinSurfaceInsideSamplesDeeperThan1cm;
        public long bodyMeshSkinSurfaceInsidePinnedDeeperThan1cm;
        public long bodyMeshSkinSurfaceInsideFreeDeeperThan1cm;
        public long bodyMeshSkinSurfaceInsideSamplesDeeperThan2cm;
        public int bodyMeshSkinSurfaceInsideFrames;
        public int bodyMeshSkinSurfaceInsideFirstFrame;
        public int bodyMeshSkinSurfaceInsideLastFrame;
        public float bodyMeshSkinSurfaceWorstDepthM;
        public int bodyMeshSkinSurfaceWorstDepthFrame;
        public int bodyMeshSkinSurfaceWorstDepthSample;
        public bool bodyMeshSkinSurfaceWorstDepthPinned;
        public float bodyMeshSkinSurfaceWorstFreeDepthM;
        public int bodyMeshSkinSurfaceWorstFreeFrame;
        public int bodyMeshSkinSurfaceWorstFreeSample;
        public float bodyMeshSkinSurfaceWorstPinnedDepthM;
        public int bodyMeshSkinSurfaceWorstPinnedFrame;
        public int bodyMeshSkinSurfaceWorstPinnedSample;
        public float bodyMeshSkinSurfaceWorstWinding;
        public int bodyMeshSkinSurfaceWorstWindingFrame;
        public int bodyMeshClothSurfaceTriangles;
        public int bodyMeshClothSurfaceVertices;
        public string bodyMeshClothSurfaceMaterials;
        public long bodyMeshClothSurfaceInsideSamples;
        public long bodyMeshClothSurfaceInsidePinnedSamples;
        public long bodyMeshClothSurfaceInsideFreeSamples;
        public long bodyMeshClothSurfaceInsideSamplesDeeperThan1cm;
        public long bodyMeshClothSurfaceInsidePinnedDeeperThan1cm;
        public long bodyMeshClothSurfaceInsideFreeDeeperThan1cm;
        public long bodyMeshClothSurfaceInsideSamplesDeeperThan2cm;
        public int bodyMeshClothSurfaceInsideFrames;
        public int bodyMeshClothSurfaceInsideFirstFrame;
        public int bodyMeshClothSurfaceInsideLastFrame;
        public float bodyMeshClothSurfaceWorstDepthM;
        public int bodyMeshClothSurfaceWorstDepthFrame;
        public int bodyMeshClothSurfaceWorstDepthSample;
        public bool bodyMeshClothSurfaceWorstDepthPinned;
        public float bodyMeshClothSurfaceWorstFreeDepthM;
        public int bodyMeshClothSurfaceWorstFreeFrame;
        public int bodyMeshClothSurfaceWorstFreeSample;
        public float bodyMeshClothSurfaceWorstPinnedDepthM;
        public int bodyMeshClothSurfaceWorstPinnedFrame;
        public int bodyMeshClothSurfaceWorstPinnedSample;
        public float bodyMeshClothSurfaceWorstWinding;
        public int bodyMeshClothSurfaceWorstWindingFrame;
        // Whole-mesh inside samples that are inside both layer votes, and whole-mesh inside
        // samples that neither layer vote counts inside (a fractional sum across the two open
        // layers): whole = skin + clothing - both + neither - layerOnly, the residual layerOnly
        // being the samples whose single layer vote is above 0.5 while the whole-mesh sum is not
        // (the other layer's vote is negative, the open blouse bowl seen from outside).
        public long bodyMeshSurfaceInsideBothLayersSamples;
        public long bodyMeshSurfaceInsideNeitherLayerSamples;
        // Explicit count of samples whose single layer vote is above 0.5 while the summed
        // whole-mesh vote is not. The identity whole = skin + clothing - both +
        // neither - layerOnly holds per frame and per clip; bodyMeshSurfaceLayerOnlySamples is
        // the clip total and the per-frame entry carries the frame count.
        public long bodyMeshSurfaceLayerOnlySamples;
        public string bodyMeshLayerMethod;

        /// <summary>One frame with a proxy capsule overlap or a body-mesh penetration: the proxy sample count and depth, the actual body-mesh count and depth, the frame's capsule-pair geometry and the squeezed samples / particles.</summary>
        [Serializable]
        public class BodyMeshSurfaceFrame
        {
            public int frame;
            public int proxySamples;
            public int proxyPinnedSamples;
            public float proxyMaxDepthM;
            public string proxyDeepestCollider;
            public int bodySamples;
            public int bodyPinnedSamples;
            public int bodyFreeSamples;
            public float bodyMaxDepthM;
            public int bodyWorstSample;
            public bool bodyWorstPinned;
            public float bodyWorstWinding;
            public float capsuleIntersectionM;
            public string capsuleIntersectionPair;
            public string capsuleIntersections;
            public float minEffectiveGapM;
            public string minEffectiveGapPair;
            public int squeezedSamples;
            public int squeezedPinnedSamples;
            public int squeezedParticles;
            public int squeezedPinnedParticles;
            public int skinSamples;
            public int skinPinnedSamples;
            public int skinFreeSamples;
            public float skinMaxDepthM;
            public int skinWorstSample;
            public float skinWorstWinding;
            public int clothSamples;
            public int clothPinnedSamples;
            public int clothFreeSamples;
            public float clothMaxDepthM;
            public int clothWorstSample;
            public float clothWorstWinding;
            // Per-frame layer accounting: both = inside both layer votes, neither =
            // whole-mesh inside with neither layer vote above 0.5, layerOnly = exactly one
            // layer vote above 0.5 with the summed whole-mesh vote not above 0.5.
            // bodySamples = skinSamples + clothSamples - skinClothBothSamples +
            // skinClothNeitherSamples - layerOnlySamples.
            public int skinClothBothSamples;
            public int skinClothNeitherSamples;
            public int layerOnlySamples;
        }

        // Per-frame mesh-surface overlaps of the four arm-end capsules (left and right hand and
        // forearm): the frames in which any skirt-surface sample lies inside a hand or forearm
        // capsule, with the sample count and deepest depth per limb, so a sustained overlap (a
        // run of consecutive frames) is quantified apart from the clip totals. A frame entry is
        // recorded for every frame with at least one hand or forearm surface overlap. The
        // effective gap is the distance between an arm-end capsule axis and another body capsule
        // axis minus the two exclusion radii (capsule radius + contact offset + particle radius):
        // a negative gap means no cloth particle sphere fits between them. A squeezed sample is a
        // surface sample inside an arm-end capsule and another body capsule at the same time.
        public int meshSurfaceArmOverlapFrames;
        public int meshSurfaceArmOverlapFirstFrame;
        public int meshSurfaceArmOverlapLastFrame;
        public long meshSurfaceArmOverlapSamples;
        public long meshSurfaceArmSamplesDeeperThan1cm;
        public int meshSurfaceArmDeeperThan1cmFrames;
        public float meshSurfaceArmWorstDepthM;
        public int meshSurfaceArmWorstDepthFrame;
        public string meshSurfaceArmWorstDepthCollider;
        public int meshSurfaceArmLongestRunFrames;
        public int meshSurfaceArmLongestRunFirstFrame;
        public int meshSurfaceArmLongestRunLastFrame;
        public long meshSurfaceArmLongestRunSamples;
        public float meshSurfaceArmLongestRunMaxDepthM;
        public long meshSurfaceArmSqueezedSamples;
        public int meshSurfaceArmSqueezedFrames;
        public float meshSurfaceArmMinEffectiveGapM;
        public int meshSurfaceArmMinEffectiveGapFrame;
        public string meshSurfaceArmMinEffectiveGapPair;
        public string meshSurfaceArmByLimb;
        public MeshSurfaceArmFrame[] meshSurfaceArmFrames;
        public float clothMeshMaxEdgeStretchRatio;
        public int clothMeshMaxEdgeStretchFrame;
        public float clothMeshMaxDeformedEdgeM;
        public int clothMeshMaxDeformedEdgeFrame;
        public int clothMeshStretchEdgesOver15x;
        public int clothMeshStretchEdgesOver2x;

        // Joint, palm and pelvis proxies and the synchronisation proof.
        public int jointProxies;
        public int jointProxyColliders;
        public string jointProxySpans;
        public string jointProxyRadiiM;
        public long proxyCoverageVertices;
        public long proxyCoverageBefore;
        public long proxyCoverageAfter;
        public string proxyCoverageByBone;
        public int proxyAdjacentPairs;
        public string proxyAdjacentWorstGapM;
        public float proxyMaxAdjacentGapM;
        public int proxyMaxAdjacentGapFrame;
        public string proxyMaxAdjacentGapPair;
        public string syncOrder;
        public int syncFrames;
        public int syncChecks;
        public int syncMovedChecks;
        public int syncStaleReads;
        public float syncMaxColliderToBoneM;
        public int syncMaxColliderToBoneFrame;
        public float syncMaxPhysicsBoundsToBoneM;
        public int syncMaxPhysicsBoundsToBoneFrame;
        public float syncMaxObiWorldToBoneM;
        public int syncMaxObiWorldToBoneFrame;
        public float syncMaxObiAabbToBoneM;
        public int syncMaxObiAabbToBoneFrame;
        public float syncMaxMoveM;
        public int syncMaxMoveFrame;

        // Solver cost and fast-hand tunnelling check.
        public int solveFrames;
        public int solveSubsteps;
        public float solveTotalMs;
        public float solveMeanMsPerFrame;
        public float solveMinMsPerFrame;
        public int solveMinMsFrame;
        public float solveMaxMsPerFrame;
        public int solveMaxMsFrame;
        public float solveWarmupMs;
        public int solveWarmupSteps;
        public float solveWarmupMeanMsPerStep;
        public float armEndMaxFrameMoveM;
        public int armEndMaxFrameMoveFrame;
        public string armEndMaxFrameMoveCollider;
        public float armEndWorstSubstepMoveM;
        public float armEndSubstepOverParticleRadius;
        public float restEdgeMinM;
        public float restEdgeMedianM;
        public float armEndSubstepOverRestEdgeMin;
        public float armEndSubstepOverRestEdgeMedian;
        public float armEndMinClearanceM;
        public int armEndMinClearanceFrame;
        public string armEndMinClearanceCollider;
        public float armEndContactBandM;
        public int armEndContactFrames;
        public int armEndContactLongestRunFrames;
        public int armEndContactLongestRunFirstFrame;
        public int armEndContactLongestRunLastFrame;
        public int armSweepNearFrames;
        public long armSweepEdgeTests;
        public int armSweepCrossings;
        public int armSweepFirstCrossingFrame;
        public string armSweepFirstCrossingCollider;
        public SequenceCollisionProfileReport collisionProfile;
        public SequencePenetrationDiagnosticsReport penetrationDiagnostics;

        // Garment behaviour map: the mode and the applied per-constraint effective
        // value ranges over the particles/constraints, plus the region counts.
        public string behaviourMap;
        public string behaviourMapMethod;
        public int behaviourPinnedParticles;
        public int behaviourSoftPinParticles;
        public int behaviourLeashedParticles;
        public int behaviourRampParticles;
        public int behaviourFreeParticles;
        public float behaviourMeanWeight;
        public float behaviourSkinRadiusMinM;
        public float behaviourSkinRadiusMaxM;
        public float behaviourSkinComplianceMin;
        public float behaviourSkinComplianceMax;
        public float behaviourPinComplianceMin;
        public float behaviourPinComplianceMax;
        public float behaviourDistanceSlackMinM;
        public float behaviourDistanceSlackMaxM;
        public float behaviourBendComplianceMin;
        public float behaviourBendComplianceMax;
        public float behaviourBendMaxBendingMin;
        public float behaviourBendMaxBendingMax;

        // Region-limited sticking constraint: the region rule, the parameters and
        // the activation / release / hold counters.
        public string regionSticking;
        public string stickRegion;
        public float stickCompliance;
        public float stickReleaseM;
        public int stickMaxFrames;
        public int stickActivations;
        public int stickReleasesByError;
        public int stickReleasesByAge;
        public int stickReleasesByRegion;
        public int stickMaxActive;
        public int stickMaxHoldFrames;
        public float stickMeanHoldFrames;
        public int[] stickActiveByFrame;

        // Constraint diagnostics: per constraint group active ratio, error and
        // correction magnitude, and conflict with collision.
        public ConstraintDiagnosticsReport constraintDiagnostics;

        [Serializable]
        public class MeshSurfaceArmFrame
        {
            public int frame;
            public int samples;
            public int pinnedSamples;
            public int freeSamples;
            public float maxDepthM;
            public string deepestCollider;
            public int leftHandSamples;
            public float leftHandMaxDepthM;
            public int rightHandSamples;
            public float rightHandMaxDepthM;
            public int leftForearmSamples;
            public float leftForearmMaxDepthM;
            public int rightForearmSamples;
            public float rightForearmMaxDepthM;
            public int leftWristSamples;
            public float leftWristMaxDepthM;
            public int rightWristSamples;
            public float rightWristMaxDepthM;
            public int leftPalmSamples;
            public float leftPalmMaxDepthM;
            public int rightPalmSamples;
            public float rightPalmMaxDepthM;
            public int leftElbowSamples;
            public float leftElbowMaxDepthM;
            public int rightElbowSamples;
            public float rightElbowMaxDepthM;
            public int deepestSample;
            public bool deepestPinned;
            public float deepestVertexMinAxisM;
            public float deepestVertexMinClearanceM;
            public float deepestTriangleMaxEdgeM;
            public int squeezedSamples;
            public int squeezedPinnedSamples;
            public float minEffectiveGapM;
            public string minEffectiveGapPair;
        }
    }

    /// <summary>
    /// spatial and temporal diagnostics of the skin-layer penetration under the
    /// production collision configuration (the eleven capsules, no collision profile). Every
    /// skirt-surface sample whose skin-layer vote is above 0.5 is classified by the anatomical
    /// region of its nearest skin triangle, by its nearest existing capsule and coverage cause
    /// (outside all capsules = missing coverage; inside a capsule but still penetrated = solver /
    /// contact-resolution failure), and by the skinning evidence of that triangle. Written only
    /// when -vcPenetrationDiagnostics is on; the default run reports enabled false.
    /// </summary>
    [Serializable]
    public class SequencePenetrationDiagnosticsReport
    {
        public bool enabled;
        public string note;
        public string method;
        public string regionRule;
        public string coverageRule;
        public string skinningRule;
        public string percentileRule;
        public string regionOrder;
        public string sampleDataFile;
        public long sampleDataRows;
        public long skinInsideSamples;
        public long samplesClassified;
        public long samplesOutsideAllCapsules;
        public long samplesInsideCapsuleButPenetrated;
        public int framesWithSkinPenetration;
        public int firstFrame;
        public int lastFrame;
        public float maxDepthM;
        public int maxDepthFrame;
        public float p95DepthM;
        public int deeperThan1cm;
        public int deeperThan2cm;
        public int pinnedSamples;
        public int freeSamples;
        public int bothLayerSamples;
        public int neitherLayerSamples;
        public int layerOnlySamples;
        public int worstFrameByDepth;
        public int worstFrameByCount;
        public int worstFrameByCountSamples;
        public PenetrationRegionReport[] regions;
        public PenetrationCapsuleReport[] capsules;
        public PenetrationDiagnosticFrame[] frames;
        public PenetrationWorstSampleReport[] worstSamples;
    }

    /// <summary>One anatomical region's skin-penetration totals; all seven regions are always present, including the explicit other/unclassified bucket.</summary>
    [Serializable]
    public class PenetrationRegionReport
    {
        public string region;
        public int samples;
        public float shareOfSkinPenetration;
        public float maxDepthM;
        public float p95DepthM;
        public int deeperThan1cm;
        public int deeperThan2cm;
        public int pinnedSamples;
        public int freeSamples;
        public int outsideAllCapsules;
        public int insideCapsule;
        public float blendedShare;
        public float dominantWeightMean;
        public float dominantWeightBelowHalfShare;
        public float jointDistanceMedianM;
        public float jointDistanceWithin3cmShare;
    }

    /// <summary>One existing capsule's share of the skin-penetration samples whose nearest capsule it is.</summary>
    [Serializable]
    public class PenetrationCapsuleReport
    {
        public string capsule;
        public int samples;
        public int outsideSamples;
        public int insideSamples;
        public float maxDepthM;
        public float p95DepthM;
        public int deeperThan1cm;
        public float meanSignedDistanceToSurfaceM;
    }

    /// <summary>One frame's skin-penetration distribution by region and coverage cause.</summary>
    [Serializable]
    public class PenetrationDiagnosticFrame
    {
        public int frame;
        public int samples;
        public int pinnedSamples;
        public int freeSamples;
        public float maxDepthM;
        public float p95DepthM;
        public int deeperThan1cm;
        public int deeperThan2cm;
        public int outsideAllCapsules;
        public int insideCapsule;
        public int wholeSamples;
        public int bothLayers;
        public int neitherLayer;
        public int layerOnly;
        public int clothSamples;
        public int pelvisSamples;
        public float pelvisMaxDepthM;
        public float pelvisP95DepthM;
        public int abdomenSamples;
        public float abdomenMaxDepthM;
        public float abdomenP95DepthM;
        public int chestSamples;
        public float chestMaxDepthM;
        public float chestP95DepthM;
        public int upperLegSamples;
        public float upperLegsMaxDepthM;
        public float upperLegsP95DepthM;
        public int lowerLegSamples;
        public float lowerLegsMaxDepthM;
        public float lowerLegsP95DepthM;
        public int armSamples;
        public float armsMaxDepthM;
        public float armsP95DepthM;
        public int otherSamples;
        public float otherMaxDepthM;
        public float otherP95DepthM;
        public int worstSample;
        public string worstRegion;
        public string worstCapsule;
        public float worstCapsuleSignedDistanceM;
        public bool worstOutsideAllCapsules;
        public string worstJoint;
        public float worstJointDistanceM;
        public int worstInfluenceCount;
        public float worstDominantWeight;
    }

    /// <summary>One of the deepest skin-penetration samples of a clip.</summary>
    [Serializable]
    public class PenetrationWorstSampleReport
    {
        public int frame;
        public int sample;
        public bool pinned;
        public string region;
        public float depthM;
        public int skinTriangle;
        public string nearestCapsule;
        public float nearestCapsuleSignedDistanceM;
        public bool outsideAllCapsules;
        public int influenceCount;
        public float dominantWeight;
        public string nearestJoint;
        public float nearestJointDistanceM;
        public float x;
        public float y;
        public float z;
    }

    /// <summary>
    /// The character collision profile prototype numbers of one skirt-cloth run: the
    /// loaded profile, the selected primitives and their bone-local geometry, the rest-pose
    /// body-mesh coverage of the profile primitives, the cloth surface penetration into them,
    /// and their overlap with the eleven base capsules. Report-only: the default run without
    /// -vcCollisionProfile leaves every field at its disabled default.
    /// </summary>
    [Serializable]
    public class SequenceCollisionProfileReport
    {
        public bool enabled;
        public string note;
        public string source;
        public string schema;
        public string selection;
        public int primitivesLoaded;
        public int primitivesEnabled;
        public string primitiveGeometry;
        public long coverageVertices;
        public long coverageInsideRadius;
        public long coverageInsideEffective;
        public string coverageByPrimitive;
        public string coverageByRegion;
        public long clothSurfaceInsideSamples;
        public long clothSurfaceInsidePinnedSamples;
        public long clothSurfaceInsideFreeSamples;
        public long clothSurfaceInsideSamplesDeeperThan1cm;
        public float clothSurfaceWorstDepthM;
        public int clothSurfaceWorstDepthFrame;
        public string clothSurfaceWorstDepthPrimitive;
        public int clothSurfaceOverlapFrames;
        public string clothSurfaceOverlapsByPrimitive;
        public long clothSurfaceSqueezedSamples;
        public float minOverlapGapWithBaseM;
        public int minOverlapGapWithBaseFrame;
        public string minOverlapGapWithBasePair;
        public int overlapWithBaseFrames;
        public int syncChecks;
        public int syncStaleReads;
        public float syncMaxColliderToBoneM;
        public float syncMaxPhysicsBoundsToBoneM;
        public float syncMaxObiWorldToBoneM;
        public float syncMaxObiAabbToBoneM;
    }

    /// <summary>
    /// per constraint group diagnostics of one skirt-cloth run. For each group the
    /// active constraint ratio (constraint instances whose violation exceeds epsilonM), the
    /// active particle ratio (particle-frame samples with an active constraint), the maximum and
    /// mean constraint error in metres, the correction magnitude in metres (the per-particle
    /// position correction the frame's solver multiplier represents: |lambda| for the skin
    /// constraint, |lambda| x inverse mass for the mass-weighted groups pin, sticking, distance
    /// and bend) and the constraint conflict share (particle-frame samples with the group active
    /// on a particle whose sphere overlaps a body collider). Report-only measurement: the default
    /// run computes it without changing the simulation.
    /// </summary>
    [Serializable]
    public class ConstraintDiagnosticsReport
    {
        public string method;
        public float epsilonM;
        public int frames;
        public int particles;
        public ConstraintGroupDiagnostics skin;
        public ConstraintGroupDiagnostics pin;
        public ConstraintGroupDiagnostics distance;
        public ConstraintGroupDiagnostics bend;
        public ConstraintGroupDiagnostics sticking;
    }

    /// <summary>One constraint group's garment behaviour-map diagnostics; see <see cref="ConstraintDiagnosticsReport"/>.</summary>
    [Serializable]
    public class ConstraintGroupDiagnostics
    {
        public string group;
        public int lastFrameConstraints;
        public long constraintEvaluations;
        public long activeConstraintEvaluations;
        public float activeConstraintRatio;
        public long particleFrames;
        public long activeParticleFrames;
        public float activeParticleRatio;
        public float maxErrorM;
        public float meanErrorM;
        public long lambdaSamples;
        public float correctionMean;
        public float correctionMax;
        public long conflictParticleFrames;
        public float conflictRatio;
    }
}
