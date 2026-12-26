using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityVisualCheck.Editor
{
    [Serializable]
    public class PropBoxSpec
    {
        public string name;
        public float[] size;
        public float[] position;
        public float[] rotation;
        public int visibleFrom;
        public int visibleTo;
        public float[] color;
    }

    [Serializable]
    public class PropSpec
    {
        public string clip;
        public string description;
        public string units;
        public PropBoxSpec[] props;

        public static PropSpec Load(string path) => JsonUtility.FromJson<PropSpec>(File.ReadAllText(path));
    }

    public sealed class PropInstance
    {
        public string Name;
        public int VisibleFrom;
        public int VisibleTo;
        public GameObject Object;
        public Renderer Renderer;
        public int FramesVisible;
        public float MinViewportMargin = 1f;
        public int MinViewportMarginFrame = -1;
    }

    /// <summary>
    /// Builds the simple primitive props of a demo clip (the <c>*.props.json</c> next to the clip in
    /// <c>tools/visual-clip-generator/demo-clips</c>). Spec boxes are in the clip's model space
    /// (glTF right-handed, +Y up, +Z forward, metres): the retargeted clip of a character puts the
    /// root at <c>restHip + rootScale * clipOffset</c>, so a box sits at
    /// <c>rootScale * (position.x, position.y, position.z)</c> offset by the character's rest hips
    /// in x and z, with size scaled by <c>rootScale</c>; x is mirrored into Unity's left-handed
    /// world and the yaw changes sign with it. Only the yaw component of <c>rotation</c> is used.
    /// Each box keeps its cube <c>BoxCollider</c> (the local Obi cloth rig mirrors it into an
    /// <c>ObiCollider</c> so the skirt collides with the prop); the renderer itself still neither
    /// simulates nor asserts contact with the character.
    /// </summary>
    public static class Props
    {
        public static List<PropInstance> Build(PropSpec spec, ExpectedClipData expected, List<Material> createdMaterials)
        {
            var instances = new List<PropInstance>();
            if (spec == null || spec.props == null || spec.props.Length == 0)
            {
                return instances;
            }

            var hips = expected.IndexOfJoint("hips");
            if (hips < 0 || expected.restP == null || expected.restP.Length < (hips + 1) * 3)
            {
                throw new InvalidDataException("the expected data has no rest hips position for the prop placement");
            }

            var restHipX = expected.restP[hips * 3];
            var restHipZ = expected.restP[hips * 3 + 2];
            var scale = expected.rootScale;
            var shader = Shader.Find("Standard");
            if (shader == null)
            {
                throw new InvalidOperationException("the Standard shader is not available for the prop materials");
            }

            foreach (var box in spec.props)
            {
                CheckBox(box);
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Prop_" + box.name;
                // Keep the cube's BoxCollider: it is the prop's collision shape for the cloth (the
                // local Obi rig reads it through ClothObstacle); the visual check itself uses no
                // physics on the props.
                var collider = go.GetComponent<BoxCollider>();
                if (collider != null)
                {
                    collider.isTrigger = false;
                    collider.enabled = true;
                }

                go.transform.position = new Vector3(
                    -(restHipX + scale * box.position[0]),
                    scale * box.position[1],
                    restHipZ + scale * box.position[2]);
                go.transform.localScale = new Vector3(scale * box.size[0], scale * box.size[1], scale * box.size[2]);
                go.transform.rotation = Quaternion.Euler(0f, -box.rotation[1], 0f);

                var material = new Material(shader) { name = "Prop_" + box.name };
                material.SetColor("_Color", new Color(box.color[0], box.color[1], box.color[2], 1f));
                material.SetFloat("_Glossiness", 0.10f);
                material.SetFloat("_Metallic", 0f);
                createdMaterials.Add(material);

                var renderer = go.GetComponent<Renderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
                go.SetActive(false);

                instances.Add(new PropInstance
                {
                    Name = box.name,
                    VisibleFrom = box.visibleFrom,
                    VisibleTo = box.visibleTo,
                    Object = go,
                    Renderer = renderer,
                });
            }

            return instances;
        }

        private static void CheckBox(PropBoxSpec box)
        {
            if (box == null || string.IsNullOrEmpty(box.name))
            {
                throw new InvalidDataException("a prop box has no name");
            }

            if (box.size == null || box.size.Length != 3 || box.size[0] <= 0f || box.size[1] <= 0f || box.size[2] <= 0f)
            {
                throw new InvalidDataException("prop " + box.name + " needs a size array of three positive metres");
            }

            if (box.position == null || box.position.Length != 3)
            {
                throw new InvalidDataException("prop " + box.name + " needs a position array of three metres");
            }

            if (box.rotation == null || box.rotation.Length != 3 || box.rotation[0] != 0f || box.rotation[2] != 0f)
            {
                throw new InvalidDataException("prop " + box.name + " needs a rotation array of three Euler degrees and only yaw (index 1) is supported");
            }

            if (box.color == null || box.color.Length != 3)
            {
                throw new InvalidDataException("prop " + box.name + " needs a colour array of three RGB values");
            }

            if (box.visibleFrom > box.visibleTo)
            {
                throw new InvalidDataException("prop " + box.name + " has visibleFrom after visibleTo");
            }
        }
    }

    /// <summary>
    /// Collects the scene's solid cloth obstacles for the local Obi skirt rig: one per prop box
    /// (its cube <c>BoxCollider</c>, present on the box's visible frame range) and the studio floor
    /// box (always present). Every solid object of the demo scene is in this list: the prop boxes of
    /// the clip's <c>*.props.json</c> and the floor; the stage's camera and lights are not solid.
    /// </summary>
    public static class ClothObstacles
    {
        public const string FloorName = "floor";

        public static List<ClothObstacle> Collect(IEnumerable<PropInstance> props, BoxCollider floor)
        {
            var obstacles = new List<ClothObstacle>();
            if (props != null)
            {
                foreach (var prop in props)
                {
                    var box = prop.Object != null ? prop.Object.GetComponent<BoxCollider>() : null;
                    if (box == null)
                    {
                        throw new InvalidDataException("prop " + prop.Name + " has no BoxCollider for the cloth obstacle");
                    }

                    obstacles.Add(new ClothObstacle
                    {
                        Name = prop.Name,
                        Box = box,
                        VisibleFrom = prop.VisibleFrom,
                        VisibleTo = prop.VisibleTo,
                    });
                }
            }

            if (floor == null)
            {
                throw new InvalidOperationException("the stage has no floor BoxCollider for the cloth obstacle");
            }

            obstacles.Add(new ClothObstacle
            {
                Name = FloorName,
                Box = floor,
                AlwaysVisible = true,
            });
            return obstacles;
        }
    }
}
