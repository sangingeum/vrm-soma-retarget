using System;

namespace UnityVisualCheck.Editor
{
    [Serializable]
    public class RenderReport
    {
        public string name;
        public int frame;
        public string file;
        public int bytes;
        public float nonBackgroundFraction;
        public int characterPixels;
        public float characterFraction;
        public int characterMinX;
        public int characterMaxX;
        public int characterMinY;
        public int characterMaxY;
        public bool touchesBorder;
        public int magentaPixels;
    }

    [Serializable]
    public class FootSample
    {
        public int frame;
        public string joint;
        public string phase;
        public bool plantedBySource;
        public float y;
        public float restY;
        public float gap;
        public float speed;
        public string state;
    }

    [Serializable]
    public class FootSummary
    {
        public string joint;
        public int plantedFrames;
        public float plantedGapAbsMax;
        public int plantedGapAbsMaxFrame;
        public float minGap;
        public int minGapFrame;
        public float maxGap;
        public int maxGapFrame;
    }

    [Serializable]
    public class CharacterReport
    {
        public string character;
        public string vrm;
        public string vrmVersion;
        public string vrma;
        public int jointCount;
        public int jointsFound;
        public int missingJoints;
        public string[] missingJointNames;
        public float expectedHeightM;
        public float expectedHipHeightM;
        public float expectedRootScale;
        public float unityHipsRestY;
        public float[] unityRestP;
        public float[] unityRestR;
        public float restPositionVsCanonicalMaxM;
        public float restRotationVsCanonicalMaxDeg;
        public int skinnedMeshRenderers;
        public int skinnedVertices;

        // Joint positions: Unity world positions of the humanoid bones against the library FK.
        public float jointMaxDiffM;
        public float jointMeanDiffM;
        public int jointMaxDiffFrame;
        public string jointMaxDiffJoint;
        public float[] jointPerFrameMaxDiffM;
        public int[] jointPerJointMaxFrame;
        public float[] jointPerJointMaxDiffM;

        // Pose: the applied rotations against the exported ones, and against the loaded rest pose.
        public float poseMaxDeltaAngleDeg;
        public float poseMeanDeltaAngleDeg;
        public int poseWorstFrame;
        public string poseWorstJoint;
        public float[] poseRestDeviationPerFrameDeg;
        public string[] captureNames;
        public int[] captureFrames;
        public float[] captureRestDeviationDeg;
        public string[] captureRestDeviationJoint;

        // Foot contact.
        public FootSample[] feet;
        public FootSummary[] footSummary;

        // Skinned mesh against the ground plane y = 0.
        public float meshRestMinY;
        public float meshMinY;
        public int meshMinYFrame;
        public float[] meshMinYPerFrame;
        public int meshPenetratingFrames;
        public int meshFramesBelowOneMillimetre;
        public float meshPenetrationMaxAbs;

        public RenderReport[] renders;
        public string[] notes;
    }

    [Serializable]
    public class VisualCheckReport
    {
        public string kind;
        public string unityVersion;
        public string platform;
        public string graphicsDeviceName;
        public string graphicsDeviceType;
        public string graphicsDeviceVersion;
        public string vrmPackage;
        public string gltfPackage;
        public string adapter;
        public int imageWidth;
        public int imageHeight;
        public string camera;
        public string groundPlane;
        public string meshMeasure;
        public string clipName;
        public float fps;
        public int frameCount;
        public string jointSpace;
        public string contactRule;
        public CharacterReport[] characters;
        public string[] failures;
    }
}
