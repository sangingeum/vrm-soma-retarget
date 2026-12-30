using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Producers;

namespace VrmSomaRetarget.Soma;

/// <summary>
/// The SOMA 77-joint (<c>somaskel77</c>) adapter and SOMA-30 to SOMA-77 expansion layer:
/// expands a SOMA-30 pose into a full 77-joint pose by Kimodo's template-fill rule
/// (<c>SOMASkeleton30.to_SOMASkeleton77</c>), collapses a 77-joint pose back to SOMA-30 by
/// Kimodo's <c>from_SOMASkeleton77</c> rule, and exposes the canonical 56-joint SOMA-77 skeleton
/// (26 body joints plus the 30 canonical finger joints) for direct retargeting onto VRM avatars.
/// </summary>
/// <remarks>
/// <para>
/// <b>Rest geometry provenance.</b> The 77-joint rest offsets come verbatim from NVIDIA Kimodo's
/// standard T-pose asset <c>kimodo/assets/skeletons/somaskel77/somaskel77_standard_tpose.bvh</c>
/// (nv-tlabs/kimodo, Apache-2.0, commit <c>e1c219c</c>, SHA-256
/// <c>3e8cdaf72d2b12a25450ff1af7da261175a830e186c1e07ff094f99ef604d85b</c>, committed under
/// <c>fixtures/producers/kimodo-somaskel77-standard-tpose.bvh</c>), converted from centimetres to
/// metres. In that standard T-pose every joint's rest orientation is the identity rotation.
/// </para>
/// <para>
/// <b>Relaxed-hands template provenance.</b> The 77-joint template local rotations come verbatim
/// from NVIDIA Kimodo's asset
/// <c>kimodo/assets/skeletons/somaskel77/relaxed_hands_rest_pose.npy</c> (nv-tlabs/kimodo,
/// Apache-2.0 — confirmed for all repository files including skeleton assets in
/// nv-tlabs/kimodo#55 — commit <c>e1c219c</c>, SHA-256
/// <c>64a3828e0d1ef1f1de8228c74eba8040c0810d898169f1892d8997a213b2b64c</c>, committed under
/// <c>fixtures/producers/kimodo-somaskel77-relaxed-hands-rest-pose.npy</c>). The 38 articulated
/// finger joints carry natural relaxed curls (1.55° to 34.22°); every other joint (all 30 SOMA-30
/// joints, the 6 additional finger end markers, <c>HeadEnd</c>, <c>LeftToeEnd</c> and
/// <c>RightToeEnd</c>) is the identity rotation.
/// </para>
/// <para>
/// <b>Expansion rule.</b> Given a SOMA-30 pose's T-pose-relative local rotations on the 30-joint
/// tree, start from the 77-joint relaxed-hands template, overwrite the 30 named joint slots
/// (<see cref="KimodoSkeleton.Somaskel30Indices"/>) with the pose's 30 local rotations, and run
/// forward kinematics on the 77-joint tree. The four hand end markers sit under their finger
/// chains in the 77-joint tree, so writing their 30-tree local rotation into the 77-joint end
/// slot makes <see cref="CollapseToSoma30"/> (<c>from_SOMASkeleton77</c>) an exact inverse.
/// Foot contacts expand from 4 columns to 6 by copying each toe-base contact to its toe end
/// (<c>[LeftFoot, LeftToeBase, LeftToeEnd, RightFoot, RightToeBase, RightToeEnd]</c>).
/// </para>
/// <para>
/// <b>Finger chain and toe ends in VRM retargeting.</b> The 30 articulated VRM finger bones map
/// directly to their 77-joint counterparts: thumb <c>Thumb1..3</c> map to
/// <c>ThumbMetacarpal / ThumbProximal / ThumbDistal</c>, and each non-thumb finger's
/// <c>2..4</c> joints map to <c>Proximal / Intermediate / Distal</c>. The palm metacarpal joints
/// (<c>Index1</c>, <c>Middle1</c>, <c>Ring1</c>, <c>Pinky1</c>; 1.55°–3.97° in the template) sit
/// between the hand and proximal knuckles in the 77-joint tree; because <see cref="Decode(Soma77Pose)"/>
/// reads the 77-tree world deltas, their small palm-arch rotation folds cleanly into each finger's
/// proximal joint (the same ancestor-absorption rule <see cref="Retarget.RetargetCore"/> applies
/// everywhere). <c>LeftToeEnd</c> and <c>RightToeEnd</c> carry identity local rotations in the
/// template and in Kimodo exports and have no VRM 1.0 humanoid bone, so <c>LeftToeBase</c> and
/// <c>RightToeBase</c> continue to drive VRM <c>leftToes</c> and <c>rightToes</c>.
/// </para>
/// </remarks>
public static class Soma77Adapter
{
    /// <summary>Informative name of the SOMA 77-joint canonical skeleton.</summary>
    public const string SkeletonName = "SOMA-77";

    /// <summary>Number of joints in the full SOMA 77-joint skeleton.</summary>
    public const int JointCount = Soma77Pose.JointCount;

    /// <summary>SHA-256 of the upstream Kimodo <c>relaxed_hands_rest_pose.npy</c> asset (commit <c>e1c219c</c>, Apache-2.0).</summary>
    public const string RelaxedHandsTemplateSha256 = "64a3828e0d1ef1f1de8228c74eba8040c0810d898169f1892d8997a213b2b64c";

    /// <summary>SHA-256 of the upstream Kimodo <c>somaskel77_standard_tpose.bvh</c> asset (commit <c>e1c219c</c>, Apache-2.0).</summary>
    public const string StandardTposeBvhSha256 = "3e8cdaf72d2b12a25450ff1af7da261175a830e186c1e07ff094f99ef604d85b";

    /// <summary>Upstream Kimodo commit pinning both skeleton assets.</summary>
    public const string UpstreamCommit = "e1c219c";

    /// <summary>The 77 <c>somaskel77</c> joint names in Kimodo bone order.</summary>
    public static IReadOnlyList<string> JointNames => KimodoSkeleton.Somaskel77JointNames;

    /// <summary>Parent index of each joint in <see cref="JointNames"/> (-1 for Hips).</summary>
    public static IReadOnlyList<int> ParentIndices => KimodoSkeleton.Somaskel77ParentIndices;

    // 77 rest local offsets in metres, converted verbatim from
    // fixtures/producers/kimodo-somaskel77-standard-tpose.bvh (cm / 100), Apache-2.0, commit e1c219c.
    private static readonly Vector3[] BvhRestLocalOffsets =
    {
        new Vector3(0f, 1f, 0f), // 0 Hips
        new Vector3(-0.00013727f, 0.05003763f, -0.00053727f), // 1 Spine1
        new Vector3(0f, 0.07125301f, -0.00029825f), // 2 Spine2
        new Vector3(-1e-08f, 0.07550063f, -0.00815971f), // 3 Chest
        new Vector3(-0.00181677f, 0.26311295f, -0.00553348f), // 4 Neck1
        new Vector3(-3e-08f, 0.07709397f, 0.02302585f), // 5 Neck2
        new Vector3(-5e-08f, 0.06128916f, 0.01953709f), // 6 Head
        new Vector3(3.598e-05f, 0.16065403f, -0.01835379f), // 7 HeadEnd
        new Vector3(2.637e-05f, 0.00475592f, 0.03094941f), // 8 Jaw
        new Vector3(0.03206381f, 0.05380205f, 0.07586883f), // 9 LeftEye
        new Vector3(-0.0322244f, 0.05361869f, 0.07558234f), // 10 RightEye
        new Vector3(0.01621652f, 0.23237164f, 0.05113413f), // 11 LeftShoulder
        new Vector3(0.14919846f, 2e-08f, -0.05502326f), // 12 LeftArm
        new Vector3(0.28739307f, 0f, -2.588e-05f), // 13 LeftForeArm
        new Vector3(0.27093981f, -1e-08f, 2.609e-05f), // 14 LeftHand
        new Vector3(0.02276482f, -0.01392045f, 0.03191413f), // 15 LeftHandThumb1
        new Vector3(0.04012836f, -0.01828127f, 0.01641654f), // 16 LeftHandThumb2
        new Vector3(0.02798515f, 0f, -3e-08f), // 17 LeftHandThumb3
        new Vector3(0.03180793f, -4e-08f, 4e-08f), // 18 LeftHandThumbEnd
        new Vector3(0.03247555f, -0.00531998f, 0.02296169f), // 19 LeftHandIndex1
        new Vector3(0.06364578f, 0.0001206f, 0.001786f), // 20 LeftHandIndex2
        new Vector3(0.03662364f, 0f, 0f), // 21 LeftHandIndex3
        new Vector3(0.02329242f, 4e-08f, 4e-08f), // 22 LeftHandIndex4
        new Vector3(0.02759615f, -0.00180537f, -0.00113024f), // 23 LeftHandIndexEnd
        new Vector3(0.03163495f, 0.00240981f, 0.01000332f), // 24 LeftHandMiddle1
        new Vector3(0.0619078f, -0.00259278f, -0.01002548f), // 25 LeftHandMiddle2
        new Vector3(0.0435652f, -4e-08f, -1e-08f), // 26 LeftHandMiddle3
        new Vector3(0.02996877f, -8e-08f, 0f), // 27 LeftHandMiddle4
        new Vector3(0.02304287f, -0.00294569f, -0.00031741f), // 28 LeftHandMiddleEnd
        new Vector3(0.02882643f, -0.00053652f, -0.00322543f), // 29 LeftHandRing1
        new Vector3(0.05854541f, -0.00486202f, -0.01373841f), // 30 LeftHandRing2
        new Vector3(0.04350578f, 0f, 3e-08f), // 31 LeftHandRing3
        new Vector3(0.02651321f, 7e-08f, 2e-08f), // 32 LeftHandRing4
        new Vector3(0.01936105f, 0.00077687f, -7.1e-07f), // 33 LeftHandRingEnd
        new Vector3(0.028655f, -0.00310005f, -0.01600378f), // 34 LeftHandPinky1
        new Vector3(0.05087849f, -0.01331141f, -0.0177123f), // 35 LeftHandPinky2
        new Vector3(0.03070974f, 4e-08f, 0f), // 36 LeftHandPinky3
        new Vector3(0.01549672f, 0f, 1e-08f), // 37 LeftHandPinky4
        new Vector3(0.01944893f, -0.00157802f, 0.00057219f), // 38 LeftHandPinkyEnd
        new Vector3(-0.01380118f, 0.23180309f, 0.05214158f), // 39 RightShoulder
        new Vector3(-0.15037196f, 1.2e-07f, -0.05545604f), // 40 RightArm
        new Vector3(-0.28736639f, 2e-08f, -2.597e-05f), // 41 RightForeArm
        new Vector3(-0.27133619f, 0f, 2.613e-05f), // 42 RightHand
        new Vector3(-0.02274032f, -0.01383988f, 0.03163127f), // 43 RightHandThumb1
        new Vector3(-0.04011429f, -0.01827466f, 0.01640914f), // 44 RightHandThumb2
        new Vector3(-0.02794935f, -4e-08f, -3e-08f), // 45 RightHandThumb3
        new Vector3(-0.03183852f, 4e-08f, 1e-08f), // 46 RightHandThumbEnd
        new Vector3(-0.03253266f, -0.00520057f, 0.02282866f), // 47 RightHandIndex1
        new Vector3(-0.06341917f, 0.00012471f, 0.00178266f), // 48 RightHandIndex2
        new Vector3(-0.03654871f, -8e-08f, 0f), // 49 RightHandIndex3
        new Vector3(-0.02327586f, 0f, 1e-08f), // 50 RightHandIndex4
        new Vector3(-0.0276179f, -0.00180656f, -0.00113078f), // 51 RightHandIndexEnd
        new Vector3(-0.03168106f, 0.00246593f, 0.0100103f), // 52 RightHandMiddle1
        new Vector3(-0.06180828f, -0.00258836f, -0.01000895f), // 53 RightHandMiddle2
        new Vector3(-0.04348901f, 0f, 0f), // 54 RightHandMiddle3
        new Vector3(-0.0300024f, -4e-08f, -2e-08f), // 55 RightHandMiddle4
        new Vector3(-0.0230252f, -0.0029437f, -0.00031706f), // 56 RightHandMiddleEnd
        new Vector3(-0.0288569f, -0.00067952f, -0.00308858f), // 57 RightHandRing1
        new Vector3(-0.05854198f, -0.0048613f, -0.01373731f), // 58 RightHandRing2
        new Vector3(-0.0433881f, -4e-08f, 0f), // 59 RightHandRing3
        new Vector3(-0.02654903f, -4e-08f, 4e-08f), // 60 RightHandRing4
        new Vector3(-0.01933568f, 0.00077527f, -5.2e-07f), // 61 RightHandRingEnd
        new Vector3(-0.02866425f, -0.00342796f, -0.01584145f), // 62 RightHandPinky1
        new Vector3(-0.05091371f, -0.01332055f, -0.01772385f), // 63 RightHandPinky2
        new Vector3(-0.03062664f, -4e-08f, 1e-08f), // 64 RightHandPinky3
        new Vector3(-0.01546529f, 4e-08f, -2e-08f), // 65 RightHandPinky4
        new Vector3(-0.01945119f, -0.00157718f, 0.00057211f), // 66 RightHandPinkyEnd
        new Vector3(0.10043214f, -0.08434526f, 0.02595655f), // 67 LeftLeg
        new Vector3(-1e-08f, -0.43221752f, -0.00802913f), // 68 LeftShin
        new Vector3(1e-08f, -0.42155094f, -0.03481523f), // 69 LeftFoot
        new Vector3(0f, -0.05059472f, 0.13231529f), // 70 LeftToeBase
        new Vector3(-9.607e-05f, -0.01647619f, 0.06513017f), // 71 LeftToeEnd
        new Vector3(-0.10047278f, -0.0829526f, 0.02620317f), // 72 RightLeg
        new Vector3(1e-08f, -0.43362206f, -0.00805556f), // 73 RightShin
        new Vector3(2e-08f, -0.42117393f, -0.03478398f), // 74 RightFoot
        new Vector3(0f, -0.05079609f, 0.13284196f), // 75 RightToeBase
        new Vector3(9.532e-05f, -0.01634378f, 0.06460591f), // 76 RightToeEnd
    };

    // The 38 non-identity local rotation matrices from
    // kimodo/assets/skeletons/somaskel77/relaxed_hands_rest_pose.npy
    // (nv-tlabs/kimodo commit e1c219c, Apache-2.0,
    //  SHA-256 64a3828e0d1ef1f1de8228c74eba8040c0810d898169f1892d8997a213b2b64c).
    // All other 39 joints are the identity rotation.
    private static readonly (int Index, Mat3 Matrix)[] RelaxedHandsNonIdentityMatrices =
    {
        (15, new Mat3(0.980038047f, 0.104563214f, 0.169092134f, -0.100967579f, 0.994445205f, -0.0297477357f, -0.171263337f, 0.0120809842f, 0.98515147f)), // LeftHandThumb1
        (16, new Mat3(0.981817484f, 0.187479585f, -0.0297659673f, -0.189723268f, 0.974337637f, -0.121127382f, 0.00629313197f, 0.124572247f, 0.992190838f)), // LeftHandThumb2
        (17, new Mat3(0.988295615f, 1.19542364e-07f, 0.152551383f, 1.21702655e-07f, 1.00000036f, 1.12550969e-09f, -0.152551472f, -6.15643447e-09f, 0.988295794f)), // LeftHandThumb3
        (19, new Mat3(0.998532057f, 0.0302420799f, 0.0449367017f, -0.0321481898f, 0.998586953f, 0.0423220955f, -0.0435932837f, -0.0437047444f, 0.998093188f)), // LeftHandIndex1
        (20, new Mat3(0.981027722f, 0.182354569f, 0.0658145249f, -0.175871134f, 0.979948878f, -0.0936492607f, -0.0815721974f, 0.0802974999f, 0.993427753f)), // LeftHandIndex2
        (21, new Mat3(0.933730483f, 0.357976884f, -2.53958099e-08f, -0.357976735f, 0.933730781f, -8.66999699e-08f, 1.58779816e-08f, -4.31295355e-08f, 1.00000024f)), // LeftHandIndex3
        (22, new Mat3(0.931304753f, 0.358840168f, 0.0624921732f, -0.361720264f, 0.931295931f, 0.0429760329f, -0.0427771509f, -0.0626286045f, 0.997119963f)), // LeftHandIndex4
        (24, new Mat3(0.998952806f, 0.023269942f, 0.0393947065f, -0.0237627588f, 0.999644816f, 0.01209193f, -0.0390993059f, -0.0130155329f, 0.999150813f)), // LeftHandMiddle1
        (25, new Mat3(0.931421399f, 0.363816321f, -0.00959779415f, -0.363799542f, 0.929991603f, -0.0525933951f, -0.0102084046f, 0.0524781495f, 0.998570144f)), // LeftHandMiddle2
        (26, new Mat3(0.971046031f, 0.238892764f, -6.94211177e-09f, -0.238892615f, 0.971046269f, -8.68018262e-08f, 3.95570368e-08f, -5.62458666e-08f, 1.00000024f)), // LeftHandMiddle3
        (27, new Mat3(0.914336383f, 0.404951066f, 0.00195845612f, -0.40493232f, 0.914221287f, 0.0151563575f, 0.00434718141f, -0.014651184f, 0.999883473f)), // LeftHandMiddle4
        (29, new Mat3(0.999557257f, 0.00555747328f, 0.0292337481f, -0.00512938946f, 0.999879241f, -0.0146928094f, -0.0293118544f, 0.0145362271f, 0.99946481f)), // LeftHandRing1
        (30, new Mat3(0.969366252f, 0.245587811f, -0.00399815524f, -0.245614827f, 0.969108939f, -0.0224017017f, -0.00162690133f, 0.0226973519f, 0.999741256f)), // LeftHandRing2
        (31, new Mat3(0.826952577f, 0.56210649f, -0.0136403861f, -0.562249482f, 0.826892972f, -0.0111372313f, 0.00501888478f, 0.0168791674f, 0.999845088f)), // LeftHandRing3
        (32, new Mat3(0.939361453f, 0.342822284f, 0.00856061839f, -0.342515588f, 0.939162195f, -0.0256510787f, -0.0168335196f, 0.0211633854f, 0.999634445f)), // LeftHandRing4
        (34, new Mat3(0.99810338f, 0.0601280034f, 0.0132061001f, -0.0600042343f, 0.998152614f, -0.00956523512f, -0.0137568135f, 0.00875452347f, 0.99986732f)), // LeftHandPinky1
        (35, new Mat3(0.960137665f, 0.271275759f, -0.0674188733f, -0.274012774f, 0.961082757f, -0.0351796187f, 0.0552517958f, 0.052250769f, 0.997104645f)), // LeftHandPinky2
        (36, new Mat3(0.993886411f, 0.11040777f, 2.75410521e-08f, -0.110407598f, 0.993886709f, -7.91482506e-08f, 4.0943263e-08f, -5.93689862e-08f, 1.00000036f)), // LeftHandPinky3
        (37, new Mat3(0.948462844f, 0.304754108f, 0.0868523344f, -0.310434461f, 0.948600173f, 0.0615523048f, -0.0636297166f, -0.0853421539f, 0.994318187f)), // LeftHandPinky4
        (43, new Mat3(0.995033622f, -0.0340098105f, -0.0935496241f, 0.0389825962f, 0.99789387f, 0.0518531725f, 0.0915891454f, -0.0552425869f, 0.99426347f)), // RightHandThumb1
        (44, new Mat3(0.968988717f, -0.246587589f, 0.0159857403f, 0.246683732f, 0.96153307f, -0.120837778f, 0.0144263199f, 0.121033728f, 0.992543638f)), // RightHandThumb2
        (45, new Mat3(0.975570679f, -6.03239814e-09f, -0.219686002f, -1.47643284e-08f, 1.00000024f, -5.10433686e-08f, 0.219686046f, -7.59981305e-08f, 0.975570679f)), // RightHandThumb3
        (47, new Mat3(0.998995185f, -0.0273174755f, -0.0355327055f, 0.0290502738f, 0.998366594f, 0.0492025018f, 0.0341306664f, -0.0501854569f, 0.998156667f)), // RightHandIndex1
        (48, new Mat3(0.993958533f, -0.0884183943f, -0.0650287047f, 0.0822036713f, 0.992292881f, -0.0927253887f, 0.0727262124f, 0.0868194029f, 0.993566096f)), // RightHandIndex2
        (49, new Mat3(0.981558859f, -0.191160411f, 6.04059451e-08f, 0.191160351f, 0.981559098f, -7.54377183e-08f, 3.96932265e-08f, -9.05109232e-08f, 1.00000024f)), // RightHandIndex3
        (50, new Mat3(0.975672722f, -0.206324071f, -0.0741164237f, 0.209326938f, 0.977210402f, 0.0352504663f, 0.0651543885f, -0.049907662f, 0.996626556f)), // RightHandIndex4
        (52, new Mat3(0.999179542f, -0.0216602087f, -0.0342225283f, 0.0225346666f, 0.99942416f, 0.0253783315f, 0.0336532071f, -0.0261288676f, 0.999092102f)), // RightHandMiddle1
        (53, new Mat3(0.966775537f, -0.254221022f, 0.026775023f, 0.255435139f, 0.964794159f, -0.0626555532f, -0.00990395714f, 0.0674129575f, 0.997676134f)), // RightHandMiddle2
        (54, new Mat3(0.96899718f, -0.241734341f, -0.0510790087f, 0.245959818f, 0.963389397f, 0.106701344f, 0.0234156586f, -0.11595685f, 0.992978394f)), // RightHandMiddle3
        (55, new Mat3(0.941867471f, -0.335981876f, -0.00143538474f, 0.335975468f, 0.941800833f, 0.0114998762f, -0.00251184287f, -0.0113137886f, 0.999933004f)), // RightHandMiddle4
        (57, new Mat3(0.999633312f, -0.00614681421f, -0.0263743587f, 0.00615928927f, 0.999981284f, 0.000394881848f, 0.0263715275f, -0.000557339634f, 0.999652207f)), // RightHandRing1
        (58, new Mat3(0.936416447f, -0.342951328f, 0.0742211491f, 0.344956666f, 0.938487053f, -0.0157357771f, -0.0642589107f, 0.0403381549f, 0.997117817f)), // RightHandRing2
        (59, new Mat3(0.946721017f, -0.322055012f, 4.63642884e-08f, 0.322054923f, 0.946721315f, -6.12976194e-08f, 9.37278166e-09f, -8.99950834e-08f, 1.00000024f)), // RightHandRing3
        (60, new Mat3(0.982410729f, -0.186696887f, -0.00367467478f, 0.186545029f, 0.98211503f, -0.0255293474f, 0.00837524328f, 0.02439465f, 0.999667525f)), // RightHandRing4
        (62, new Mat3(0.998353839f, -0.0571586639f, 0.004752615f, 0.057106737f, 0.998314083f, 0.0104129873f, -0.0053397133f, -0.010124594f, 0.999934614f)), // RightHandPinky1
        (63, new Mat3(0.910737216f, -0.358457178f, 0.205100909f, 0.358506352f, 0.932743967f, 0.0382422656f, -0.205014735f, 0.0387011766f, 0.977993608f)), // RightHandPinky2
        (64, new Mat3(0.989868402f, -0.141988337f, 5.91832858e-08f, 0.141988233f, 0.989868641f, -6.62320048e-08f, 4.92725007e-08f, -7.9992283e-08f, 1.00000012f)), // RightHandPinky3
        (65, new Mat3(0.946796298f, -0.309046209f, -0.089818731f, 0.314939737f, 0.947157145f, 0.0608848333f, 0.0662562922f, -0.0859331861f, 0.994095504f)), // RightHandPinky4
    };

    // The 56 canonical joints of SOMA-77 in parents-before-children order:
    // 26 body joints (SOMA-30 without the 4 hand end markers) plus the 30 canonical VRM finger
    // joints mapped directly onto their 77-tree finger joints.
    private static readonly (int Soma77Index, HumanoidJoint Semantic, int CanonicalParent)[] CanonicalRows =
    {
        (0, HumanoidJoint.Hips, -1),
        (1, HumanoidJoint.Spine, 0),
        (2, HumanoidJoint.Chest, 1),
        (3, HumanoidJoint.UpperChest, 2),
        (4, HumanoidJoint.Neck1, 3),
        (5, HumanoidJoint.Neck2, 4),
        (6, HumanoidJoint.Head, 5),
        (8, HumanoidJoint.Jaw, 6),
        (9, HumanoidJoint.LeftEye, 6),
        (10, HumanoidJoint.RightEye, 6),
        (11, HumanoidJoint.LeftShoulder, 3),
        (12, HumanoidJoint.LeftUpperArm, 10),
        (13, HumanoidJoint.LeftLowerArm, 11),
        (14, HumanoidJoint.LeftHand, 12),
        (15, HumanoidJoint.LeftThumbMetacarpal, 13),
        (16, HumanoidJoint.LeftThumbProximal, 14),
        (17, HumanoidJoint.LeftThumbDistal, 15),
        (20, HumanoidJoint.LeftIndexProximal, 13),
        (21, HumanoidJoint.LeftIndexIntermediate, 17),
        (22, HumanoidJoint.LeftIndexDistal, 18),
        (25, HumanoidJoint.LeftMiddleProximal, 13),
        (26, HumanoidJoint.LeftMiddleIntermediate, 20),
        (27, HumanoidJoint.LeftMiddleDistal, 21),
        (30, HumanoidJoint.LeftRingProximal, 13),
        (31, HumanoidJoint.LeftRingIntermediate, 23),
        (32, HumanoidJoint.LeftRingDistal, 24),
        (35, HumanoidJoint.LeftLittleProximal, 13),
        (36, HumanoidJoint.LeftLittleIntermediate, 26),
        (37, HumanoidJoint.LeftLittleDistal, 27),
        (39, HumanoidJoint.RightShoulder, 3),
        (40, HumanoidJoint.RightUpperArm, 29),
        (41, HumanoidJoint.RightLowerArm, 30),
        (42, HumanoidJoint.RightHand, 31),
        (43, HumanoidJoint.RightThumbMetacarpal, 32),
        (44, HumanoidJoint.RightThumbProximal, 33),
        (45, HumanoidJoint.RightThumbDistal, 34),
        (48, HumanoidJoint.RightIndexProximal, 32),
        (49, HumanoidJoint.RightIndexIntermediate, 36),
        (50, HumanoidJoint.RightIndexDistal, 37),
        (53, HumanoidJoint.RightMiddleProximal, 32),
        (54, HumanoidJoint.RightMiddleIntermediate, 39),
        (55, HumanoidJoint.RightMiddleDistal, 40),
        (58, HumanoidJoint.RightRingProximal, 32),
        (59, HumanoidJoint.RightRingIntermediate, 42),
        (60, HumanoidJoint.RightRingDistal, 43),
        (63, HumanoidJoint.RightLittleProximal, 32),
        (64, HumanoidJoint.RightLittleIntermediate, 45),
        (65, HumanoidJoint.RightLittleDistal, 46),
        (67, HumanoidJoint.LeftUpperLeg, 0),
        (68, HumanoidJoint.LeftLowerLeg, 48),
        (69, HumanoidJoint.LeftFoot, 49),
        (70, HumanoidJoint.LeftToes, 50),
        (72, HumanoidJoint.RightUpperLeg, 0),
        (73, HumanoidJoint.RightLowerLeg, 52),
        (74, HumanoidJoint.RightFoot, 53),
        (75, HumanoidJoint.RightToes, 54),
    };

    private static readonly Vector3[] BvhRestPositions;
    private static readonly Quaternion[] RelaxedHandsLocalRotations;
    private static readonly (int Soma77Index, HumanoidJoint CanonicalJoint)[] FingerMappings;
    private static readonly (int Soma77Index, HumanoidJoint CanonicalJoint)[] CanonicalMappings;
    private static readonly int[] CanonicalSoma77Indices;
    private static readonly SkeletonDefinition CanonicalDefinition;
    private static readonly Skeleton CanonicalSkeleton;

    static Soma77Adapter()
    {
        var parents = KimodoSkeleton.Somaskel77ParentIndices;
        BvhRestPositions = new Vector3[JointCount];
        for (var i = 0; i < JointCount; i++)
        {
            var p = parents[i];
            BvhRestPositions[i] = p < 0 ? BvhRestLocalOffsets[i] : BvhRestPositions[p] + BvhRestLocalOffsets[i];
        }

        RelaxedHandsLocalRotations = new Quaternion[JointCount];
        for (var i = 0; i < JointCount; i++)
        {
            RelaxedHandsLocalRotations[i] = Quaternion.Identity;
        }

        foreach (var (index, matrix) in RelaxedHandsNonIdentityMatrices)
        {
            RelaxedHandsLocalRotations[index] = QuaternionMath.Normalize(matrix.ToQuaternion());
        }

        var fingers = new List<(int, HumanoidJoint)>(30);
        CanonicalMappings = new (int, HumanoidJoint)[CanonicalRows.Length];
        CanonicalSoma77Indices = new int[CanonicalRows.Length];
        var joints = new JointDefinition[CanonicalRows.Length];
        for (var i = 0; i < CanonicalRows.Length; i++)
        {
            var (soma77Index, semantic, parent) = CanonicalRows[i];
            CanonicalMappings[i] = (soma77Index, semantic);
            CanonicalSoma77Indices[i] = soma77Index;
            if (IsFingerSemantic(semantic))
            {
                fingers.Add((soma77Index, semantic));
            }

            var restLocalPosition = parent < 0
                ? BvhRestPositions[soma77Index]
                : BvhRestPositions[soma77Index] - BvhRestPositions[CanonicalRows[parent].Soma77Index];
            joints[i] = new JointDefinition(semantic, parent, restLocalPosition, Quaternion.Identity);
        }

        FingerMappings = fingers.ToArray();
        var height = BvhRestPositions[7].Y; // HeadEnd Y in the standard T-pose BVH (1.75894 m).
        CanonicalDefinition = new SkeletonDefinition(SkeletonName + " (standard T-pose)", joints, 0, height);
        CanonicalSkeleton = new Skeleton(CanonicalDefinition);
    }

    /// <summary>The 77 rest local offsets in metres from the Kimodo standard T-pose BVH.</summary>
    public static IReadOnlyList<Vector3> RestLocalOffsets => BvhRestLocalOffsets;

    /// <summary>The 77 rest world positions in metres from the Kimodo standard T-pose BVH.</summary>
    public static IReadOnlyList<Vector3> RestPositions => BvhRestPositions;

    /// <summary>
    /// The 77 T-pose-relative local rotations of Kimodo's <c>relaxed_hands_rest_pose.npy</c>
    /// template (38 finger curls, 39 identity joints).
    /// </summary>
    public static IReadOnlyList<Quaternion> RelaxedHandsTemplate => RelaxedHandsLocalRotations;

    /// <summary>The 30 articulated SOMA-77 finger joint indices mapped to canonical <see cref="HumanoidJoint"/> values.</summary>
    public static IReadOnlyList<(int Soma77Index, HumanoidJoint CanonicalJoint)> FingerJointMapping => FingerMappings;

    /// <summary>All 56 canonical SOMA-77 joint mappings (26 body joints + 30 finger joints).</summary>
    public static IReadOnlyList<(int Soma77Index, HumanoidJoint CanonicalJoint)> CanonicalJointMapping => CanonicalMappings;

    /// <summary>The canonical 56-joint SOMA-77 skeleton definition (standard 77-tree T-pose rest).</summary>
    public static SkeletonDefinition Definition => CanonicalDefinition;

    /// <summary>The canonical 56-joint SOMA-77 skeleton (standard 77-tree T-pose rest).</summary>
    public static Skeleton Skeleton => CanonicalSkeleton;

    /// <summary>
    /// Expands a SOMA-30 pose into a full 77-joint pose by Kimodo's
    /// <c>SOMASkeleton30.to_SOMASkeleton77</c> rule: starts from <see cref="RelaxedHandsTemplate"/>,
    /// overwrites the 30 named joint slots with the pose's T-pose-relative local rotations on the
    /// 30-joint tree, and runs forward kinematics on the 77-joint tree.
    /// </summary>
    public static Soma77Pose Expand(
        SomaPose somaPose,
        SomaRotationConvention convention = SomaAdapter.DefaultRotationConvention,
        SomaRestReference restReference = SomaAdapter.DefaultRestReference)
        => Expand(somaPose, RelaxedHandsLocalRotations, convention, restReference);

    /// <summary>
    /// Expands a SOMA-30 pose using an explicit 77-joint template of T-pose-relative local
    /// rotations (defaults to <see cref="RelaxedHandsTemplate"/> in the single-template overload).
    /// </summary>
    public static Soma77Pose Expand(
        SomaPose somaPose,
        IReadOnlyList<Quaternion> templateLocalRotations,
        SomaRotationConvention convention = SomaAdapter.DefaultRotationConvention,
        SomaRestReference restReference = SomaAdapter.DefaultRestReference)
    {
        Guard.NotNull(somaPose);
        Guard.NotNull(templateLocalRotations);
        if (templateLocalRotations.Count != JointCount)
        {
            throw new ArgumentException($"Expected {JointCount} template rotations, got {templateLocalRotations.Count}.", nameof(templateLocalRotations));
        }

        if (convention != SomaRotationConvention.Absolute && convention != SomaRotationConvention.TposeRelative)
        {
            throw new ArgumentOutOfRangeException(nameof(convention), convention, "Unknown SOMA rotation convention.");
        }

        var soma30 = SomaAdapter.GetSkeleton(restReference);
        var delta30 = new Quaternion[SomaPose.JointCount];
        for (var j = 0; j < SomaPose.JointCount; j++)
        {
            delta30[j] = convention == SomaRotationConvention.Absolute
                ? QuaternionMath.Delta(somaPose.GlobalRotations[j], soma30.RestWorldRotation(j))
                : QuaternionMath.Normalize(somaPose.GlobalRotations[j]);
        }

        return ExpandFromWorldDeltas(delta30, somaPose.Positions[0], soma30, templateLocalRotations);
    }

    /// <summary>
    /// Expands a canonical SOMA-30 <see cref="Pose"/> (on <see cref="SomaAdapter.GetSkeleton(SomaRestReference)"/>)
    /// into a full 77-joint pose using <see cref="RelaxedHandsTemplate"/>.
    /// </summary>
    public static Soma77Pose Expand(
        Pose canonicalSoma30Pose,
        SomaRestReference restReference = SomaAdapter.DefaultRestReference)
    {
        Guard.NotNull(canonicalSoma30Pose);
        var soma30 = SomaAdapter.GetSkeleton(restReference);
        var delta30 = soma30.WorldDeltas(canonicalSoma30Pose);
        return ExpandFromWorldDeltas(delta30, canonicalSoma30Pose.RootTranslation, soma30, RelaxedHandsLocalRotations);
    }

    /// <summary>
    /// Expands a whole 30-joint <see cref="SomaClip"/> into a <see cref="Soma77Clip"/> by
    /// expanding every frame with <see cref="Expand(SomaPose, SomaRotationConvention, SomaRestReference)"/>
    /// and expanding any 4-joint contact labels into 6-column SOMA-77 foot contacts
    /// (toe-end copies toe-base).
    /// </summary>
    public static Soma77Clip ExpandClip(SomaClip clip)
    {
        Guard.NotNull(clip);
        var frames = new Soma77Pose[clip.FrameCount];
        for (var i = 0; i < clip.FrameCount; i++)
        {
            frames[i] = Expand(clip.Frames[i], clip.RotationConvention, clip.RestReference);
        }

        IReadOnlyList<bool[]?>? contacts6 = null;
        if (clip.ContactLabelsPerFrame is not null)
        {
            var rows = new bool[]?[clip.FrameCount];
            for (var i = 0; i < clip.FrameCount; i++)
            {
                var label = clip.ContactLabelsPerFrame[i];
                rows[i] = label is null ? null : ExpandFootContacts(label);
            }

            contacts6 = rows;
        }

        return new Soma77Clip(
            clip.Name,
            clip.Fps,
            frames,
            clip.ContactLabelsPerFrame,
            contacts6,
            clip.Phases,
            clip.Captures,
            clip.RestReference,
            clip);
    }

    /// <summary>
    /// Expands 4-column SOMA-30 foot contacts (<c>[LeftFoot, LeftToeBase, RightFoot, RightToeBase]</c>)
    /// into 6-column SOMA-77 foot contacts (<c>[LeftFoot, LeftToeBase, LeftToeEnd, RightFoot,
    /// RightToeBase, RightToeEnd]</c>) by Kimodo's <c>output_to_SOMASkeleton77</c> rule: each toe
    /// end copies its toe base.
    /// </summary>
    public static bool[] ExpandFootContacts(ReadOnlySpan<bool> fourContacts)
    {
        if (fourContacts.Length != 4)
        {
            throw new ArgumentException($"Expected 4 foot contact values, got {fourContacts.Length}.", nameof(fourContacts));
        }

        return new[]
        {
            fourContacts[0],
            fourContacts[1],
            fourContacts[1],
            fourContacts[2],
            fourContacts[3],
            fourContacts[3],
        };
    }

    /// <summary>
    /// Expands a frame's planted canonical contact joints into 6-column SOMA-77 foot contacts
    /// (toe-end copies toe-base).
    /// </summary>
    public static bool[] ExpandFootContacts(IReadOnlyCollection<HumanoidJoint> planted)
    {
        Guard.NotNull(planted);
        var leftFoot = planted.Contains(HumanoidJoint.LeftFoot);
        var leftToe = planted.Contains(HumanoidJoint.LeftToes);
        var rightFoot = planted.Contains(HumanoidJoint.RightFoot);
        var rightToe = planted.Contains(HumanoidJoint.RightToes);
        return new[] { leftFoot, leftToe, leftToe, rightFoot, rightToe, rightToe };
    }

    /// <summary>
    /// Collapses a 77-joint pose back to a 30-joint <see cref="SomaPose"/> by Kimodo's
    /// <c>from_SOMASkeleton77</c> rule: takes each of the 30 named joints' local rotations from the
    /// 77-joint tree, composes them on the 30-joint tree, and computes 30-tree forward kinematics.
    /// This is the exact inverse of <see cref="Expand(SomaPose, SomaRotationConvention, SomaRestReference)"/>.
    /// </summary>
    public static SomaPose CollapseToSoma30(
        Soma77Pose pose77,
        SomaRotationConvention convention = SomaRotationConvention.TposeRelative,
        SomaRestReference restReference = SomaAdapter.DefaultRestReference)
    {
        Guard.NotNull(pose77);
        if (convention != SomaRotationConvention.Absolute && convention != SomaRotationConvention.TposeRelative)
        {
            throw new ArgumentOutOfRangeException(nameof(convention), convention, "Unknown SOMA rotation convention.");
        }

        var soma30 = SomaAdapter.GetSkeleton(restReference);
        var indices30 = KimodoSkeleton.Somaskel30Indices;
        var parents77 = KimodoSkeleton.Somaskel77ParentIndices;

        var delta30 = new Quaternion[SomaPose.JointCount];
        for (var j = 0; j < SomaPose.JointCount; j++)
        {
            var src = indices30[j];
            var p77 = parents77[src];
            var local = p77 < 0
                ? QuaternionMath.Normalize(pose77.GlobalRotations[src])
                : QuaternionMath.Multiply(QuaternionMath.Conjugate(pose77.GlobalRotations[p77]), pose77.GlobalRotations[src]);
            var p30 = soma30.ParentOf(j);
            delta30[j] = p30 < 0 ? local : QuaternionMath.Multiply(delta30[p30], local);
        }

        var absolute = new Quaternion[SomaPose.JointCount];
        for (var j = 0; j < SomaPose.JointCount; j++)
        {
            absolute[j] = QuaternionMath.Multiply(delta30[j], soma30.RestWorldRotation(j));
        }

        var canonical = soma30.LocalFromWorld(absolute, pose77.Positions[0]);
        var positions = soma30.JointPositions(canonical);
        return new SomaPose(positions, convention == SomaRotationConvention.Absolute ? absolute : delta30);
    }

    /// <summary>
    /// Decodes a <see cref="Soma77Pose"/> into a canonical <see cref="Pose"/> on
    /// <see cref="Skeleton"/> (56 joints: 26 body joints + 30 canonical finger joints).
    /// </summary>
    public static Pose Decode(Soma77Pose pose77) => Decode(pose77, out _);

    /// <summary>
    /// Decodes a <see cref="Soma77Pose"/> into a canonical <see cref="Pose"/> on
    /// <see cref="Skeleton"/> (56 joints: 26 body joints + 30 canonical finger joints).
    /// A non-finite input reports <see cref="DiagnosticCodes.SomaNonFinitePose"/> and returns the
    /// canonical rest pose.
    /// </summary>
    public static Pose Decode(Soma77Pose pose77, out IReadOnlyList<Diagnostic> diagnostics)
    {
        Guard.NotNull(pose77);
        var list = new List<Diagnostic>();
        if (!IsFinite(pose77))
        {
            list.Add(new Diagnostic(
                DiagnosticCodes.SomaNonFinitePose,
                DiagnosticSeverity.Error,
                "The SOMA-77 pose contains a non-finite rotation or root position; the rest pose is returned."));
            diagnostics = list;
            var rest = CanonicalSkeleton.RestPose();
            return rest.WithJointPositions(CanonicalSkeleton.JointPositions(rest));
        }

        var world = new Quaternion[CanonicalSkeleton.Count];
        for (var i = 0; i < CanonicalSkeleton.Count; i++)
        {
            world[i] = QuaternionMath.Normalize(pose77.GlobalRotations[CanonicalSoma77Indices[i]]);
        }

        var local = CanonicalSkeleton.LocalFromWorld(world, pose77.Positions[0]);
        diagnostics = list;
        return local.WithJointPositions(CanonicalSkeleton.JointPositions(local));
    }

    /// <summary>
    /// Computes 77-tree forward kinematics (global T-pose-relative rotations and model-space
    /// positions) from 77 T-pose-relative local rotations and a root position.
    /// </summary>
    public static Soma77Pose ForwardKinematics(Quaternion[] localRotations, Vector3 rootPosition)
    {
        Guard.NotNull(localRotations);
        if (localRotations.Length != JointCount)
        {
            throw new ArgumentException($"Expected {JointCount} local rotations, got {localRotations.Length}.", nameof(localRotations));
        }

        var parents = KimodoSkeleton.Somaskel77ParentIndices;
        var local = new Quaternion[JointCount];
        var global = new Quaternion[JointCount];
        var positions = new Vector3[JointCount];
        for (var j = 0; j < JointCount; j++)
        {
            local[j] = QuaternionMath.Normalize(localRotations[j]);
            var p = parents[j];
            if (p < 0)
            {
                global[j] = local[j];
                positions[j] = rootPosition;
            }
            else
            {
                global[j] = QuaternionMath.Multiply(global[p], local[j]);
                positions[j] = positions[p] + QuaternionMath.Rotate(BvhRestLocalOffsets[j], global[p]);
            }
        }

        return new Soma77Pose(positions, local, global);
    }

    private static Soma77Pose ExpandFromWorldDeltas(
        Quaternion[] delta30,
        Vector3 rootPosition,
        Skeleton soma30,
        IReadOnlyList<Quaternion> templateLocalRotations)
    {
        // 1. Start from the 77-joint template local rotations.
        var local77 = new Quaternion[JointCount];
        for (var j = 0; j < JointCount; j++)
        {
            local77[j] = QuaternionMath.Normalize(templateLocalRotations[j]);
        }

        // 2. Overwrite the 30 named joint slots with the pose's T-pose-relative local rotations
        //    on the 30-joint tree (Kimodo SOMASkeleton30.to_SOMASkeleton77).
        var indices30 = KimodoSkeleton.Somaskel30Indices;
        for (var j = 0; j < SomaPose.JointCount; j++)
        {
            var p30 = soma30.ParentOf(j);
            var local30 = p30 < 0
                ? delta30[j]
                : QuaternionMath.Multiply(QuaternionMath.Conjugate(delta30[p30]), delta30[j]);
            local77[indices30[j]] = QuaternionMath.Normalize(local30);
        }

        // 3. Forward kinematics on the 77-joint tree.
        return ForwardKinematics(local77, rootPosition);
    }

    private static bool IsFinite(Soma77Pose pose)
    {
        for (var j = 0; j < JointCount; j++)
        {
            var q = pose.GlobalRotations[j];
            if (!float.IsFinite(q.X) || !float.IsFinite(q.Y) || !float.IsFinite(q.Z) || !float.IsFinite(q.W))
            {
                return false;
            }
        }

        var root = pose.Positions[0];
        return float.IsFinite(root.X) && float.IsFinite(root.Y) && float.IsFinite(root.Z);
    }

    private static bool IsFingerSemantic(HumanoidJoint semantic)
        => semantic >= HumanoidJoint.LeftThumbMetacarpal && semantic <= HumanoidJoint.RightLittleDistal;
}
