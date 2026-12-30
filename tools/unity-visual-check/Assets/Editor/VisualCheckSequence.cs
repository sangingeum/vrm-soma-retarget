using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UniVRM10;

namespace UnityVisualCheck.Editor
{
    /// <summary>
    /// Batch-mode entry point that renders every frame of a clip as a PNG sequence:
    ///
    ///   Unity -batchmode -projectPath tools/unity-visual-check \
    ///     -executeMethod UnityVisualCheck.Editor.Sequence.Run \
    ///     -vcData Assets/VisualCheckDataDemo -vcOut /tmp/demo-frames -vcShader standard
    ///
    /// For every <c>&lt;character&gt;.expected.json</c> in the data directory the harness loads the VRM
    /// fixture, applies <c>&lt;character&gt;.vrma</c> frame by frame onto the humanoid bones, snapshots the
    /// baked skinned meshes with the VRM's own materials (MToon / MToon10) or with the converted
    /// material set selected by <c>-vcShader</c> (see <see cref="ShaderVariants"/>; default
    /// <c>mtoon</c>, the VRM's own materials) and renders each frame
    /// through a camera that follows the character along the walk axis (along +Z by default, in
    /// X and Z with <c>-vcFollow xz</c>, or fixed with <c>-vcFollow fixed</c>) and, when a
    /// <c>-vcProps</c> spec is given, draws the clip's primitive props. Every solid object of the
    /// demo scene (the clip's prop boxes and the stage's floor box) is handed to the local Obi
    /// skirt cloth rig as a cloth obstacle, so the skirt collides with the chairs, the parkour
    /// course and the floor. <c>-vcDirection x,y,z</c>
    /// sets the camera offset direction from the look target (default (0.80, 0.10, 0.60)). The demo look is a key
    /// directional light with soft shadows, a cool fill, trilight ambient, a neutral grey backdrop
    /// and a studio floor with stripes whose pitch divides the clip's travel so the sequence loops
    /// seamlessly. Output is 1920 x 1080 by default, MSAA 4x, linear colour space. With
    /// -vcSpringBones on (the default) the VRM 1.0 spring-bone runtime is stepped a fixed 1/30 s
    /// per clip frame through SpringBoneSimulation; -vcSpringBones off keeps the rigid
    /// spring-bone joints of the earlier renders. -vcSpringGravity &lt;power&gt; overrides every
    /// spring joint's gravityPower before the spring buffers are built (default
    /// DefaultSpringGravityPower; 0 reproduces the gravity-free run). -vcSkirtCloth obi|off
    /// (default off) hands the skirt to the local Obi 7.2 skinned cloth rig that registers itself
    /// into SkirtCloth.Factory when OBI_PRESENT is defined (Assets/ObiSmoke/Editor/ObiSkirtClothRig.cs;
    /// no Obi in a clean checkout, where obi exits 2 with a message): the skirt spring joints are
    /// held at rest local rotation, the cloth is stepped at 1/30 s per clip frame with 4
    /// substeps, and the skirt vertices of the snapshot mesh are the cloth deformation instead of
    /// the skinned skirt. The sequence report carries the per-character skirtCloth numbers.
    /// </summary>
    public static class Sequence
    {
        public const int DefaultWidth = 1920;
        public const int DefaultHeight = 1080;
        public const float VerticalFov = 30f;
        public const float TargetHeight = 0.98f;
        public const float CameraDistance = 4.4f;
        public const float CameraDistanceFollow = 5.1f;
        public const float BorderMargin = 0.02f;
        public const float StripePitchTarget = 0.35f;

        // T-001289: penetration diagnostics state (set once from the options before the clips).
        private static bool PenetrationDiagnosticsOn;
        private static HashSet<int> DiagnosticFrames = new HashSet<int>();

        /// <summary>Deepest dip of the skinned mesh below the ground plane (y = 0) a rendered sequence frame may show, metres.</summary>
        public const float MeshPenetrationLimit = 0.02f;

        /// <summary>
        /// Default gravityPower applied to every spring joint (the fixtures ship 0, so their spring
        /// bones feel no gravity; -vcSpringGravity overrides it, 0 reproduces the gravity-free run).
        /// </summary>
        public const float DefaultSpringGravityPower = 0.3f;

        // Studio light intensities (the tuned look: the key light sits in the 0.9-1.0 band the
        // look list asks for, near-white and only slightly warm, so white cloth keeps its folds;
        // the fill is unchanged).
        public const float KeyLightIntensity = 0.95f;
        public const float FillLightIntensity = 0.35f;

        /// <summary>Key light colour: near-white, slightly warm.</summary>
        public static readonly Color KeyLightColor = new Color(1.0f, 0.97f, 0.92f, 1f);

        /// <summary>Direction from the camera target towards the camera (front-right three-quarter view).</summary>
        public static readonly Vector3 CameraDirection = new Vector3(0.80f, 0.10f, 0.60f).normalized;

        public static void Run()
        {
            try
            {
                var code = RunInner();
                EditorApplication.Exit(code);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Console.WriteLine("SEQUENCE FAILED: " + exception);
                EditorApplication.Exit(2);
            }
        }

        private static int RunInner()
        {
            var options = ParseOptions(Environment.GetCommandLineArgs());
            var projectPath = Path.GetDirectoryName(Application.dataPath);
            var repoRoot = Path.GetFullPath(Path.Combine(projectPath, "..", ".."));
            var dataDirectory = options.TryGetValue("-vcData", out var dataOption)
                ? Path.GetFullPath(dataOption)
                : Path.Combine(projectPath, "Assets", "VisualCheckDataDemo");
            var outputDirectory = options.TryGetValue("-vcOut", out var outOption)
                ? Path.GetFullPath(outOption)
                : Path.Combine(Path.GetTempPath(), "vrm-soma-retarget-demo-frames");
            var every = Math.Max(1, ParseInt(options, "-vcEvery", 1));
            var width = Math.Max(64, ParseInt(options, "-vcWidth", DefaultWidth));
            var height = Math.Max(64, ParseInt(options, "-vcHeight", DefaultHeight));
            var shadows = !options.TryGetValue("-vcShadows", out var shadowOption)
                || !string.Equals(shadowOption, "off", StringComparison.OrdinalIgnoreCase);
            var linear = !options.TryGetValue("-vcColorSpace", out var colorOption)
                || !string.Equals(colorOption, "gamma", StringComparison.OrdinalIgnoreCase);
            var only = options.TryGetValue("-vcCharacter", out var characterOption) ? characterOption : null;
            var stripes = !options.TryGetValue("-vcStripes", out var stripesOption)
                || !string.Equals(stripesOption, "off", StringComparison.OrdinalIgnoreCase);
            var springBones = true;
            if (options.TryGetValue("-vcSpringBones", out var springBonesOption))
            {
                if (string.Equals(springBonesOption, "off", StringComparison.OrdinalIgnoreCase))
                {
                    springBones = false;
                }
                else if (!string.Equals(springBonesOption, "on", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("unknown -vcSpringBones '" + springBonesOption + "'; expected on or off");
                    return 2;
                }
            }

            var springGravity = DefaultSpringGravityPower;
            if (options.TryGetValue("-vcSpringGravity", out var springGravityOption))
            {
                if (!float.TryParse(springGravityOption, NumberStyles.Float, CultureInfo.InvariantCulture, out springGravity)
                    || float.IsNaN(springGravity)
                    || float.IsInfinity(springGravity)
                    || springGravity < 0f)
                {
                    Console.WriteLine("invalid -vcSpringGravity '" + springGravityOption + "'; expected a power >= 0 (0 reproduces the gravity-free run)");
                    return 2;
                }
            }

            var skirtCloth = SkirtCloth.Off;
            if (options.TryGetValue("-vcSkirtCloth", out var skirtClothOption))
            {
                skirtCloth = skirtClothOption.Trim().ToLowerInvariant();
            }

            if (skirtCloth != SkirtCloth.Off && skirtCloth != SkirtCloth.Obi)
            {
                Console.WriteLine("unknown -vcSkirtCloth '" + skirtClothOption + "'; expected obi or off");
                return 2;
            }

            if (skirtCloth == SkirtCloth.Obi && SkirtCloth.Factory == null)
            {
                Console.WriteLine("-vcSkirtCloth obi is not available in this build: Obi is a local, non-distributed option (a licensed Obi 7.2 install under Assets/Obi and OBI_PRESENT defined in Assets/csc.rsp, see the README, \"Obi cloth (local, not distributed)\"). The committed code carries no Obi; use -vcSkirtCloth off.");
                return 2;
            }

            var skirtClothOn = skirtCloth == SkirtCloth.Obi;

            var contactPasses = Math.Max(1, ParseInt(options, "-vcClothContactPasses", 1));
            if (contactPasses > 4)
            {
                Console.WriteLine("invalid -vcClothContactPasses '" + options["-vcClothContactPasses"] + "'; expected 1..4");
                return 2;
            }

            SkirtCloth.ContactPasses = contactPasses;

            var selfCollisions = false;
            if (options.TryGetValue("-vcClothSelfCollisions", out var selfCollisionOption))
            {
                if (string.Equals(selfCollisionOption, "on", StringComparison.OrdinalIgnoreCase))
                {
                    selfCollisions = true;
                }
                else if (!string.Equals(selfCollisionOption, "off", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("unknown -vcClothSelfCollisions '" + selfCollisionOption + "'; expected on or off");
                    return 2;
                }
            }

            SkirtCloth.SelfCollisions = selfCollisions;

            var debugCloth = false;
            if (options.TryGetValue("-vcDebugCloth", out var debugClothOption))
            {
                if (string.Equals(debugClothOption, "on", StringComparison.OrdinalIgnoreCase))
                {
                    debugCloth = true;
                }
                else if (!string.Equals(debugClothOption, "off", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("unknown -vcDebugCloth '" + debugClothOption + "'; expected on or off");
                    return 2;
                }
            }

            if (debugCloth && !skirtClothOn)
            {
                Console.WriteLine("-vcDebugCloth on needs -vcSkirtCloth obi: the cloth debug overlay draws the skirt cloth rig's colliders, particles and penetration markers (see the README, \"Cloth debug visualisation\")");
                return 2;
            }

            SkirtCloth.DebugCloth = debugCloth;

            // T-001289 penetration diagnostics: -vcPenetrationDiagnostics on enables the rig's
            // skin-penetration spatial/temporal diagnostics (read-only), and -vcDiagnosticFrames
            // lists clip frames rendered in addition to the -vcEvery stride with a diagnostic
            // overlay image (penetration-<clip>-f<frame>.png).
            var penetrationDiagnostics = false;
            if (options.TryGetValue("-vcPenetrationDiagnostics", out var penetrationDiagnosticsOption))
            {
                if (string.Equals(penetrationDiagnosticsOption, "on", StringComparison.OrdinalIgnoreCase))
                {
                    penetrationDiagnostics = true;
                }
                else if (!string.Equals(penetrationDiagnosticsOption, "off", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("unknown -vcPenetrationDiagnostics '" + penetrationDiagnosticsOption + "'; expected on or off");
                    return 2;
                }
            }

            if (penetrationDiagnostics && !skirtClothOn)
            {
                Console.WriteLine("-vcPenetrationDiagnostics on needs -vcSkirtCloth obi: the diagnostics classify the skirt-cloth rig's skin-penetration samples");
                return 2;
            }

            SkirtCloth.PenetrationDiagnostics = penetrationDiagnostics;
            SkirtCloth.OutputDirectory = penetrationDiagnostics ? outputDirectory : string.Empty;
            PenetrationDiagnosticsOn = penetrationDiagnostics;
            DiagnosticFrames = new HashSet<int>();
            if (options.TryGetValue("-vcDiagnosticFrames", out var diagnosticFramesOption))
            {
                foreach (var token in diagnosticFramesOption.Split(','))
                {
                    var trimmed = token.Trim();
                    if (trimmed.Length == 0)
                    {
                        continue;
                    }

                    if (!int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var diagnosticFrame) || diagnosticFrame < 0)
                    {
                        Console.WriteLine("invalid -vcDiagnosticFrames '" + diagnosticFramesOption + "'; expected comma-separated frame indices >= 0");
                        return 2;
                    }

                    DiagnosticFrames.Add(diagnosticFrame);
                }
            }

            // Collision-coverage sweep options (T-001283): the hips capsule radius, the pelvis
            // proxy and the torso capsule. Each defaults to the rig's compiled-in value; the
            // options exist to sweep the coverage matrix without recompiling.
            SkirtCloth.HipsRadiusOverride = 0f;
            if (options.TryGetValue("-vcHipsRadius", out var hipsRadiusOption))
            {
                if (!float.TryParse(hipsRadiusOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var hipsRadius)
                    || float.IsNaN(hipsRadius)
                    || float.IsInfinity(hipsRadius)
                    || hipsRadius <= 0f)
                {
                    Console.WriteLine("invalid -vcHipsRadius '" + hipsRadiusOption + "'; expected a radius > 0 m");
                    return 2;
                }

                SkirtCloth.HipsRadiusOverride = hipsRadius;
            }

            // T-001290 capsule-refinement sweeps: the lower-leg capsule radius and the hand
            // capsule extension. Both default to the rig's compiled-in value (0.050 m and 0 m =
            // the current hand capsule end).
            SkirtCloth.LowerLegRadiusOverride = 0f;
            if (options.TryGetValue("-vcLowerLegRadius", out var lowerLegRadiusOption))
            {
                if (!float.TryParse(lowerLegRadiusOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var lowerLegRadius)
                    || float.IsNaN(lowerLegRadius)
                    || float.IsInfinity(lowerLegRadius)
                    || lowerLegRadius <= 0f)
                {
                    Console.WriteLine("invalid -vcLowerLegRadius '" + lowerLegRadiusOption + "'; expected a radius > 0 m");
                    return 2;
                }

                SkirtCloth.LowerLegRadiusOverride = lowerLegRadius;
            }

            SkirtCloth.HandCapsuleExtensionM = 0f;
            if (options.TryGetValue("-vcHandCapsuleExtension", out var handExtensionOption))
            {
                if (!float.TryParse(handExtensionOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var handExtension)
                    || float.IsNaN(handExtension)
                    || float.IsInfinity(handExtension)
                    || handExtension < 0f)
                {
                    Console.WriteLine("invalid -vcHandCapsuleExtension '" + handExtensionOption + "'; expected an extension >= 0 m");
                    return 2;
                }

                SkirtCloth.HandCapsuleExtensionM = handExtension;
            }

            SkirtCloth.PelvisProxyRadius = float.NaN;
            if (options.TryGetValue("-vcPelvisProxy", out var pelvisProxyOption))
            {
                var trimmedPelvis = pelvisProxyOption.Trim().ToLowerInvariant();
                if (trimmedPelvis == "default")
                {
                    SkirtCloth.PelvisProxyRadius = float.NaN;
                }
                else if (trimmedPelvis == "off")
                {
                    SkirtCloth.PelvisProxyRadius = 0f;
                }
                else if (trimmedPelvis == "p95")
                {
                    SkirtCloth.PelvisProxyRadius = -1f;
                }
                else if (float.TryParse(trimmedPelvis, NumberStyles.Float, CultureInfo.InvariantCulture, out var pelvisRadius)
                    && !float.IsNaN(pelvisRadius)
                    && !float.IsInfinity(pelvisRadius)
                    && pelvisRadius > 0f)
                {
                    SkirtCloth.PelvisProxyRadius = pelvisRadius;
                }
                else
                {
                    Console.WriteLine("invalid -vcPelvisProxy '" + pelvisProxyOption + "'; expected default, off, p95 or a radius > 0 m");
                    return 2;
                }
            }

            SkirtCloth.TorsoProxyRadius = float.NaN;
            if (options.TryGetValue("-vcTorsoProxy", out var torsoProxyOption))
            {
                var trimmedTorso = torsoProxyOption.Trim().ToLowerInvariant();
                if (trimmedTorso == "default")
                {
                    SkirtCloth.TorsoProxyRadius = float.NaN;
                }
                else if (trimmedTorso == "off")
                {
                    SkirtCloth.TorsoProxyRadius = 0f;
                }
                else if (float.TryParse(trimmedTorso, NumberStyles.Float, CultureInfo.InvariantCulture, out var torsoRadius)
                    && !float.IsNaN(torsoRadius)
                    && !float.IsInfinity(torsoRadius)
                    && torsoRadius > 0f)
                {
                    SkirtCloth.TorsoProxyRadius = torsoRadius;
                }
                else
                {
                    Console.WriteLine("invalid -vcTorsoProxy '" + torsoProxyOption + "'; expected default, off or a radius > 0 m");
                    return 2;
                }
            }

            // Waistband pin sweep options (T-001284): the pin compliance and the pinned
            // particles' collision filter. Both default to the rig's compiled-in values.
            SkirtCloth.WaistbandPinComplianceOverride = float.NaN;
            if (options.TryGetValue("-vcWaistbandPinCompliance", out var pinComplianceOption))
            {
                if (!float.TryParse(pinComplianceOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var pinCompliance)
                    || float.IsNaN(pinCompliance)
                    || float.IsInfinity(pinCompliance)
                    || pinCompliance < 0f)
                {
                    Console.WriteLine("invalid -vcWaistbandPinCompliance '" + pinComplianceOption + "'; expected a compliance >= 0");
                    return 2;
                }

                SkirtCloth.WaistbandPinComplianceOverride = pinCompliance;
            }

            SkirtCloth.PinCollisionFilterMode = PinCollisionFilter.Off;
            if (options.TryGetValue("-vcPinCollisionFilter", out var pinFilterOption))
            {
                var trimmedPinFilter = pinFilterOption.Trim().ToLowerInvariant();
                if (trimmedPinFilter == "off")
                {
                    SkirtCloth.PinCollisionFilterMode = PinCollisionFilter.Off;
                }
                else if (trimmedPinFilter == "hips")
                {
                    SkirtCloth.PinCollisionFilterMode = PinCollisionFilter.Hips;
                }
                else if (trimmedPinFilter == "hips-thighs")
                {
                    SkirtCloth.PinCollisionFilterMode = PinCollisionFilter.HipsThighs;
                }
                else if (trimmedPinFilter == "all")
                {
                    SkirtCloth.PinCollisionFilterMode = PinCollisionFilter.All;
                }
                else
                {
                    Console.WriteLine("unknown -vcPinCollisionFilter '" + pinFilterOption + "'; expected off, hips, hips-thighs or all");
                    return 2;
                }
            }

            // Surface-collision sweep options (T-001285): the ObiActor surface-collision switch
            // and the solver's surface-collision iterations / tolerance. Defaults are the
            // compiled-in values (off, 8, 0.005 m = Obi's defaults).
            var surfaceCollisions = false;
            if (options.TryGetValue("-vcClothSurfaceCollisions", out var surfaceCollisionOption))
            {
                if (string.Equals(surfaceCollisionOption, "on", StringComparison.OrdinalIgnoreCase))
                {
                    surfaceCollisions = true;
                }
                else if (!string.Equals(surfaceCollisionOption, "off", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("unknown -vcClothSurfaceCollisions '" + surfaceCollisionOption + "'; expected on or off");
                    return 2;
                }
            }

            SkirtCloth.SurfaceCollisions = surfaceCollisions;

            SkirtCloth.SurfaceCollisionIterations = 8;
            if (options.TryGetValue("-vcClothSurfaceIterations", out var surfaceIterationsOption))
            {
                if (!int.TryParse(surfaceIterationsOption, NumberStyles.Integer, CultureInfo.InvariantCulture, out var surfaceIterations)
                    || surfaceIterations < 1
                    || surfaceIterations > 32)
                {
                    Console.WriteLine("invalid -vcClothSurfaceIterations '" + surfaceIterationsOption + "'; expected 1..32");
                    return 2;
                }

                SkirtCloth.SurfaceCollisionIterations = surfaceIterations;
            }

            SkirtCloth.SurfaceCollisionTolerance = 0.005f;
            if (options.TryGetValue("-vcClothSurfaceTolerance", out var surfaceToleranceOption))
            {
                if (!float.TryParse(surfaceToleranceOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var surfaceTolerance)
                    || float.IsNaN(surfaceTolerance)
                    || float.IsInfinity(surfaceTolerance)
                    || surfaceTolerance <= 0f)
                {
                    Console.WriteLine("invalid -vcClothSurfaceTolerance '" + surfaceToleranceOption + "'; expected a tolerance > 0 m");
                    return 2;
                }

                SkirtCloth.SurfaceCollisionTolerance = surfaceTolerance;
            }

            // Depenetration and collision-margin sweep options (T-001286): the solver's max
            // depenetration speed and collision margin. Defaults are the compiled-in values
            // (10 m/s and 0.02 m = Obi's defaults).
            SkirtCloth.MaxDepenetration = 10f;
            if (options.TryGetValue("-vcMaxDepenetration", out var maxDepenetrationOption))
            {
                if (!float.TryParse(maxDepenetrationOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var maxDepenetration)
                    || float.IsNaN(maxDepenetration)
                    || float.IsInfinity(maxDepenetration)
                    || maxDepenetration <= 0f)
                {
                    Console.WriteLine("invalid -vcMaxDepenetration '" + maxDepenetrationOption + "'; expected a speed > 0 m/s");
                    return 2;
                }

                SkirtCloth.MaxDepenetration = maxDepenetration;
            }

            SkirtCloth.CollisionMargin = 0.02f;
            if (options.TryGetValue("-vcCollisionMargin", out var collisionMarginOption))
            {
                if (!float.TryParse(collisionMarginOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var collisionMargin)
                    || float.IsNaN(collisionMargin)
                    || float.IsInfinity(collisionMargin)
                    || collisionMargin <= 0f)
                {
                    Console.WriteLine("invalid -vcCollisionMargin '" + collisionMarginOption + "'; expected a margin > 0 m");
                    return 2;
                }

                SkirtCloth.CollisionMargin = collisionMargin;
            }

            // Skirt hem fold after an obstacle (T-001325): leave a named obstacle out of the
            // cloth colliders (-vcClothSkipObstacles), and the scheduled skin-radius restore
            // window (-vcSkinRadiusRestoreStart / -vcSkinRadiusRestoreFrames /
            // -vcSkinRadiusRestoreMin). All three default to the unchanged production rig.
            SkirtCloth.ObstacleSkipNames = string.Empty;
            if (options.TryGetValue("-vcClothSkipObstacles", out var clothSkipOption))
            {
                var trimmedSkip = clothSkipOption.Trim();
                if (trimmedSkip.Length == 0)
                {
                    Console.WriteLine("invalid -vcClothSkipObstacles '" + clothSkipOption + "'; expected one or more comma-separated obstacle names");
                    return 2;
                }

                SkirtCloth.ObstacleSkipNames = trimmedSkip;
            }

            SkirtCloth.SkinRadiusRestoreStart = -1;
            SkirtCloth.SkinRadiusRestoreFrames = 0;
            SkirtCloth.SkinRadiusRestoreMinM = 0.08f;
            if (options.TryGetValue("-vcSkinRadiusRestoreFrames", out var skinRestoreFramesOption))
            {
                if (!int.TryParse(skinRestoreFramesOption, NumberStyles.Integer, CultureInfo.InvariantCulture, out var skinRestoreFrames)
                    || skinRestoreFrames < 0
                    || skinRestoreFrames > 120)
                {
                    Console.WriteLine("invalid -vcSkinRadiusRestoreFrames '" + skinRestoreFramesOption + "'; expected 0..120 (0 = off)");
                    return 2;
                }

                SkirtCloth.SkinRadiusRestoreFrames = skinRestoreFrames;
            }

            if (options.TryGetValue("-vcSkinRadiusRestoreStart", out var skinRestoreStartOption))
            {
                if (!int.TryParse(skinRestoreStartOption, NumberStyles.Integer, CultureInfo.InvariantCulture, out var skinRestoreStart)
                    || skinRestoreStart < 0)
                {
                    Console.WriteLine("invalid -vcSkinRadiusRestoreStart '" + skinRestoreStartOption + "'; expected a frame index >= 0");
                    return 2;
                }

                SkirtCloth.SkinRadiusRestoreStart = skinRestoreStart;
            }

            if (options.TryGetValue("-vcSkinRadiusRestoreMin", out var skinRestoreMinOption))
            {
                if (!float.TryParse(skinRestoreMinOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var skinRestoreMin)
                    || float.IsNaN(skinRestoreMin)
                    || float.IsInfinity(skinRestoreMin)
                    || skinRestoreMin <= 0f
                    || skinRestoreMin > 0.5f)
                {
                    Console.WriteLine("invalid -vcSkinRadiusRestoreMin '" + skinRestoreMinOption + "'; expected 0 < min <= 0.5 m");
                    return 2;
                }

                SkirtCloth.SkinRadiusRestoreMinM = skinRestoreMin;
            }

            if (SkirtCloth.SkinRadiusRestoreFrames > 0 && SkirtCloth.SkinRadiusRestoreStart < 0)
            {
                Console.WriteLine("-vcSkinRadiusRestoreFrames needs -vcSkinRadiusRestoreStart: the first clip frame of the skin-radius restore window");
                return 2;
            }

            // Skin-constraint sweep options (T-001331): compliance and radius. Both default to
            // the rig's compiled-in values (0.05, 0.50 m), so the production rig is unchanged.
            SkirtCloth.SkinComplianceOverride = float.NaN;
            if (options.TryGetValue("-vcSkinCompliance", out var skinComplianceOption))
            {
                if (!float.TryParse(skinComplianceOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var skinCompliance)
                    || float.IsNaN(skinCompliance)
                    || float.IsInfinity(skinCompliance)
                    || skinCompliance < 0f)
                {
                    Console.WriteLine("invalid -vcSkinCompliance '" + skinComplianceOption + "'; expected a compliance >= 0");
                    return 2;
                }

                SkirtCloth.SkinComplianceOverride = skinCompliance;
            }

            SkirtCloth.SkinRadiusOverride = 0f;
            if (options.TryGetValue("-vcSkinRadius", out var skinRadiusOption))
            {
                if (!float.TryParse(skinRadiusOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var skinRadius)
                    || float.IsNaN(skinRadius)
                    || float.IsInfinity(skinRadius)
                    || skinRadius <= 0f
                    || skinRadius > 0.5f)
                {
                    Console.WriteLine("invalid -vcSkinRadius '" + skinRadiusOption + "'; expected 0 < radius <= 0.5 m");
                    return 2;
                }

                SkirtCloth.SkinRadiusOverride = skinRadius;
            }

            // Cloth and body friction options (T-001332): the local rig assigns no collision
            // material, so both sides of every contact combine to Obi's zero-friction default
            // struct. -vcClothFriction puts a friction material on the cloth (it then applies to
            // the body contacts and the floor contacts alike), -vcBodyFriction puts it on the
            // body capsules only (cloth-body contacts, the cloth and the floor stay frictionless),
            // and the static / dynamic pair and the adhesion can be set apart. All default off.
            SkirtCloth.ClothFrictionOverride = float.NaN;
            SkirtCloth.ClothStaticFrictionOverride = float.NaN;
            SkirtCloth.ClothDynamicFrictionOverride = float.NaN;
            SkirtCloth.ClothStickiness = 0f;
            SkirtCloth.ClothStickDistance = 0f;
            SkirtCloth.BodyFrictionOverride = float.NaN;
            if (options.TryGetValue("-vcClothFriction", out var clothFrictionOption))
            {
                if (!float.TryParse(clothFrictionOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var clothFriction)
                    || float.IsNaN(clothFriction)
                    || float.IsInfinity(clothFriction)
                    || clothFriction < 0f
                    || clothFriction > 2f)
                {
                    Console.WriteLine("invalid -vcClothFriction '" + clothFrictionOption + "'; expected 0..2");
                    return 2;
                }

                SkirtCloth.ClothFrictionOverride = clothFriction;
            }

            if (options.TryGetValue("-vcClothStaticFriction", out var clothStaticFrictionOption))
            {
                if (!float.TryParse(clothStaticFrictionOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var clothStaticFriction)
                    || float.IsNaN(clothStaticFriction)
                    || float.IsInfinity(clothStaticFriction)
                    || clothStaticFriction < 0f
                    || clothStaticFriction > 2f)
                {
                    Console.WriteLine("invalid -vcClothStaticFriction '" + clothStaticFrictionOption + "'; expected 0..2");
                    return 2;
                }

                SkirtCloth.ClothStaticFrictionOverride = clothStaticFriction;
            }

            if (options.TryGetValue("-vcClothDynamicFriction", out var clothDynamicFrictionOption))
            {
                if (!float.TryParse(clothDynamicFrictionOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var clothDynamicFriction)
                    || float.IsNaN(clothDynamicFriction)
                    || float.IsInfinity(clothDynamicFriction)
                    || clothDynamicFriction < 0f
                    || clothDynamicFriction > 2f)
                {
                    Console.WriteLine("invalid -vcClothDynamicFriction '" + clothDynamicFrictionOption + "'; expected 0..2");
                    return 2;
                }

                SkirtCloth.ClothDynamicFrictionOverride = clothDynamicFriction;
            }

            if (options.TryGetValue("-vcClothStickiness", out var clothStickinessOption))
            {
                if (!float.TryParse(clothStickinessOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var clothStickiness)
                    || float.IsNaN(clothStickiness)
                    || float.IsInfinity(clothStickiness)
                    || clothStickiness < 0f
                    || clothStickiness > 1f)
                {
                    Console.WriteLine("invalid -vcClothStickiness '" + clothStickinessOption + "'; expected 0..1");
                    return 2;
                }

                SkirtCloth.ClothStickiness = clothStickiness;
            }

            if (options.TryGetValue("-vcClothStickDistance", out var clothStickDistanceOption))
            {
                if (!float.TryParse(clothStickDistanceOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var clothStickDistance)
                    || float.IsNaN(clothStickDistance)
                    || float.IsInfinity(clothStickDistance)
                    || clothStickDistance < 0f
                    || clothStickDistance > 0.1f)
                {
                    Console.WriteLine("invalid -vcClothStickDistance '" + clothStickDistanceOption + "'; expected 0..0.1 m");
                    return 2;
                }

                SkirtCloth.ClothStickDistance = clothStickDistance;
            }

            if (options.TryGetValue("-vcBodyFriction", out var bodyFrictionOption))
            {
                if (!float.TryParse(bodyFrictionOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var bodyFriction)
                    || float.IsNaN(bodyFriction)
                    || float.IsInfinity(bodyFriction)
                    || bodyFriction < 0f
                    || bodyFriction > 2f)
                {
                    Console.WriteLine("invalid -vcBodyFriction '" + bodyFrictionOption + "'; expected 0..2");
                    return 2;
                }

                SkirtCloth.BodyFrictionOverride = bodyFriction;
            }

            // Garment behaviour map (T-001333, experiment A): off|ramp|step, default off. The map
            // classifies particles by rest height into pinned (waistband), leashed (hip / upper
            // thigh) and free (lower skirt / hem) regions and applies a per-particle,
            // constraint-specific weight (ramp = continuous boundary, step = hard boundary).
            SkirtCloth.BehaviourMapMode = "off";
            if (options.TryGetValue("-vcBehaviourMap", out var behaviourMapOption))
            {
                var behaviourMapMode = behaviourMapOption.Trim().ToLowerInvariant();
                if (behaviourMapMode != "off" && behaviourMapMode != "ramp" && behaviourMapMode != "step")
                {
                    Console.WriteLine("invalid -vcBehaviourMap '" + behaviourMapOption + "'; expected off, ramp or step");
                    return 2;
                }

                if (behaviourMapMode != "off" && !skirtClothOn)
                {
                    Console.WriteLine("-vcBehaviourMap " + behaviourMapMode + " needs -vcSkirtCloth obi: the behaviour map is applied by the local Obi skirt rig");
                    return 2;
                }

                SkirtCloth.BehaviourMapMode = behaviourMapMode;
            }

            // Region-limited sticking constraint (T-001333, experiment C): off by default.
            SkirtCloth.RegionSticking = false;
            if (options.TryGetValue("-vcRegionSticking", out var regionStickingOption))
            {
                var parsedRegionSticking = ParseOnOff(regionStickingOption);
                if (parsedRegionSticking == null)
                {
                    Console.WriteLine("invalid -vcRegionSticking '" + regionStickingOption + "'; expected on or off");
                    return 2;
                }

                var regionSticking = parsedRegionSticking.Value;
                if (regionSticking && !skirtClothOn)
                {
                    Console.WriteLine("-vcRegionSticking on needs -vcSkirtCloth obi: the sticking constraint is applied by the local Obi skirt rig");
                    return 2;
                }

                SkirtCloth.RegionSticking = regionSticking;
            }

            SkirtCloth.StickCompliance = 0.001f;
            if (options.TryGetValue("-vcStickCompliance", out var stickComplianceOption))
            {
                if (!float.TryParse(stickComplianceOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var stickCompliance)
                    || float.IsNaN(stickCompliance)
                    || float.IsInfinity(stickCompliance)
                    || stickCompliance < 0f
                    || stickCompliance > 1f)
                {
                    Console.WriteLine("invalid -vcStickCompliance '" + stickComplianceOption + "'; expected 0..1");
                    return 2;
                }

                SkirtCloth.StickCompliance = stickCompliance;
            }

            SkirtCloth.StickReleaseM = 0.05f;
            if (options.TryGetValue("-vcStickRelease", out var stickReleaseOption))
            {
                if (!float.TryParse(stickReleaseOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var stickRelease)
                    || float.IsNaN(stickRelease)
                    || float.IsInfinity(stickRelease)
                    || stickRelease < 0.001f
                    || stickRelease > 0.5f)
                {
                    Console.WriteLine("invalid -vcStickRelease '" + stickReleaseOption + "'; expected 0.001..0.5 m");
                    return 2;
                }

                SkirtCloth.StickReleaseM = stickRelease;
            }

            SkirtCloth.StickMaxFrames = 0;
            if (options.TryGetValue("-vcStickMaxFrames", out var stickMaxFramesOption))
            {
                if (!int.TryParse(stickMaxFramesOption, NumberStyles.Integer, CultureInfo.InvariantCulture, out var stickMaxFrames)
                    || stickMaxFrames < 0
                    || stickMaxFrames > 1000)
                {
                    Console.WriteLine("invalid -vcStickMaxFrames '" + stickMaxFramesOption + "'; expected 0..1000 (0 = no age limit)");
                    return 2;
                }

                SkirtCloth.StickMaxFrames = stickMaxFrames;
            }

            // Obstacle (floor and prop) collision-material friction override (T-001333,
            // experiment B): separates cloth-floor contacts from cloth-body contacts.
            SkirtCloth.ObstacleFrictionOverride = float.NaN;
            if (options.TryGetValue("-vcObstacleFriction", out var obstacleFrictionOption))
            {
                if (!float.TryParse(obstacleFrictionOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var obstacleFriction)
                    || float.IsNaN(obstacleFriction)
                    || float.IsInfinity(obstacleFriction)
                    || obstacleFriction < 0f
                    || obstacleFriction > 2f)
                {
                    Console.WriteLine("invalid -vcObstacleFriction '" + obstacleFrictionOption + "'; expected 0..2");
                    return 2;
                }

                SkirtCloth.ObstacleFrictionOverride = obstacleFriction;
            }

            // (-vcMaxCompression) and the tether scale (-vcTetherScale, positive enables the
            // tethers). Both default to the compiled-in production values.
            SkirtCloth.MaxCompressionOverride = float.NaN;
            if (options.TryGetValue("-vcMaxCompression", out var maxCompressionOption))
            {
                if (!float.TryParse(maxCompressionOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var maxCompression)
                    || float.IsNaN(maxCompression)
                    || float.IsInfinity(maxCompression)
                    || maxCompression < 0f
                    || maxCompression > 1f)
                {
                    Console.WriteLine("invalid -vcMaxCompression '" + maxCompressionOption + "'; expected 0..1");
                    return 2;
                }

                SkirtCloth.MaxCompressionOverride = maxCompression;
            }

            SkirtCloth.TetherScale = 0f;
            if (options.TryGetValue("-vcTetherScale", out var tetherScaleOption))
            {
                if (!float.TryParse(tetherScaleOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var tetherScale)
                    || float.IsNaN(tetherScale)
                    || float.IsInfinity(tetherScale)
                    || tetherScale < 0f
                    || (tetherScale > 0f && tetherScale < 0.1f)
                    || tetherScale > 2f)
                {
                    Console.WriteLine("invalid -vcTetherScale '" + tetherScaleOption + "'; expected 0 (off) or 0.1..2");
                    return 2;
                }

                SkirtCloth.TetherScale = tetherScale;
            }

            SkirtCloth.MaxBendingOverride = float.NaN;
            if (options.TryGetValue("-vcMaxBending", out var maxBendingOption))
            {
                if (!float.TryParse(maxBendingOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var maxBending)
                    || !float.IsFinite(maxBending) || maxBending < 0f || maxBending > 0.5f)
                {
                    Console.WriteLine("invalid -vcMaxBending '" + maxBendingOption + "'; expected 0..0.5 m");
                    return 2;
                }

                SkirtCloth.MaxBendingOverride = maxBending;
            }

            SkirtCloth.BendComplianceOverride = float.NaN;
            if (options.TryGetValue("-vcBendCompliance", out var bendComplianceOption))
            {
                if (!float.TryParse(bendComplianceOption, NumberStyles.Float, CultureInfo.InvariantCulture, out var bendCompliance)
                    || !float.IsFinite(bendCompliance) || bendCompliance < 0f || bendCompliance > 1f)
                {
                    Console.WriteLine("invalid -vcBendCompliance '" + bendComplianceOption + "'; expected 0..1");
                    return 2;
                }

                SkirtCloth.BendComplianceOverride = bendCompliance;
            }

            SkirtCloth.BehaviourLeashRadiusOverride = float.NaN;
            if (options.TryGetValue("-vcBehaviourLeashRadius", out var bRadiusOpt))
            {
                if (!float.TryParse(bRadiusOpt, NumberStyles.Float, CultureInfo.InvariantCulture, out var bRadius)
                    || !float.IsFinite(bRadius) || bRadius < 0.01f || bRadius > 1f)
                {
                    Console.WriteLine("invalid -vcBehaviourLeashRadius '" + bRadiusOpt + "'; expected 0.01..1 m");
                    return 2;
                }

                SkirtCloth.BehaviourLeashRadiusOverride = bRadius;
            }

            SkirtCloth.BehaviourLeashComplianceOverride = float.NaN;
            if (options.TryGetValue("-vcBehaviourLeashCompliance", out var bCompOpt))
            {
                if (!float.TryParse(bCompOpt, NumberStyles.Float, CultureInfo.InvariantCulture, out var bComp)
                    || !float.IsFinite(bComp) || bComp < 0f || bComp > 1f)
                {
                    Console.WriteLine("invalid -vcBehaviourLeashCompliance '" + bCompOpt + "'; expected 0..1");
                    return 2;
                }

                SkirtCloth.BehaviourLeashComplianceOverride = bComp;
            }

            SkirtCloth.BehaviourLeashBottomOverride = float.NaN;
            if (options.TryGetValue("-vcBehaviourLeashBottom", out var bBotOpt))
            {
                if (!float.TryParse(bBotOpt, NumberStyles.Float, CultureInfo.InvariantCulture, out var bBot)
                    || !float.IsFinite(bBot) || bBot < 0f || bBot > 0.99f)
                {
                    Console.WriteLine("invalid -vcBehaviourLeashBottom '" + bBotOpt + "'; expected 0..0.99");
                    return 2;
                }

                SkirtCloth.BehaviourLeashBottomOverride = bBot;
            }

            SkirtCloth.BehaviourLeashTopOverride = float.NaN;
            if (options.TryGetValue("-vcBehaviourLeashTop", out var bTopOpt))
            {
                if (!float.TryParse(bTopOpt, NumberStyles.Float, CultureInfo.InvariantCulture, out var bTop)
                    || !float.IsFinite(bTop) || bTop <= 0f || bTop > 1f)
                {
                    Console.WriteLine("invalid -vcBehaviourLeashTop '" + bTopOpt + "'; expected (0..1]");
                    return 2;
                }

                SkirtCloth.BehaviourLeashTopOverride = bTop;
            }

            var checkBottom = float.IsNaN(SkirtCloth.BehaviourLeashBottomOverride) ? 0.42f : SkirtCloth.BehaviourLeashBottomOverride;
            var checkTop = float.IsNaN(SkirtCloth.BehaviourLeashTopOverride) ? 0.62f : SkirtCloth.BehaviourLeashTopOverride;
            if (!(checkBottom < checkTop))
            {
                Console.WriteLine("invalid behaviour ramp band: bottom (" + checkBottom + ") must be less than top (" + checkTop + ")");
                return 2;
            }

            SkirtCloth.BehaviourPinBottomOverride = float.NaN;
            if (options.TryGetValue("-vcBehaviourPinBottom", out var bPinOpt))
            {
                if (!float.TryParse(bPinOpt, NumberStyles.Float, CultureInfo.InvariantCulture, out var bPin)
                    || !float.IsFinite(bPin) || bPin < 0f || bPin > 1.1f)
                {
                    Console.WriteLine("invalid -vcBehaviourPinBottom '" + bPinOpt + "'; expected 0..1.1 (>= 1 disables soft pins)");
                    return 2;
                }

                SkirtCloth.BehaviourPinBottomOverride = bPin;
            }

            SkirtCloth.BehaviourDistanceMinSlackOverride = float.NaN;
            if (options.TryGetValue("-vcBehaviourDistanceMinSlack", out var bSlackOpt))
            {
                if (!float.TryParse(bSlackOpt, NumberStyles.Float, CultureInfo.InvariantCulture, out var bSlack)
                    || !float.IsFinite(bSlack) || bSlack < 0f || bSlack > 1f)
                {
                    Console.WriteLine("invalid -vcBehaviourDistanceMinSlack '" + bSlackOpt + "'; expected 0..1");
                    return 2;
                }

                SkirtCloth.BehaviourDistanceMinSlackOverride = bSlack;
            }

            SkirtCloth.BehaviourMaxBendingOverride = float.NaN;
            if (options.TryGetValue("-vcBehaviourMaxBending", out var bMaxBendOpt))
            {
                if (!float.TryParse(bMaxBendOpt, NumberStyles.Float, CultureInfo.InvariantCulture, out var bMaxBend)
                    || !float.IsFinite(bMaxBend) || bMaxBend < 0f || bMaxBend > 0.5f)
                {
                    Console.WriteLine("invalid -vcBehaviourMaxBending '" + bMaxBendOpt + "'; expected 0..0.5 m");
                    return 2;
                }

                SkirtCloth.BehaviourMaxBendingOverride = bMaxBend;
            }

            SkirtCloth.BehaviourBendComplianceOverride = float.NaN;
            if (options.TryGetValue("-vcBehaviourBendCompliance", out var bBendCompOpt))
            {
                if (!float.TryParse(bBendCompOpt, NumberStyles.Float, CultureInfo.InvariantCulture, out var bBendComp)
                    || !float.IsFinite(bBendComp) || bBendComp < 0f || bBendComp > 1f)
                {
                    Console.WriteLine("invalid -vcBehaviourBendCompliance '" + bBendCompOpt + "'; expected 0..1");
                    return 2;
                }

                SkirtCloth.BehaviourBendComplianceOverride = bBendComp;
            }


            // Character collision profile prototype options (T-001287): a character-specific
            // bone-local primitive profile loaded into the local Obi rig on top of its eleven
            // base capsules. Default off: the production collider configuration is unchanged.
            SkirtCloth.CollisionProfilePath = string.Empty;
            SkirtCloth.CollisionProfileSelection = string.Empty;
            if (options.TryGetValue("-vcCollisionProfile", out var collisionProfileOption))
            {
                var trimmedProfile = collisionProfileOption.Trim();
                if (!string.Equals(trimmedProfile, "off", StringComparison.OrdinalIgnoreCase))
                {
                    var profilePath = Path.IsPathRooted(trimmedProfile) ? Path.GetFullPath(trimmedProfile) : Path.GetFullPath(Path.Combine(repoRoot, trimmedProfile));
                    var loadedProfile = CollisionProfileUnity.Load(profilePath, out var profileError);
                    if (loadedProfile == null)
                    {
                        Console.WriteLine(profileError);
                        return 2;
                    }

                    if (!skirtClothOn)
                    {
                        Console.WriteLine("-vcCollisionProfile needs -vcSkirtCloth obi: the profile primitives are created by the local Obi collider adapter");
                        return 2;
                    }

                    SkirtCloth.CollisionProfilePath = profilePath;
                    SkirtCloth.CollisionProfileSelection = "all";
                    if (options.TryGetValue("-vcCollisionProfilePrimitives", out var profileSelection))
                    {
                        SkirtCloth.CollisionProfileSelection = profileSelection.Trim().ToLowerInvariant();
                    }

                    var enabledCount = 0;
                    foreach (var primitive in loadedProfile.primitives)
                    {
                        if (CollisionProfileUnity.IsSelected(primitive, SkirtCloth.CollisionProfileSelection))
                        {
                            enabledCount++;
                        }
                    }

                    Console.WriteLine("collision profile: " + profilePath + " (" + (loadedProfile.character != null ? loadedProfile.character.fixture : "unknown") + "), " + loadedProfile.primitives.Length + " primitives, " + enabledCount + " selected by '" + SkirtCloth.CollisionProfileSelection + "'");
                }
            }
            var shaderVariant = options.TryGetValue("-vcShader", out var shaderOption)
                ? shaderOption.Trim().ToLowerInvariant()
                : ShaderVariants.MToon;
            if (!ShaderVariants.IsKnown(shaderVariant))
            {
                Console.WriteLine("unknown -vcShader '" + shaderOption + "'; expected one of: " + string.Join(", ", ShaderVariants.All));
                return 2;
            }

            var follow = options.TryGetValue("-vcFollow", out var followOption)
                ? followOption.Trim().ToLowerInvariant()
                : "z";
            if (follow != "z" && follow != "xz" && follow != "fixed")
            {
                Console.WriteLine("unknown -vcFollow '" + followOption + "'; expected z, xz or fixed");
                return 2;
            }

            var direction = CameraDirection;
            if (options.TryGetValue("-vcDirection", out var directionOption))
            {
                var parts = directionOption.Split(',');
                if (parts.Length != 3
                    || !float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var dirX)
                    || !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var dirY)
                    || !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var dirZ)
                    || (dirX == 0f && dirY == 0f && dirZ == 0f))
                {
                    Console.WriteLine("invalid -vcDirection '" + directionOption + "'; expected x,y,z with at least one non-zero");
                    return 2;
                }

                direction = new Vector3(dirX, dirY, dirZ).normalized;
            }

            var distance = follow == "xz" ? CameraDistanceFollow : CameraDistance;
            if (options.TryGetValue("-vcDistance", out var distanceOption))
            {
                if (!float.TryParse(distanceOption, NumberStyles.Float, CultureInfo.InvariantCulture, out distance) || distance < 0.5f)
                {
                    Console.WriteLine("invalid -vcDistance '" + distanceOption + "'; expected metres > 0.5");
                    return 2;
                }
            }

            PropSpec propSpec = null;
            if (options.TryGetValue("-vcProps", out var propsOption))
            {
                var propsPath = Path.GetFullPath(propsOption);
                if (!File.Exists(propsPath))
                {
                    Console.WriteLine("props spec not found: " + propsPath);
                    return 2;
                }

                propSpec = PropSpec.Load(propsPath);
                Console.WriteLine("props: " + propSpec.clip + ", " + (propSpec.props != null ? propSpec.props.Length : 0) + " boxes (" + propsPath + ")");
            }

            Directory.CreateDirectory(outputDirectory);
            var outlines = !options.TryGetValue("-vcOutlines", out var outlinesOption)
                || !string.Equals(outlinesOption, "off", StringComparison.OrdinalIgnoreCase);
            MToonLook.OutlinesEnabled = outlines;
            Console.WriteLine("shader variant: " + shaderVariant + (outlines ? string.Empty : " (outlines off)"));
            Console.WriteLine("spring bones: " + (springBones
                ? "on (" + SpringBoneSimulation.RuntimeDescription + ")"
                : SpringBoneSimulation.OffDescription));
            Console.WriteLine("spring gravity: " + (springBones
                ? SpringBoneSimulation.GravityDescription(springGravity)
                : SpringBoneSimulation.GravityOffDescription));
            Console.WriteLine("skirt cloth: " + (skirtClothOn ? SkirtCloth.ObiDescription : SkirtCloth.OffDescription));
            Console.WriteLine("skirt cloth self collisions: " + (selfCollisions ? "on" : "off"));
            Console.WriteLine("skirt cloth surface collisions: " + (surfaceCollisions ? "on" : "off")
                + " (iterations " + SkirtCloth.SurfaceCollisionIterations.ToString(CultureInfo.InvariantCulture)
                + ", tolerance " + SkirtCloth.SurfaceCollisionTolerance.ToString("0.000", CultureInfo.InvariantCulture) + " m)");
            Console.WriteLine("skirt cloth depenetration: max depenetration "
                + SkirtCloth.MaxDepenetration.ToString("0.###", CultureInfo.InvariantCulture) + " m/s, collision margin "
                + SkirtCloth.CollisionMargin.ToString("0.###", CultureInfo.InvariantCulture) + " m");
            Console.WriteLine("cloth debug visualisation: " + (debugCloth ? "on" : "off"));
            Console.WriteLine("penetration diagnostics: " + (penetrationDiagnostics ? "on" : "off"));
            Console.WriteLine("skirt cloth obstacle skip: " + (SkirtCloth.ObstacleSkipNames.Length > 0 ? SkirtCloth.ObstacleSkipNames : "none"));
            Console.WriteLine("skirt cloth skin radius restore: " + (SkirtCloth.SkinRadiusRestoreFrames > 0
                ? string.Format(CultureInfo.InvariantCulture, "frames {0}..{1} ({2} frames), minimum {3:0.000} m", SkirtCloth.SkinRadiusRestoreStart, SkirtCloth.SkinRadiusRestoreStart + SkirtCloth.SkinRadiusRestoreFrames - 1, SkirtCloth.SkinRadiusRestoreFrames, SkirtCloth.SkinRadiusRestoreMinM)
                : "off"));
            Console.WriteLine("skirt cloth max compression: " + (float.IsNaN(SkirtCloth.MaxCompressionOverride) ? "default" : SkirtCloth.MaxCompressionOverride.ToString("0.000", CultureInfo.InvariantCulture)));
            Console.WriteLine("skirt cloth tether scale: " + (SkirtCloth.TetherScale > 0f ? SkirtCloth.TetherScale.ToString("0.000", CultureInfo.InvariantCulture) : "off"));

            var expectedFiles = Directory.GetFiles(dataDirectory, "*.expected.json");
            Array.Sort(expectedFiles, StringComparer.Ordinal);
            if (only != null)
            {
                var names = only.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToArray();
                expectedFiles = expectedFiles
                    .Where(f => names.Contains(Path.GetFileName(f).Replace(".expected.json", string.Empty), StringComparer.Ordinal))
                    .ToArray();
            }

            if (expectedFiles.Length == 0)
            {
                Console.WriteLine("no *.expected.json in " + dataDirectory);
                return 2;
            }

            if (linear)
            {
                PlayerSettings.colorSpace = ColorSpace.Linear;
            }

            Console.WriteLine("colour space: " + PlayerSettings.colorSpace);
            if (PlayerSettings.colorSpace != ColorSpace.Linear)
            {
                Console.WriteLine("colour space is " + PlayerSettings.colorSpace + "; the demo look is tuned in linear colour space and requires ColorSpace.Linear");
                return 2;
            }

            ConfigureQuality(shadows);

            var stage = VisualCheckStage.Create(width, height, 20f);
            ConfigureLook(stage, shadows);

            var characters = new List<SequenceCharacterReport>();
            var failures = new List<string>();
            foreach (var expectedFile in expectedFiles)
            {
                var characterName = Path.GetFileName(expectedFile).Replace(".expected.json", string.Empty);
                try
                {
                    var character = RunCharacter(
                        characterName,
                        expectedFile,
                        Path.Combine(dataDirectory, characterName + ".vrma"),
                        stage,
                        outputDirectory,
                        repoRoot,
                        every,
                        springBones,
                        springGravity,
                        skirtClothOn,
                        debugCloth,
                        stripes,
                        shaderVariant,
                        propSpec,
                        follow,
                        direction,
                        distance,
                        failures);
                    characters.Add(character);
                }
                catch (Exception exception)
                {
                    failures.Add(characterName + ": " + exception.Message);
                    Debug.LogException(exception);
                    Console.WriteLine("SEQUENCE " + characterName + " FAILED: " + exception);
                }
            }

            var first = ExpectedClipData.Load(expectedFiles[0]);
            var report = new SequenceReport
            {
                kind = "unity-visual-check-sequence-report",
                unityVersion = Application.unityVersion,
                platform = Application.platform.ToString(),
                graphicsDeviceName = SystemInfo.graphicsDeviceName,
                graphicsDeviceType = SystemInfo.graphicsDeviceType.ToString(),
                colorSpace = PlayerSettings.colorSpace.ToString(),
                imageWidth = width,
                imageHeight = height,
                antiAliasing = QualitySettings.antiAliasing,
                fps = first.fps,
                frameCount = first.frameCount,
                every = every,
                cameraFollow = follow,
                propsSpec = propSpec != null ? propSpec.clip : string.Empty,
                camera = string.Format(
                    CultureInfo.InvariantCulture,
                    "perspective, {0} deg vertical FOV, {1} at height {2:0.00} m, offset direction ({3:0.00}, {4:0.00}, {5:0.00}) x {6:0.00} m",
                    VerticalFov,
                    follow == "xz" ? "follows the root in X and Z" : follow == "fixed" ? "fixed on the middle of the root path" : "follows the root along +Z",
                    TargetHeight,
                    direction.x,
                    direction.y,
                    direction.z,
                    distance),
                cameraDistance = distance,
                lighting = shadows
                    ? string.Format(CultureInfo.InvariantCulture, "key directional light with soft shadows (strength 0.55, colour ({0:0.00}, {1:0.00}, {2:0.00}), intensity {3:0.00}) and a cool fill directional light without shadows (intensity {4:0.00}); trilight ambient", KeyLightColor.r, KeyLightColor.g, KeyLightColor.b, KeyLightIntensity, FillLightIntensity)
                    : string.Format(CultureInfo.InvariantCulture, "key and fill directional lights without shadows (key colour ({0:0.00}, {1:0.00}, {2:0.00}), intensities {3:0.00} and {4:0.00}); trilight ambient", KeyLightColor.r, KeyLightColor.g, KeyLightColor.b, KeyLightIntensity, FillLightIntensity),
                shaderVariant = shaderVariant,
                materials = ShaderVariants.Describe(shaderVariant),
                mtoonLook = shaderVariant == ShaderVariants.MToon ? MToonLook.DescribePolicy() : string.Empty,
                floor = stripes
                    ? "flat floor with darker stripe bands whose pitch divides the clip's travel (the stripe pattern repeats at the loop point)"
                    : "plain flat floor",
                shadowQuality = shadows ? "soft directional shadows" : "off",
                outlines = outlines,
                springBones = springBones,
                springBoneRuntime = springBones ? SpringBoneSimulation.RuntimeDescription : SpringBoneSimulation.OffDescription,
                springBoneStepSeconds = springBones ? SpringBoneSimulation.StepSeconds : 0f,
                springBoneGravityPower = springBones ? springGravity : 0f,
                springBoneGravity = springBones ? SpringBoneSimulation.GravityDescription(springGravity) : SpringBoneSimulation.GravityOffDescription,
                skirtCloth = skirtCloth,
                skirtClothRig = skirtClothOn ? SkirtCloth.ObiDescription : SkirtCloth.OffDescription,
                clothSelfCollisions = selfCollisions,
                debugCloth = debugCloth,
                clothObstacleSkip = SkirtCloth.ObstacleSkipNames,
                skinRadiusRestore = SkirtCloth.SkinRadiusRestoreFrames > 0
                    ? string.Format(CultureInfo.InvariantCulture, "frames {0}..{1} ({2} frames), minimum {3:0.000} m", SkirtCloth.SkinRadiusRestoreStart, SkirtCloth.SkinRadiusRestoreStart + SkirtCloth.SkinRadiusRestoreFrames - 1, SkirtCloth.SkinRadiusRestoreFrames, SkirtCloth.SkinRadiusRestoreMinM)
                    : "off",
                characters = characters.ToArray(),
                failures = failures.ToArray(),
            };
            var reportPath = Path.Combine(outputDirectory, "sequence-report.json");
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            Console.WriteLine("sequence report: " + reportPath);
            if (failures.Count > 0)
            {
                Console.WriteLine("SEQUENCE FAILURES: " + failures.Count);
                foreach (var failure in failures)
                {
                    Console.WriteLine("  " + failure);
                }

                return 1;
            }

            Console.WriteLine("SEQUENCE OK: " + characters.Count + " characters");
            return 0;
        }

        private static void ConfigureQuality(bool shadows)
        {
            QualitySettings.shadows = shadows ? ShadowQuality.All : ShadowQuality.Disable;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowDistance = 12f;
            QualitySettings.shadowCascades = 1;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
            // Project Settings > Quality > Anti Aliasing: 4x, so the quality level agrees with the
            // render target's own MSAA sample count (the camera allows MSAA).
            QualitySettings.antiAliasing = 4;
        }

        private static void ConfigureLook(VisualCheckStage stage, bool shadows)
        {
            stage.Camera.backgroundColor = new Color(0.34f, 0.36f, 0.39f, 1f);
            stage.Camera.clearFlags = CameraClearFlags.SolidColor;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.62f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.45f, 0.50f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.26f, 0.29f);
            RenderSettings.fog = false;
            RenderSettings.reflectionIntensity = 0f;

            var key = GameObject.Find("KeyLight");
            if (key != null)
            {
                var light = key.GetComponent<Light>();
                light.color = KeyLightColor;
                light.intensity = KeyLightIntensity;
                light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
                light.shadowStrength = 0.55f;
                light.shadowBias = 0.02f;
                light.shadowNormalBias = 0.2f;
                key.transform.rotation = Quaternion.LookRotation(new Vector3(-0.80f, -0.62f, -0.15f).normalized, Vector3.up);
            }

            var fill = GameObject.Find("FillLight");
            if (fill != null)
            {
                var light = fill.GetComponent<Light>();
                light.color = new Color(0.80f, 0.87f, 1.0f);
                light.intensity = FillLightIntensity;
                light.shadows = LightShadows.None;
                fill.transform.rotation = Quaternion.LookRotation(new Vector3(0.55f, -0.25f, -0.70f).normalized, Vector3.up);
            }

            var ground = GameObject.Find("Ground");
            if (ground != null)
            {
                var shader = Shader.Find("Standard");
                if (shader != null)
                {
                    var material = new Material(shader) { name = "DemoGround" };
                    material.SetColor("_Color", new Color(0.40f, 0.42f, 0.46f));
                    material.SetFloat("_Glossiness", 0.02f);
                    material.SetFloat("_Metallic", 0f);
                    var renderer = ground.GetComponent<Renderer>();
                    renderer.sharedMaterial = material;
                    renderer.receiveShadows = true;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
        }

        private static List<GameObject> BuildStripes(float travel)
        {
            var stripes = new List<GameObject>();
            var count = Mathf.Max(4, Mathf.RoundToInt(travel / StripePitchTarget));
            var pitch = travel / count;
            var shader = Shader.Find("Standard");
            if (shader == null)
            {
                return stripes;
            }

            var material = new Material(shader) { name = "DemoStripe" };
            material.SetColor("_Color", new Color(0.13f, 0.145f, 0.17f));
            material.SetFloat("_Glossiness", 0.02f);
            material.SetFloat("_Metallic", 0f);
            var depth = pitch * 0.20f;
            var minIndex = -Mathf.CeilToInt(10f / pitch);
            var maxIndex = Mathf.CeilToInt((travel + 12f) / pitch);
            for (var i = minIndex; i <= maxIndex; i++)
            {
                var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stripe.name = "Stripe_" + i;
                stripe.transform.position = new Vector3(0f, VisualCheckStage.DrawnGroundY, i * pitch);
                stripe.transform.localScale = new Vector3(30f, 0.001f, depth);
                var renderer = stripe.GetComponent<Renderer>();
                renderer.sharedMaterial = material;
                renderer.receiveShadows = true;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                stripes.Add(stripe);
            }

            return stripes;
        }

        private static SequenceCharacterReport RunCharacter(
            string characterName,
            string expectedPath,
            string vrmaPath,
            VisualCheckStage stage,
            string outputDirectory,
            string repoRoot,
            int every,
            bool springBones,
            float springGravity,
            bool skirtClothOn,
            bool debugCloth,
            bool withStripes,
            string shaderVariant,
            PropSpec propSpec,
            string follow,
            Vector3 direction,
            float distance,
            List<string> failures)
        {
            var expected = ExpectedClipData.Load(expectedPath);
            var clip = VrmaClipData.Load(vrmaPath);
            var vrmPath = Path.Combine(repoRoot, expected.vrm);
            if (clip.FrameCount != expected.frameCount)
            {
                failures.Add($"{characterName}: the .vrma has {clip.FrameCount} frames but the expected data has {expected.frameCount}");
            }

            if (!File.Exists(vrmPath))
            {
                throw new FileNotFoundException("fixture not found: " + vrmPath, vrmPath);
            }

            if (!File.Exists(vrmaPath))
            {
                throw new FileNotFoundException("clip not found: " + vrmaPath, vrmaPath);
            }

            var instance = Vrm10.LoadPathAsync(vrmPath, true, ControlRigGenerationOption.None).GetAwaiter().GetResult();
            if (instance == null)
            {
                throw new InvalidOperationException("UniVRM returned no Vrm10Instance for " + vrmPath);
            }

            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var characterDirectory = Path.Combine(outputDirectory, characterName);
            Directory.CreateDirectory(characterDirectory);
            var travel = expected.ModelRoot(expected.frameCount - 1).z - expected.ModelRoot(0).z;
            // The fixed camera target: the middle of the clip's root path in Unity's mirrored world,
            // at the shared look height, so a clip that travels across the view stays framed.
            var fixedTarget = new Vector3(0f, TargetHeight, 0f);
            if (follow == "fixed")
            {
                var minX = float.PositiveInfinity;
                var maxX = float.NegativeInfinity;
                var minZ = float.PositiveInfinity;
                var maxZ = float.NegativeInfinity;
                for (var frame = 0; frame < expected.frameCount; frame++)
                {
                    var pathRoot = expected.ModelRoot(frame);
                    minX = Mathf.Min(minX, -pathRoot.x);
                    maxX = Mathf.Max(maxX, -pathRoot.x);
                    minZ = Mathf.Min(minZ, pathRoot.z);
                    maxZ = Mathf.Max(maxZ, pathRoot.z);
                }

                fixedTarget = new Vector3((minX + maxX) * 0.5f, TargetHeight, (minZ + maxZ) * 0.5f);
            }

            var stripeCount = Mathf.Max(4, Mathf.RoundToInt(travel / StripePitchTarget));
            var report = new SequenceCharacterReport
            {
                character = expected.character,
                vrma = Path.GetFileName(vrmaPath),
                heightM = expected.heightM,
                travelM = travel,
                stripePitchM = travel / stripeCount,
                firstFrame = 0,
                lastFrame = expected.frameCount - 1,
                meshMinY = float.PositiveInfinity,
                meshMinYFrame = -1,
                meshMaxY = float.NegativeInfinity,
                meshMaxYFrame = -1,
                minViewportMargin = 1f,
                minViewportMarginFrame = -1,
                viewportMinX = 1f,
                viewportMaxX = 0f,
                viewportMinY = 1f,
                viewportMaxY = 0f,
            };
            var stripes = new List<GameObject>();
            var propInstances = new List<PropInstance>();
            var convertedMaterials = new Dictionary<Material, Material>();
            var createdMaterials = new List<Material>();
            var materialNotes = new List<string>();
            var captureReports = new List<SequenceCaptureReport>();
            SequenceClothDebugReport debugReport = null;
            ISkirtClothRig skirtRig = null;
            try
            {
                var humanoid = instance.Humanoid ?? throw new InvalidOperationException("the loaded instance has no humanoid component");
                var bones = new Transform[expected.jointCount];
                var missing = new List<string>();
                for (var i = 0; i < expected.jointCount; i++)
                {
                    if (!VrmBoneNames.TryGet(expected.joints[i], out var bodyBone))
                    {
                        missing.Add(expected.joints[i]);
                        continue;
                    }

                    bones[i] = humanoid.GetBoneTransform(bodyBone);
                    if (bones[i] == null)
                    {
                        missing.Add(expected.joints[i]);
                    }
                }

                if (missing.Count > 0)
                {
                    failures.Add($"{characterName}: {missing.Count} humanoid bones not found: {string.Join(", ", missing)}");
                }

                var nodeOfJoint = new int[expected.jointCount];
                for (var i = 0; i < expected.jointCount; i++)
                {
                    nodeOfJoint[i] = clip.TryGetNode(expected.joints[i], out var node) ? node : -1;
                }

                var restRotation = new Quaternion[expected.jointCount];
                for (var i = 0; i < expected.jointCount; i++)
                {
                    if (bones[i] != null)
                    {
                        restRotation[i] = bones[i].rotation;
                    }
                }

                var simulation = SpringBoneSimulation.Create(instance, springBones, springGravity, skirtClothOn);
                var hips = expected.IndexOfJoint("hips");
                var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (renderers.Length == 0)
                {
                    failures.Add(characterName + ": the loaded model has no SkinnedMeshRenderer");
                }

                if (propSpec != null)
                {
                    if (propSpec.clip != expected.clipName)
                    {
                        failures.Add($"{characterName}: the props spec names clip '{propSpec.clip}' but the expected data is '{expected.clipName}'");
                    }

                    propInstances = Props.Build(propSpec, expected, createdMaterials);
                    Console.WriteLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0}: {1} prop boxes scaled by root scale {2:0.00000} around the rest hips (x {3:0.0000}, z {4:0.0000})",
                        characterName,
                        propInstances.Count,
                        expected.rootScale,
                        expected.restP[hips * 3],
                        expected.restP[hips * 3 + 2]));
                }

                // Every solid object of the demo scene (the clip's prop boxes and the studio
                // floor) is a cloth obstacle: the local Obi rig mirrors each one into an
                // ObiCollider so the skirt collides with the chairs, the parkour course and the
                // ground.
                var clothObstacles = ClothObstacles.Collect(propInstances, stage.FloorCollider);
                if (SkirtCloth.ObstacleSkipNames.Length > 0)
                {
                    var skipNames = new HashSet<string>(
                        SkirtCloth.ObstacleSkipNames.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0),
                        StringComparer.OrdinalIgnoreCase);
                    var skipped = new List<string>();
                    for (var i = clothObstacles.Count - 1; i >= 0; i--)
                    {
                        if (skipNames.Contains(clothObstacles[i].Name))
                        {
                            skipped.Add(clothObstacles[i].Name);
                            clothObstacles.RemoveAt(i);
                        }
                    }

                    skipped.Reverse();
                    Console.WriteLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0}: cloth obstacles skipped: {1}; remaining obstacles: {2}",
                        characterName,
                        skipped.Count > 0 ? string.Join(", ", skipped) : "none",
                        clothObstacles.Count > 0 ? string.Join(", ", clothObstacles.Select(o => o.Name)) : "none"));
                }

                // The local Obi skirt cloth rig (only when -vcSkirtCloth obi is available and
                // requested): created at the model's rest pose, before any clip frame is applied,
                // because the blueprint's particles and skin map are in the skirt mesh's rest
                // space. Null when the character has no skirt-weighted triangles.
                if (skirtClothOn && SkirtCloth.Factory != null)
                {
                    skirtRig = SkirtCloth.Factory(instance, renderers, characterName, clothObstacles);
                    if (skirtRig == null)
                    {
                        Console.WriteLine(characterName + ": no skirt-weighted triangles; the Obi skirt cloth rig is not created for this character");
                    }
                }

                if (withStripes)
                {
                    stripes = BuildStripes(travel);
                }
                var meshBuffers = new Mesh[renderers.Length];
                for (var r = 0; r < renderers.Length; r++)
                {
                    meshBuffers[r] = new Mesh();
                }

                ReadProcessMemory(out report.workingSetStartBytes, out _);
                Color32[] previous = null;
                var motionSum = 0.0;
                var motionCount = 0;
                var renderedFrames = 0;
                try
                {
                    for (var frame = 0; frame < expected.frameCount; frame++)
                    {
                        var clipWorld = clip.WorldRotations(frame);
                        Harness.ApplyFrame(clipWorld, clip.RestWorldRotations, expected, bones, nodeOfJoint, hips, restRotation, clip.RootTranslation(frame));
                        // The props' visible frame range is applied every frame (not only rendered
                        // frames), before the cloth steps, so the cloth collides with exactly the
                        // props that are visible on that frame.
                        foreach (var prop in propInstances)
                        {
                            prop.Object.SetActive(frame >= prop.VisibleFrom && frame <= prop.VisibleTo);
                        }

                        if (frame == 0)
                        {
                            simulation.Reset();
                        }

                        simulation.Step(frame);
                        var debugThisFrame = false;
                        var diagnosticRenderFrame = PenetrationDiagnosticsOn && DiagnosticFrames.Contains(frame);
                        SkirtClothDebugFrame diagnosticFrame = null;
                        if (skirtRig != null)
                        {
                            skirtRig.Step(frame);
                            if (debugCloth && frame % every == 0)
                            {
                                debugThisFrame = skirtRig.OfferDebugFrame(frame);
                            }

                            if (diagnosticRenderFrame)
                            {
                                diagnosticFrame = skirtRig.CaptureDiagnosticFrame(frame);
                            }
                        }

                        if (frame % every != 0 && !diagnosticRenderFrame)
                        {
                            continue;
                        }

                        var root = expected.ModelRoot(frame);
                        var target = follow == "xz"
                            ? new Vector3(-root.x, TargetHeight, root.z)
                            : follow == "fixed"
                                ? fixedTarget
                                : new Vector3(0f, TargetHeight, root.z);
                        stage.PlaceCamera(target + direction * distance, target);

                        foreach (var prop in propInstances)
                        {
                            if (!prop.Object.activeSelf)
                            {
                                continue;
                            }

                            var boxMargin = PropMargin(stage.Camera, prop.Renderer.bounds);
                            prop.FramesVisible++;
                            if (boxMargin < prop.MinViewportMargin)
                            {
                                prop.MinViewportMargin = boxMargin;
                                prop.MinViewportMarginFrame = frame;
                            }
                        }

                        if (frame == 0)
                        {
                            // A character-free reference of this exact camera, so frame 0 also gets a
                            // pixel-counted character silhouette and border check.
                            instance.gameObject.SetActive(false);
                            stage.CaptureReference();
                            instance.gameObject.SetActive(true);

                            // Record what every source material maps to under this variant.
                            foreach (var renderer in renderers)
                            {
                                foreach (var material in renderer.sharedMaterials)
                                {
                                    if (material == null)
                                    {
                                        continue;
                                    }

                                    var note = ShaderVariants.DescribeMaterial(material, shaderVariant);
                                    materialNotes.Add(note);
                                    Console.WriteLine(characterName + " material: " + note);
                                }
                            }
                        }

                        var snapshots = new List<GameObject>();
                        var worldMeshes = new List<Mesh>();
                        var frameMargin = 1f;
                        var frameSilhouetteMinX = float.PositiveInfinity;
                        var frameSilhouetteMaxX = float.NegativeInfinity;
                        var frameSilhouetteMinY = float.PositiveInfinity;
                        var frameSilhouetteMaxY = float.NegativeInfinity;
                        var frameMinY = float.PositiveInfinity;
                        var frameMaxY = float.NegativeInfinity;
                        for (var r = 0; r < renderers.Length; r++)
                        {
                            var renderer = renderers[r];
                            if (renderer.sharedMesh == null)
                            {
                                continue;
                            }

                            renderer.BakeMesh(meshBuffers[r], false);
                            var worldMesh = Harness.BuildWorldMesh(renderer, meshBuffers[r]);
                            if (skirtRig != null)
                            {
                                // Replace the skirt vertices with the cloth deformation before the
                                // frame's measurements and the snapshot read them.
                                skirtRig.WriteSkirtVertices(renderer, worldMesh);
                            }

                            worldMeshes.Add(worldMesh);
                            var vertices = worldMesh.vertices;
                            for (var v = 0; v < vertices.Length; v++)
                            {
                                frameMinY = Mathf.Min(frameMinY, vertices[v].y);
                                frameMaxY = Mathf.Max(frameMaxY, vertices[v].y);
                                if (vertices[v].y < report.meshMinY)
                                {
                                    report.meshMinY = vertices[v].y;
                                    report.meshMinYFrame = frame;
                                }

                                if (vertices[v].y > report.meshMaxY)
                                {
                                    report.meshMaxY = vertices[v].y;
                                    report.meshMaxYFrame = frame;
                                }

                                if ((v & 7) != 0 || vertices[v].y < VisualCheckStage.DrawnGroundY)
                                {
                                    continue;
                                }

                                // Screen-space silhouette bounds from the baked mesh vertices (the mesh
                                // that is drawn), so a frame that clips the character fails the run.
                                // Vertices below the drawn floor are skipped: the opaque studio floor
                                // occludes them, so a mesh dipping below the ground plane (the pose_puppet
                                // fall) cannot be clipped by the frame edge.
                                var viewport = stage.Camera.WorldToViewportPoint(vertices[v]);
                                frameSilhouetteMinX = Mathf.Min(frameSilhouetteMinX, viewport.x);
                                frameSilhouetteMaxX = Mathf.Max(frameSilhouetteMaxX, viewport.x);
                                frameSilhouetteMinY = Mathf.Min(frameSilhouetteMinY, viewport.y);
                                frameSilhouetteMaxY = Mathf.Max(frameSilhouetteMaxY, viewport.y);
                                report.viewportMinX = Mathf.Min(report.viewportMinX, viewport.x);
                                report.viewportMaxX = Mathf.Max(report.viewportMaxX, viewport.x);
                                report.viewportMinY = Mathf.Min(report.viewportMinY, viewport.y);
                                report.viewportMaxY = Mathf.Max(report.viewportMaxY, viewport.y);
                                frameMargin = Mathf.Min(frameMargin, Mathf.Min(Mathf.Min(viewport.x, 1f - viewport.x), Mathf.Min(viewport.y, 1f - viewport.y)));
                            }

                            var snapshot = new GameObject("Snapshot_" + r);
                            snapshot.AddComponent<MeshFilter>().sharedMesh = worldMesh;
                            var meshRenderer = snapshot.AddComponent<MeshRenderer>();
                            meshRenderer.sharedMaterials = ShaderVariants.Convert(renderer.sharedMaterials, shaderVariant, convertedMaterials, createdMaterials);
                            meshRenderer.shadowCastingMode = ShadowCastingMode.On;
                            meshRenderer.receiveShadows = true;
                            snapshots.Add(snapshot);
                        }

                        if (expected.captures != null)
                        {
                            foreach (var capture in expected.captures)
                            {
                                if (capture.frame == frame)
                                {
                                    captureReports.Add(new SequenceCaptureReport
                                    {
                                        name = capture.name,
                                        frame = frame,
                                        meshTopY = frameMaxY,
                                        meshBottomY = frameMinY,
                                        silhouetteMinX = frameSilhouetteMinX,
                                        silhouetteMaxX = frameSilhouetteMaxX,
                                        silhouetteMinY = frameSilhouetteMinY,
                                        silhouetteMaxY = frameSilhouetteMaxY,
                                    });
                                    break;
                                }
                            }
                        }

                        if (frame == 0 && shaderVariant == ShaderVariants.MToon)
                        {
                            MeasureFaceShading(report, renderers, worldMeshes);
                        }

                        if (frameMargin < report.minViewportMargin)
                        {
                            report.minViewportMargin = frameMargin;
                            report.minViewportMarginFrame = frame;
                        }

                        if (frameMargin < BorderMargin)
                        {
                            failures.Add($"{characterName} frame {frame}: the character leaves the frame margin (viewport margin {frameMargin:0.000})");
                        }

                        instance.gameObject.SetActive(false);
                        var render = stage.Render(
                            characterDirectory,
                            characterName + "_" + frame.ToString("0000", CultureInfo.InvariantCulture),
                            "frame",
                            frame,
                            out var pixels);
                        if (debugThisFrame)
                        {
                            debugReport = ClothDebugOverlay.Draw(pixels, stage.Width, stage.Height, stage.Camera, skirtRig.DebugFrame, outputDirectory, expected.clipName);
                            Console.WriteLine(string.Format(
                                CultureInfo.InvariantCulture,
                                "{0}: cloth debug frame {1} -> {2} ({3} capsule wireframes, {4} particles ({5} pinned), {6} penetration markers ({7} in view), red pixels {8}, worst depth {9:0.0000} m, min clearance {10:0.0000} m)",
                                characterName,
                                debugReport.frame,
                                debugReport.file,
                                debugReport.colliders,
                                debugReport.particles,
                                debugReport.pinnedParticles,
                                debugReport.markers,
                                debugReport.markersInView,
                                debugReport.redPixels,
                                debugReport.worstPenetrationM,
                                debugReport.minClearanceM));
                        }

                        if (diagnosticFrame != null)
                        {
                            var diagnosticFile = ClothDebugOverlay.DrawDiagnostic(pixels, stage.Width, stage.Height, stage.Camera, diagnosticFrame, outputDirectory, expected.clipName, frame);
                            Console.WriteLine(string.Format(
                                CultureInfo.InvariantCulture,
                                "{0}: penetration diagnostic frame {1} -> {2} ({3} skin markers, {4} clothing markers, worst skin {5:0.0000} m {6}, capsule {7} ({8:0.0000} m), outside all capsules {9}, influence count {10}, dominant weight {11:0.0000}, nearest joint {12} at {13:0.0000} m)",
                                characterName,
                                frame,
                                diagnosticFile,
                                diagnosticFrame.SkinMarkerPositions != null ? diagnosticFrame.SkinMarkerPositions.Length : 0,
                                diagnosticFrame.ClothMarkerPositions != null ? diagnosticFrame.ClothMarkerPositions.Length : 0,
                                diagnosticFrame.SkinWorstDepthM,
                                diagnosticFrame.SkinWorstRegion ?? string.Empty,
                                diagnosticFrame.SkinWorstCapsule ?? string.Empty,
                                diagnosticFrame.SkinWorstCapsuleSignedDistanceM,
                                diagnosticFrame.SkinMarkerOutsideAllCapsules != null ? System.Array.FindAll(diagnosticFrame.SkinMarkerOutsideAllCapsules, flag => flag).Length : 0,
                                diagnosticFrame.SkinWorstInfluenceCount,
                                diagnosticFrame.SkinWorstDominantWeight,
                                diagnosticFrame.SkinWorstJoint ?? string.Empty,
                                diagnosticFrame.SkinWorstJointDistanceM));
                        }

                        if (frame == 0)
                        {
                            stage.ClearReference();
                            report.characterPixelsFrame0 = render.characterPixels;
                            if (render.characterPixels < 2000)
                            {
                                failures.Add($"{characterName} frame 0: fewer than 2000 character pixels ({render.characterPixels})");
                            }

                            if (render.touchesBorder)
                            {
                                failures.Add(characterName + " frame 0: the drawn character touches the image border");
                            }

                            if (render.nonBackgroundFraction <= 0f)
                            {
                                failures.Add(characterName + " frame 0: the frame is empty");
                            }
                        }

                        instance.gameObject.SetActive(true);
                        foreach (var snapshot in snapshots)
                        {
                            UnityEngine.Object.DestroyImmediate(snapshot);
                        }

                        foreach (var worldMesh in worldMeshes)
                        {
                            UnityEngine.Object.DestroyImmediate(worldMesh);
                        }

                        report.magentaPixels += render.magentaPixels;
                        if (render.magentaPixels > 0)
                        {
                            failures.Add($"{characterName} frame {frame}: {render.magentaPixels} missing-material magenta pixels");
                        }

                        if (previous != null)
                        {
                            var delta = 0.0;
                            var samples = 0;
                            for (var y = 0; y < stage.Height; y += 8)
                            {
                                for (var x = 0; x < stage.Width; x += 8)
                                {
                                    var index = y * stage.Width + x;
                                    var a = pixels[index];
                                    var b = previous[index];
                                    delta += Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b);
                                    samples += 3;
                                }
                            }

                            if (samples > 0)
                            {
                                motionSum += delta / samples;
                                motionCount++;
                            }
                        }

                        previous = pixels;
                        renderedFrames++;
                    }

                    ReadProcessMemory(out report.workingSetEndBytes, out report.peakWorkingSetBytes);
                    report.workingSetRiseBytes = report.workingSetEndBytes - report.workingSetStartBytes;
                    report.unityAllocatedBytes = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
                    report.unityReservedBytes = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
                    report.gcTotalMemoryBytes = System.GC.GetTotalMemory(false);
                }
                finally
                {
                    for (var r = 0; r < meshBuffers.Length; r++)
                    {
                        UnityEngine.Object.DestroyImmediate(meshBuffers[r]);
                    }
                }

                var propReports = new List<SequencePropReport>();
                foreach (var prop in propInstances)
                {
                    propReports.Add(new SequencePropReport
                    {
                        name = prop.Name,
                        visibleFrom = prop.VisibleFrom,
                        visibleTo = prop.VisibleTo,
                        framesVisible = prop.FramesVisible,
                        minViewportMargin = prop.FramesVisible > 0 ? prop.MinViewportMargin : float.NaN,
                        minViewportMarginFrame = prop.MinViewportMarginFrame,
                    });
                    if (prop.FramesVisible == 0)
                    {
                        failures.Add($"{characterName}: prop {prop.Name} was never visible in its frame range {prop.VisibleFrom}..{prop.VisibleTo}");
                    }
                    else if (prop.MinViewportMargin < BorderMargin)
                    {
                        failures.Add($"{characterName}: prop {prop.Name} leaves the frame margin (viewport margin {prop.MinViewportMargin:0.000} @ frame {prop.MinViewportMarginFrame})");
                    }
                }

                report.framesRendered = renderedFrames;
                report.materials = materialNotes.ToArray();
                report.props = propReports.ToArray();
                report.captures = captureReports.ToArray();
                report.meanFrameDelta = motionCount > 0 ? (float)(motionSum / motionCount) : 0f;
                report.springBone = simulation.ToReport();
                simulation.Validate(characterName, failures);
                if (skirtRig != null)
                {
                    report.skirtCloth = skirtRig.ToReport();
                }
                else
                {
                    report.skirtCloth = new SequenceSkirtClothReport
                    {
                        enabled = false,
                        note = skirtClothOn ? "no skirt-weighted triangles on this character" : "off (-vcSkirtCloth off)",
                    };
                }

                report.debugCloth = debugReport ?? new SequenceClothDebugReport
                {
                    enabled = false,
                    note = debugCloth ? "no cloth debug frame was drawn for this character (no skirt cloth rig)" : "off (-vcDebugCloth off)",
                };

                if (float.IsNaN(report.meshMinY) || float.IsInfinity(report.meshMinY))
                {
                    failures.Add(characterName + ": the skinned-mesh minimum was never measured");
                }
                else if (report.meshMinY < -MeshPenetrationLimit)
                {
                    failures.Add(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0}: the skinned mesh dips {1:0.000} m below the floor at frame {2} (limit {3:0.000} m)",
                        characterName,
                        report.meshMinY,
                        report.meshMinYFrame,
                        MeshPenetrationLimit));
                }

                if (float.IsNaN(report.meshMaxY) || float.IsInfinity(report.meshMaxY))
                {
                    failures.Add(characterName + ": the skinned-mesh maximum was never measured");
                }

                if (renderedFrames < 2)
                {
                    failures.Add($"{characterName}: only {renderedFrames} frames were rendered");
                }

                if (report.meanFrameDelta < 0.05f)
                {
                    failures.Add($"{characterName}: consecutive frames do not change (mean pixel delta {report.meanFrameDelta:0.000})");
                }

                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}: {1} frames, travel {2:0.000} m, {3}, mesh min y {4:0.00000} m @ frame {5}, viewport margin min {6:0.000} @ frame {7} (x {8:0.000}..{9:0.000}, y {10:0.000}..{11:0.000}), frame 0 character pixels {12}, magenta {13}, mean frame delta {14:0.000}, face/skin corners {15}, in shade {16:0.0}% (previous shading {17:0.0}%), mean shade {18:0.000} (previous {19:0.000})",
                    characterName,
                    renderedFrames,
                    travel,
                    withStripes ? string.Format(CultureInfo.InvariantCulture, "stripes every {0:0.000} m", report.stripePitchM) : "plain floor",
                    report.meshMinY,
                    report.meshMinYFrame,
                    report.minViewportMargin,
                    report.minViewportMarginFrame,
                    report.viewportMinX,
                    report.viewportMaxX,
                    report.viewportMinY,
                    report.viewportMaxY,
                    report.characterPixelsFrame0,
                    report.magentaPixels,
                    report.meanFrameDelta,
                    report.faceSkinCorners,
                    report.faceSkinShadedShareTuned * 100f,
                    report.faceSkinShadedSharePrevious * 100f,
                    report.faceSkinMeanShadeTuned,
                    report.faceSkinMeanShadePrevious));
                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}: memory working set start {1} bytes, end {2} bytes, rise {3} bytes, peak {4} bytes, Unity allocated {5} bytes, reserved {6} bytes, managed {7} bytes",
                    characterName,
                    report.workingSetStartBytes,
                    report.workingSetEndBytes,
                    report.workingSetRiseBytes,
                    report.peakWorkingSetBytes,
                    report.unityAllocatedBytes,
                    report.unityReservedBytes,
                    report.gcTotalMemoryBytes));
                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0}: spring bones {1}, {2} springs, {3} joints ({4} skirt joints in {5} springs), {6} colliders in {7} groups; max joint angle from rigid {8:0.00} deg ({9} @ frame {10}), max skirt joint angle {11:0.00} deg ({12} @ frame {13}), max skirt tail displacement {14:0.000} m ({15} @ frame {16}), gravityPower override {17:0.###} on {18} joints (gravityDir {19})",
                    characterName,
                    report.springBone.enabled ? report.springBone.runtimeType : "off",
                    report.springBone.springs,
                    report.springBone.joints,
                    report.springBone.skirtJoints,
                    report.springBone.skirtSprings,
                    report.springBone.colliders,
                    report.springBone.colliderGroups,
                    report.springBone.maxJointAngleFromRigidDeg,
                    report.springBone.maxJointAngleFromRigidJoint,
                    report.springBone.maxJointAngleFromRigidFrame,
                    report.springBone.maxSkirtJointAngleFromRigidDeg,
                    report.springBone.maxSkirtJointAngleFromRigidJoint,
                    report.springBone.maxSkirtJointAngleFromRigidFrame,
                    report.springBone.maxSkirtTailDisplacementM,
                    report.springBone.maxSkirtTailDisplacementJoint,
                    report.springBone.maxSkirtTailDisplacementFrame,
                    report.springBone.gravityPower,
                    report.springBone.gravityOverrideJoints,
                    report.springBone.gravityDir));
                if (report.skirtCloth != null && report.skirtCloth.enabled)
                {
                    Console.WriteLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0}: Obi skirt cloth {1} particles ({2} pinned, {18} warm-up frames), {3} colliders ({4}), {5} substeps x {6:0.0000} s = {7} solver steps; max particle displacement {8:0.000} m @ frame {9} (particle {10}), p99 {11:0.000} m, mean {12:0.000} m, skin radius {13:0.00} m, min collider clearance {14:0.000} m @ frame {15} ({16} overlap samples), rigid reference error {17:0.000000} m, hand capsule overlaps {19} samples in {20} frames (worst depth {21:0.000} m)",
                        characterName,
                        report.skirtCloth.particles,
                        report.skirtCloth.pinnedParticles,
                        report.skirtCloth.colliders,
                        report.skirtCloth.colliderBones,
                        report.skirtCloth.substeps,
                        report.skirtCloth.stepSeconds,
                        report.skirtCloth.solverSteps,
                        report.skirtCloth.maxDisplacementM,
                        report.skirtCloth.maxDisplacementFrame,
                        report.skirtCloth.maxDisplacementParticle,
                        report.skirtCloth.p99DisplacementM,
                        report.skirtCloth.meanDisplacementM,
                        report.skirtCloth.skinRadiusM,
                        report.skirtCloth.minColliderClearanceM,
                        report.skirtCloth.minColliderClearanceFrame,
                        report.skirtCloth.colliderOverlapSamples,
                        report.skirtCloth.rigidReferenceErrorM,
                        report.skirtCloth.warmupFrames,
                        report.skirtCloth.handOverlapSamples,
                        report.skirtCloth.handOverlapFrames,
                        report.skirtCloth.worstHandOverlapDepthM));
                    Console.WriteLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0}: Obi skirt cloth mesh surface {1} samples/frame ({2}/triangle, {3} subdivisions): {4} overlap samples ({5} pinned, {6} free) in {7} frames ({8}..{9}), deeper than 1 cm {10} (pinned {11}, free {12}), 2 cm {13}; worst {14:0.000} m @ frame {15} ({16}, pinned {17}), worst free {18:0.000} m @ frame {19} ({20}), worst pinned {21:0.000} m @ frame {22} ({23}); waistband pin compliance {24:0.000}, waistband max displacement {25:0.000} m, mean {26:0.000} m; thigh mesh radial max {27:0.000} m (covered {28:0.000} m)",
                        characterName,
                        report.skirtCloth.meshSurfaceSamplesPerFrame,
                        report.skirtCloth.meshSurfaceSamplesPerTriangle,
                        report.skirtCloth.meshSurfaceSubdivisions,
                        report.skirtCloth.meshSurfaceOverlapSamples,
                        report.skirtCloth.meshSurfaceOverlapPinnedSamples,
                        report.skirtCloth.meshSurfaceOverlapFreeSamples,
                        report.skirtCloth.meshSurfaceOverlapFrames,
                        report.skirtCloth.meshSurfaceOverlapFirstFrame,
                        report.skirtCloth.meshSurfaceOverlapLastFrame,
                        report.skirtCloth.meshSurfaceOverlapSamplesDeeperThan1cm,
                        report.skirtCloth.meshSurfaceOverlapPinnedDeeperThan1cm,
                        report.skirtCloth.meshSurfaceOverlapFreeDeeperThan1cm,
                        report.skirtCloth.meshSurfaceOverlapSamplesDeeperThan2cm,
                        report.skirtCloth.meshSurfaceWorstDepthM,
                        report.skirtCloth.meshSurfaceWorstDepthFrame,
                        report.skirtCloth.meshSurfaceWorstDepthCollider,
                        report.skirtCloth.meshSurfaceWorstDepthPinned,
                        report.skirtCloth.meshSurfaceWorstFreeDepthM,
                        report.skirtCloth.meshSurfaceWorstFreeFrame,
                        report.skirtCloth.meshSurfaceWorstFreeCollider,
                        report.skirtCloth.meshSurfaceWorstPinnedDepthM,
                        report.skirtCloth.meshSurfaceWorstPinnedFrame,
                        report.skirtCloth.meshSurfaceWorstPinnedCollider,
                        report.skirtCloth.waistbandPinCompliance,
                        report.skirtCloth.waistbandMaxDisplacementM,
                        report.skirtCloth.waistbandMeanDisplacementM,
                        report.skirtCloth.thighMeshRadialMaxM,
                        report.skirtCloth.thighMeshRadialMaxCoveredM));
                    Console.WriteLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0}: Obi skirt cloth self collisions {1}: {2} particles flagged SelfCollide, particle collision iterations {3}, particle-particle contacts last step {4} (max {5} in {6} frames with contacts)",
                        characterName,
                        report.skirtCloth.selfCollisions ? "on" : "off",
                        report.skirtCloth.selfCollisionParticles,
                        report.skirtCloth.particleCollisionIterations,
                        report.skirtCloth.particleContacts,
                        report.skirtCloth.particleContactsMax,
                        report.skirtCloth.particleContactFrames));
                }
                else
                {
                    Console.WriteLine(characterName + ": skirt cloth " + (report.skirtCloth != null ? report.skirtCloth.note : "off"));
                }

                if (propInstances.Count > 0)
                {
                    var worstProp = propInstances.OrderBy(p => p.MinViewportMargin).First();
                    Console.WriteLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0}: {1} prop boxes, worst prop viewport margin {2:0.000} @ frame {3} ({4}), mesh max y {5:0.00000} m @ frame {6}",
                        characterName,
                        propInstances.Count,
                        worstProp.MinViewportMargin,
                        worstProp.MinViewportMarginFrame,
                        worstProp.Name,
                        report.meshMaxY,
                        report.meshMaxYFrame));
                }
            }
            finally
            {
                foreach (var prop in propInstances)
                {
                    if (prop.Object != null)
                    {
                        UnityEngine.Object.DestroyImmediate(prop.Object);
                    }
                }

                foreach (var stripe in stripes)
                {
                    UnityEngine.Object.DestroyImmediate(stripe);
                }

                foreach (var material in createdMaterials)
                {
                    UnityEngine.Object.DestroyImmediate(material);
                }

                if (skirtRig != null)
                {
                    skirtRig.Dispose();
                }

                UnityEngine.Object.DestroyImmediate(instance.gameObject);
            }

            return report;
        }

        /// <summary>
        /// Measures how much of the face / skin surface sits on the shade side of the MToon terminator
        /// under the tuned shading and under each material's own toony / shift (the previous round's
        /// shading). Every triangle corner of a face / skin sub-mesh in the face band (the top 0.22 m of
        /// the figure) is evaluated with the forward-base
        /// shade term mtoon_linearstep(-1 + toony, 1 - toony, dotNL + shift) against the key light; the
        /// corner counts as in shade when the term is below 0.5. The shading shift texture and the
        /// cast shadow are not part of this measure.
        /// </summary>
        private static void MeasureFaceShading(SequenceCharacterReport report, SkinnedMeshRenderer[] renderers, List<Mesh> worldMeshes)
        {
            var key = GameObject.Find("KeyLight");
            if (key == null)
            {
                return;
            }

            var toLight = -key.transform.forward;
            var top = float.NegativeInfinity;
            foreach (var worldMesh in worldMeshes)
            {
                foreach (var vertex in worldMesh.vertices)
                {
                    top = Mathf.Max(top, vertex.y);
                }
            }

            // The face band: the top 0.22 m of the figure (about one head).
            var faceFloor = top - 0.22f;
            var tunedInShade = 0;
            var previousInShade = 0;
            var corners = 0;
            var tunedSum = 0.0;
            var previousSum = 0.0;
            for (var r = 0; r < renderers.Length && r < worldMeshes.Count; r++)
            {
                var mesh = worldMeshes[r];
                var normals = mesh.normals;
                var vertices = mesh.vertices;
                var materials = renderers[r].sharedMaterials;
                var subMeshCount = Mathf.Min(mesh.subMeshCount, materials.Length);
                for (var sub = 0; sub < subMeshCount; sub++)
                {
                    var source = materials[sub];
                    if (source == null || MToonLook.Classify(source) != MToonLook.OutlineClass.FaceSkin)
                    {
                        continue;
                    }

                    var tunedShift = MToonLook.ShadingShift(MToonLook.ClassifyShade(source));
                    var sourceToony = source.HasProperty("_ShadingToonyFactor") ? source.GetFloat("_ShadingToonyFactor") : MToonLook.ShadingToony;
                    var sourceShift = source.HasProperty("_ShadingShiftFactor") ? source.GetFloat("_ShadingShiftFactor") : 0f;
                    foreach (var index in mesh.GetTriangles(sub))
                    {
                        if (index < 0 || index >= normals.Length || index >= vertices.Length || vertices[index].y < faceFloor)
                        {
                            continue;
                        }

                        var dotNL = Vector3.Dot(normals[index], toLight);
                        var tuned = MToonLook.ShadeFactor(dotNL, MToonLook.ShadingToony, tunedShift);
                        var previous = MToonLook.ShadeFactor(dotNL, sourceToony, sourceShift);
                        corners++;
                        tunedSum += tuned;
                        previousSum += previous;
                        if (tuned < 0.5f)
                        {
                            tunedInShade++;
                        }

                        if (previous < 0.5f)
                        {
                            previousInShade++;
                        }
                    }
                }
            }

            report.faceSkinCorners = corners;
            report.faceSkinShadedShareTuned = corners > 0 ? (float)tunedInShade / corners : 0f;
            report.faceSkinShadedSharePrevious = corners > 0 ? (float)previousInShade / corners : 0f;
            report.faceSkinMeanShadeTuned = corners > 0 ? (float)(tunedSum / corners) : 0f;
            report.faceSkinMeanShadePrevious = corners > 0 ? (float)(previousSum / corners) : 0f;
        }

        /// <summary>Smallest viewport margin of a box's eight world-space bounding corners.</summary>
        private static float PropMargin(Camera camera, Bounds bounds)
        {
            var margin = 1f;
            for (var i = 0; i < 8; i++)
            {
                var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3(
                    (i & 1) == 0 ? -1f : 1f,
                    (i & 2) == 0 ? -1f : 1f,
                    (i & 4) == 0 ? -1f : 1f));
                var viewport = camera.WorldToViewportPoint(corner);
                margin = Mathf.Min(margin, Mathf.Min(Mathf.Min(viewport.x, 1f - viewport.x), Mathf.Min(viewport.y, 1f - viewport.y)));
            }

            return margin;
        }

        private static void ReadProcessMemory(out long workingSetBytes, out long peakWorkingSetBytes)
        {
            using (var process = System.Diagnostics.Process.GetCurrentProcess())
            {
                workingSetBytes = process.WorkingSet64;
                peakWorkingSetBytes = process.PeakWorkingSet64;
            }
        }

        private static int ParseInt(Dictionary<string, string> options, string name, int fallback)
        {
            return options.TryGetValue(name, out var value) && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : fallback;
        }

        /// <summary>Parses an on/off option value (case-insensitive): true for "on", false for "off", null otherwise.</summary>
        private static bool? ParseOnOff(string value)
        {
            if (string.Equals(value, "on", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(value, "off", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return null;
        }

        private static Dictionary<string, string> ParseOptions(string[] args)
        {
            var options = new Dictionary<string, string>();
            for (var i = 0; i + 1 < args.Length; i++)
            {
                if (args[i].StartsWith("-vc", StringComparison.Ordinal))
                {
                    options[args[i]] = args[i + 1];
                }
            }

            return options;
        }
    }

    [Serializable]
    public class SequenceCharacterReport
    {
        public string character;
        public string vrma;
        public float heightM;
        public float travelM;
        public float stripePitchM;
        public string[] materials;
        public int firstFrame;
        public int lastFrame;
        public int framesRendered;
        public int characterPixelsFrame0;
        public float minViewportMargin;
        public int minViewportMarginFrame;
        public float viewportMinX;
        public float viewportMaxX;
        public float viewportMinY;
        public float viewportMaxY;
        public float meshMinY;
        public int meshMinYFrame;
        public float meshMaxY;
        public int meshMaxYFrame;
        public long magentaPixels;
        public float meanFrameDelta;
        public long workingSetStartBytes;
        public long workingSetEndBytes;
        public long workingSetRiseBytes;
        public long peakWorkingSetBytes;
        public long unityAllocatedBytes;
        public long unityReservedBytes;
        public long gcTotalMemoryBytes;
        public int faceSkinCorners;
        public float faceSkinShadedShareTuned;
        public float faceSkinShadedSharePrevious;
        public float faceSkinMeanShadeTuned;
        public float faceSkinMeanShadePrevious;
        public SequencePropReport[] props;
        public SequenceCaptureReport[] captures;
        public SequenceSpringBoneReport springBone;
        public SequenceSkirtClothReport skirtCloth;
        public SequenceClothDebugReport debugCloth;
    }

    [Serializable]
    public class SequenceClothDebugReport
    {
        public bool enabled;
        public string note;
        public string file;
        public int frame;
        public float worstPenetrationM;
        public float minClearanceM;
        public int surfaceSamples;
        public int colliders;
        public int particles;
        public int pinnedParticles;
        public int markers;
        public int markersInView;
        public int bodyMarkers;
        public int bodyMarkersInView;
        public int redPixels;
        public int bytes;
    }

    [Serializable]
    public class SequenceCaptureReport
    {
        public string name;
        public int frame;
        public float meshTopY;
        public float meshBottomY;
        public float silhouetteMinX;
        public float silhouetteMaxX;
        public float silhouetteMinY;
        public float silhouetteMaxY;
    }

    [Serializable]
    public class SequencePropReport
    {
        public string name;
        public int visibleFrom;
        public int visibleTo;
        public int framesVisible;
        public float minViewportMargin;
        public int minViewportMarginFrame;
    }

    [Serializable]
    public class SequenceSpringBoneReport
    {
        public bool enabled;
        public string runtime;
        public string runtimeType;
        public float stepSeconds;
        public float gravityPower;
        public int gravityOverrideJoints;
        public string gravityDir;
        public int springs;
        public int joints;
        public int skirtSprings;
        public int skirtJoints;
        public int colliders;
        public int colliderGroups;
        public float maxJointAngleFromRigidDeg;
        public string maxJointAngleFromRigidJoint;
        public int maxJointAngleFromRigidFrame;
        public float maxSkirtJointAngleFromRigidDeg;
        public string maxSkirtJointAngleFromRigidJoint;
        public int maxSkirtJointAngleFromRigidFrame;
        public float maxSkirtTailDisplacementM;
        public string maxSkirtTailDisplacementJoint;
        public int maxSkirtTailDisplacementFrame;
        public bool skirtJointsHeld;
        public int skirtJointsHeldCount;
        public string skirtJointsHeldNote;
    }

    [Serializable]
    public class SequenceReport
    {
        public string kind;
        public string unityVersion;
        public string platform;
        public string graphicsDeviceName;
        public string graphicsDeviceType;
        public string colorSpace;
        public int imageWidth;
        public int imageHeight;
        public int antiAliasing;
        public float fps;
        public int frameCount;
        public int every;
        public string camera;
        public string cameraFollow;
        public float cameraDistance;
        public string propsSpec;
        public string lighting;
        public string shaderVariant;
        public string materials;
        public string mtoonLook;
        public string floor;
        public string shadowQuality;
        public bool outlines;
        public bool springBones;
        public string springBoneRuntime;
        public float springBoneStepSeconds;
        public float springBoneGravityPower;
        public string springBoneGravity;
        public string skirtCloth;
        public string skirtClothRig;
        public bool clothSelfCollisions;
        public bool debugCloth;
        public string clothObstacleSkip;
        public string skinRadiusRestore;
        public SequenceCharacterReport[] characters;
        public string[] failures;
    }
}
