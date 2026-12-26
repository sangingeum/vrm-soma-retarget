using System;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityVisualCheck.Editor
{
    /// <summary>
    /// A minimal render stage for the visual check: a camera, a key light, a ground plane at the
    /// measured ground (y = 0; the drawn plane sits 1 mm below it so a sole at y = 0 does not
    /// z-fight with it) and a fixed 1280 x 720 render target. The scene exists in memory only.
    /// The stage also carries a floor collision box (the <c>FloorCollider</c> object, top face at
    /// y = 0, 400 m square) for the local Obi cloth: it is the floor obstacle of every clip.
    /// </summary>
    public sealed class VisualCheckStage
    {
        public const int ImageWidth = 1280;
        public const int ImageHeight = 720;
        public const float DrawnGroundY = -0.001f;
        public const float VerticalFov = 30f;
        /// <summary>Floor collision box side length, metres (covers the whole studio floor).</summary>
        public const float FloorColliderSizeM = 400f;
        /// <summary>Floor collision box thickness, metres (top face sits on the ground plane y = 0).</summary>
        public const float FloorColliderThicknessM = 0.2f;

        private static readonly Color Background = new Color(0.13f, 0.14f, 0.17f, 1f);

        private RenderTexture _target;
        private Color32[] _reference;

        public Camera Camera { get; private set; }

        /// <summary>The floor box collider the cloth collides with: a 400 m square box whose top face sits at y = 0 (the measured ground plane).</summary>
        public BoxCollider FloorCollider { get; private set; }

        public int Width { get; private set; } = ImageWidth;

        public int Height { get; private set; } = ImageHeight;

        public static VisualCheckStage Create(int width = ImageWidth, int height = ImageHeight, float groundScale = 1.4f)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.58f, 0.59f, 0.62f);
            RenderSettings.fog = false;

            var key = new GameObject("KeyLight");
            var light = key.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1.0f, 0.99f, 0.96f);
            light.intensity = 1.15f;
            light.shadows = LightShadows.None;
            key.transform.rotation = Quaternion.Euler(35f, -35f, 0f);

            var fill = new GameObject("FillLight");
            var fillLight = fill.AddComponent<Light>();
            fillLight.type = LightType.Directional;
            fillLight.color = new Color(0.85f, 0.9f, 1.0f);
            fillLight.intensity = 0.35f;
            fillLight.shadows = LightShadows.None;
            fill.transform.rotation = Quaternion.Euler(15f, 145f, 0f);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0f, DrawnGroundY, 0.2f);
            ground.transform.localScale = new Vector3(groundScale, 1f, groundScale);
            var shader = Shader.Find("Standard");
            if (shader != null)
            {
                var material = new Material(shader);
                material.SetColor("_Color", new Color(0.30f, 0.33f, 0.36f));
                material.SetFloat("_Glossiness", 0.05f);
                material.SetFloat("_Metallic", 0f);
                ground.GetComponent<Renderer>().sharedMaterial = material;
                ground.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            var floorColliderObject = new GameObject("FloorCollider");
            floorColliderObject.transform.position = Vector3.zero;
            floorColliderObject.transform.rotation = Quaternion.identity;
            var floorCollider = floorColliderObject.AddComponent<BoxCollider>();
            floorCollider.size = new Vector3(FloorColliderSizeM, FloorColliderThicknessM, FloorColliderSizeM);
            // Top face on the measured ground plane y = 0 (the box extends downwards).
            floorCollider.center = new Vector3(0f, -0.5f * FloorColliderThicknessM, 0f);
            floorCollider.isTrigger = false;

            var cameraObject = new GameObject("VisualCheckCamera");
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Background;
            camera.fieldOfView = VerticalFov;
            // WorldToViewportPoint (the sequence renderer's frame-margin check) reads the camera
            // aspect, which otherwise defaults to the batch-mode screen aspect (4:3 against these
            // 16:9 render targets) and scaled every reported x offset by 4/3.
            camera.aspect = (float)width / height;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 100f;
            camera.allowMSAA = true;
            camera.transform.position = new Vector3(1f, 1f, 4f);
            camera.transform.LookAt(new Vector3(0f, 0.9f, 0f));

            var stage = new VisualCheckStage { Camera = camera, Width = width, Height = height, FloorCollider = floorCollider };
            stage._target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 4,
                name = "VisualCheckTarget",
            };
            stage._target.Create();
            return stage;
        }

        /// <summary>Places the camera so that <paramref name="unitySpaceBounds"/> is inside the frame.</summary>
        public void Frame(Bounds unitySpaceBounds)
        {
            var center = unitySpaceBounds.center;
            var direction = new Vector3(0.42f, 0.12f, 1f).normalized; // from the centre towards the camera
            var forward = -direction;
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            var up = Vector3.Cross(forward, right).normalized;
            var tanV = Mathf.Tan(VerticalFov * 0.5f * Mathf.Deg2Rad);
            var tanH = tanV * Width / Height;

            var distance = 1f;
            for (var i = 0; i < 8; i++)
            {
                var corner = center + Vector3.Scale(unitySpaceBounds.extents, new Vector3(
                    (i & 1) == 0 ? -1f : 1f,
                    (i & 2) == 0 ? -1f : 1f,
                    (i & 4) == 0 ? -1f : 1f));
                var rel = corner - center;
                var along = Vector3.Dot(rel, forward);
                var lateralV = Mathf.Abs(Vector3.Dot(rel, up));
                var lateralH = Mathf.Abs(Vector3.Dot(rel, right));
                distance = Mathf.Max(distance, lateralV / tanV - along, lateralH / tanH - along);
            }

            distance *= 1.06f;
            Camera.transform.position = center - forward * distance;
            Camera.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }

        /// <summary>Places the camera at <paramref name="position"/> looking at <paramref name="lookAt"/>.</summary>
        public void PlaceCamera(Vector3 position, Vector3 lookAt)
        {
            Camera.transform.position = position;
            Camera.transform.rotation = Quaternion.LookRotation(lookAt - position, Vector3.up);
        }

        /// <summary>
        /// Renders the stage without the character and keeps the pixels: every later capture is
        /// compared against this image, so the character's own pixels are counted without relying on
        /// a colour threshold against the ground.
        /// </summary>
        public void CaptureReference()
        {
            _reference = RenderToPixels();
        }

        /// <summary>Drops the character-free reference image.</summary>
        public void ClearReference()
        {
            _reference = null;
        }

        public RenderReport Render(string directory, string fileStem, string name, int frame, out Color32[] pixels)
        {
            pixels = RenderToPixels();
            var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            var bytes = texture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(texture);
            var fileName = fileStem + ".png";
            File.WriteAllBytes(Path.Combine(directory, fileName), bytes);

            var background = new Color32(
                (byte)Mathf.RoundToInt(Background.r * 255f),
                (byte)Mathf.RoundToInt(Background.g * 255f),
                (byte)Mathf.RoundToInt(Background.b * 255f),
                255);
            var nonBackground = 0;
            var characterPixels = 0;
            var magentaPixels = 0;
            var minX = Width;
            var maxX = -1;
            var minY = Height;
            var maxY = -1;
            for (var y = 0; y < Height; y++)
            {
                for (var x = 0; x < Width; x++)
                {
                    var index = y * Width + x;
                    var pixel = pixels[index];
                    if (Mathf.Abs(pixel.r - background.r) > 24
                        || Mathf.Abs(pixel.g - background.g) > 24
                        || Mathf.Abs(pixel.b - background.b) > 24)
                    {
                        nonBackground++;
                    }

                    // Missing-material magenta in the URP/built-in family.
                    if (pixel.r >= 200 && pixel.b >= 200 && pixel.g <= 80)
                    {
                        magentaPixels++;
                    }

                    if (_reference == null)
                    {
                        continue;
                    }

                    var reference = _reference[index];
                    var difference = Mathf.Abs(pixel.r - reference.r)
                        + Mathf.Abs(pixel.g - reference.g)
                        + Mathf.Abs(pixel.b - reference.b);
                    if (difference <= 30)
                    {
                        continue;
                    }

                    characterPixels++;
                    if (x < minX)
                    {
                        minX = x;
                    }

                    if (x > maxX)
                    {
                        maxX = x;
                    }

                    if (y < minY)
                    {
                        minY = y;
                    }

                    if (y > maxY)
                    {
                        maxY = y;
                    }
                }
            }

            var touchesBorder = characterPixels > 0
                && (minX <= 1 || minY <= 1 || maxX >= Width - 2 || maxY >= Height - 2);
            return new RenderReport
            {
                name = name,
                frame = frame,
                file = fileName,
                bytes = bytes.Length,
                nonBackgroundFraction = nonBackground / (float)(Width * Height),
                characterPixels = characterPixels,
                characterFraction = characterPixels / (float)(Width * Height),
                characterMinX = characterPixels > 0 ? minX : -1,
                characterMaxX = characterPixels > 0 ? maxX : -1,
                characterMinY = characterPixels > 0 ? minY : -1,
                characterMaxY = characterPixels > 0 ? maxY : -1,
                touchesBorder = touchesBorder,
                magentaPixels = magentaPixels,
            };
        }

        private Color32[] RenderToPixels()
        {
            Camera.targetTexture = _target;
            Camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = _target;
            var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            Camera.targetTexture = null;
            var pixels = texture.GetPixels32();
            UnityEngine.Object.DestroyImmediate(texture);
            return pixels;
        }
    }
}
