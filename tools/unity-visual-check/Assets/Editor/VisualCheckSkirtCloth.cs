using System;
using UnityEngine;
using UniVRM10;

namespace UnityVisualCheck.Editor
{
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
        /// (instance, renderers, characterName) -> rig, or null when the character has no skirt.
        /// </summary>
        public static Func<Vrm10Instance, SkinnedMeshRenderer[], string, ISkirtClothRig> Factory;
    }

    /// <summary>
    /// The skirt cloth numbers of one character in the sequence report: the rig (counts, colliders,
    /// material, solver), what the simulation did (displacement of the cloth particles from the
    /// rigid skinned skirt, max and p99, and the smallest clearance between a particle and a body
    /// collider), the hand-capsule overlap measurement (particle centre within a hand capsule
    /// radius) and the gravity free-fall probe. Written by the local Obi rig; a character without a
    /// skirt (or a run with -vcSkirtCloth off) reports enabled false and a note.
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
        public int substeps;
        public float stepSeconds;
        public int solverSteps;
        public int warmupFrames;
        public float gravityY;
        public float damping;
        public float skinRadiusM;
        public float skinBackstopRadiusM;
        public float stretchCompliance;
        public float bendingCompliance;
        public float maxBending;
        public float drag;
        public float lift;
        public bool tethers;
        public bool selfCollisions;
        public int distanceIterations;
        public int bendingIterations;
        public int skinIterations;
        public int collisionIterations;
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
    }
}
