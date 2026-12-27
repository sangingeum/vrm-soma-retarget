using System;
using System.IO;
using UnityEngine;

namespace UnityVisualCheck.Editor
{
    /// <summary>
    /// Draws the cloth debug overlay (<c>-vcDebugCloth on</c>) onto a rendered frame: the body
    /// collider capsules as wireframes, every cloth particle (pinned waistband points in yellow,
    /// free particles in light green) and a red marker where a skirt-surface sample is inside a
    /// body capsule. The overlay is projected with the frame's own camera and drawn on top of the
    /// rendered character (x-ray, no occlusion), so a penetration inside the body is visible.
    /// The committed editor assembly holds this drawing code and the plain
    /// <see cref="SkirtClothDebugFrame"/> data only; the local Obi rig fills the data.
    ///
    /// Colours: collider capsule wireframes cyan (0, 220, 255); free cloth particles light green
    /// (150, 255, 150); pinned waistband particles yellow (255, 224, 0), one pixel larger; red
    /// penetration markers (255, 32, 32), 3 px radius (4 px when the sample is deeper than
    /// 1 cm), drawn last on top.
    /// </summary>
    public static class ClothDebugOverlay
    {
        public static readonly Color32 ColliderColor = new Color32(0, 220, 255, 255);
        public static readonly Color32 FreeParticleColor = new Color32(150, 255, 150, 255);
        public static readonly Color32 PinnedParticleColor = new Color32(255, 224, 0, 255);
        public static readonly Color32 PenetrationColor = new Color32(255, 32, 32, 255);
        public static readonly Color32 BodyPenetrationColor = new Color32(255, 140, 0, 255);

        private const int CapsuleSides = 12;

        /// <summary>
        /// Annotates a copy of the rendered frame's pixels (the normal frame PNG is already
        /// written from the unannotated pixels), writes <c>debug-&lt;clip&gt;.png</c> into
        /// <paramref name="directory"/> and returns the numbers for the sequence report.
        /// </summary>
        public static SequenceClothDebugReport Draw(
            Color32[] pixels,
            int width,
            int height,
            Camera camera,
            SkirtClothDebugFrame frame,
            string directory,
            string clipName)
        {
            var fileName = "debug-" + Sanitise(clipName) + ".png";
            var report = new SequenceClothDebugReport
            {
                enabled = true,
                file = fileName,
                frame = frame.Frame,
                worstPenetrationM = frame.MaxPenetrationM,
                minClearanceM = frame.MinClearanceM,
                surfaceSamples = frame.SurfaceSamples,
                colliders = frame.ColliderHeads != null ? frame.ColliderHeads.Length : 0,
                particles = frame.ParticlePositions != null ? frame.ParticlePositions.Length : 0,
                markers = frame.MarkerPositions != null ? frame.MarkerPositions.Length : 0,
                bodyMarkers = frame.BodyMarkerPositions != null ? frame.BodyMarkerPositions.Length : 0,
            };

            var annotated = new Color32[pixels.Length];
            Array.Copy(pixels, annotated, pixels.Length);

            // 1. Body collider wireframes: the head and tail rings of each capsule and the
            //    longitudinal generatrices between them, projected with the frame camera.
            if (frame.ColliderHeads != null && frame.ColliderTails != null && frame.ColliderRadii != null)
            {
                var colliderCount = Mathf.Min(frame.ColliderHeads.Length, Mathf.Min(frame.ColliderTails.Length, frame.ColliderRadii.Length));
                for (var c = 0; c < colliderCount; c++)
                {
                    DrawCapsule(annotated, width, height, camera, frame.ColliderHeads[c], frame.ColliderTails[c], frame.ColliderRadii[c], ColliderColor);
                }
            }

            // 2. Cloth particles: free particles light green (1 px radius), pinned waistband
            //    particles yellow (2 px radius).
            if (frame.ParticlePositions != null)
            {
                var pinnedCount = 0;
                for (var i = 0; i < frame.ParticlePositions.Length; i++)
                {
                    if (!Project(camera, frame.ParticlePositions[i], width, height, out var px, out var py))
                    {
                        continue;
                    }

                    var pinned = frame.ParticlePinned != null && i < frame.ParticlePinned.Length && frame.ParticlePinned[i];
                    if (!Inside(px, py, width, height))
                    {
                        continue;
                    }

                    if (pinned)
                    {
                        pinnedCount++;
                        DrawDisc(annotated, width, height, px, py, 2, PinnedParticleColor);
                    }
                    else
                    {
                        DrawDisc(annotated, width, height, px, py, 1, FreeParticleColor);
                    }
                }

                report.pinnedParticles = pinnedCount;
            }

            // 3. Penetration markers: red, one per skirt-surface sample inside a capsule, drawn
            //    last so they sit on top of particles and wireframes.
            var markersInView = 0;
            if (frame.MarkerPositions != null)
            {
                for (var m = 0; m < frame.MarkerPositions.Length; m++)
                {
                    if (!Project(camera, frame.MarkerPositions[m], width, height, out var px, out var py))
                    {
                        continue;
                    }

                    if (!Inside(px, py, width, height))
                    {
                        continue;
                    }

                    markersInView++;
                    var depth = frame.MarkerDepths != null && m < frame.MarkerDepths.Length ? frame.MarkerDepths[m] : 0f;
                    DrawDisc(annotated, width, height, px, py, depth > 0.01f ? 4 : 3, PenetrationColor);
                }
            }

            report.markersInView = markersInView;

            // 4. Actual body-mesh penetration markers: orange, one per skirt-surface sample the
            //    body-mesh inside vote places inside the actual body mesh (T-001277), drawn after
            //    the red capsule markers so a capsule overlap that is not a real body penetration
            //    stays red only.
            var bodyMarkersInView = 0;
            if (frame.BodyMarkerPositions != null)
            {
                for (var m = 0; m < frame.BodyMarkerPositions.Length; m++)
                {
                    if (!Project(camera, frame.BodyMarkerPositions[m], width, height, out var px, out var py))
                    {
                        continue;
                    }

                    if (!Inside(px, py, width, height))
                    {
                        continue;
                    }

                    bodyMarkersInView++;
                    var depth = frame.BodyMarkerDepths != null && m < frame.BodyMarkerDepths.Length ? frame.BodyMarkerDepths[m] : 0f;
                    DrawDisc(annotated, width, height, px, py, depth > 0.01f ? 4 : 3, BodyPenetrationColor);
                }
            }

            report.bodyMarkersInView = bodyMarkersInView;
            var redPixels = 0;
            for (var i = 0; i < annotated.Length; i++)
            {
                var pixel = annotated[i];
                if (pixel.r == PenetrationColor.r && pixel.g == PenetrationColor.g && pixel.b == PenetrationColor.b)
                {
                    redPixels++;
                }
            }

            report.redPixels = redPixels;

            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.SetPixels32(annotated);
            texture.Apply();
            var bytes = texture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(texture);
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory, fileName), bytes);
            report.bytes = bytes.Length;
            return report;
        }

        private static void DrawCapsule(Color32[] pixels, int width, int height, Camera camera, Vector3 head, Vector3 tail, float radius, Color32 color)
        {
            if (radius <= 0f)
            {
                return;
            }

            var axis = tail - head;
            var length = axis.magnitude;
            Vector3 u;
            Vector3 v;
            if (length > 1e-5f)
            {
                var n = axis / length;
                var helper = Mathf.Abs(Vector3.Dot(n, Vector3.up)) < 0.9f ? Vector3.up : Vector3.right;
                u = Vector3.Cross(n, helper).normalized;
                v = Vector3.Cross(n, u);
            }
            else
            {
                u = Vector3.right;
                v = Vector3.forward;
            }

            var headRing = RingPoints(head, u, v, radius, CapsuleSides);
            var tailRing = RingPoints(tail, u, v, radius, CapsuleSides);
            for (var i = 0; i < CapsuleSides; i++)
            {
                var next = (i + 1) % CapsuleSides;
                DrawSegment(pixels, width, height, camera, headRing[i], headRing[next], color);
                DrawSegment(pixels, width, height, camera, tailRing[i], tailRing[next], color);
            }

            for (var i = 0; i < CapsuleSides; i += 3)
            {
                DrawSegment(pixels, width, height, camera, headRing[i], tailRing[i], color);
            }
        }

        private static Vector3[] RingPoints(Vector3 center, Vector3 u, Vector3 v, float radius, int sides)
        {
            var ring = new Vector3[sides];
            for (var i = 0; i < sides; i++)
            {
                var angle = 2f * Mathf.PI * i / sides;
                ring[i] = center + (u * Mathf.Cos(angle) + v * Mathf.Sin(angle)) * radius;
            }

            return ring;
        }

        private static void DrawSegment(Color32[] pixels, int width, int height, Camera camera, Vector3 a, Vector3 b, Color32 color)
        {
            if (!Project(camera, a, width, height, out var ax, out var ay)
                || !Project(camera, b, width, height, out var bx, out var by))
            {
                return;
            }

            DrawLine(pixels, width, height, ax, ay, bx, by, color);
        }

        private static bool Project(Camera camera, Vector3 world, int width, int height, out int x, out int y)
        {
            var viewport = camera.WorldToViewportPoint(world);
            x = Mathf.RoundToInt(viewport.x * (width - 1));
            y = Mathf.RoundToInt(viewport.y * (height - 1));
            return viewport.z > 0f;
        }

        private static bool Inside(int x, int y, int width, int height)
        {
            return x >= 0 && x < width && y >= 0 && y < height;
        }

        private static void DrawDisc(Color32[] pixels, int width, int height, int cx, int cy, int radius, Color32 color)
        {
            for (var y = cy - radius; y <= cy + radius; y++)
            {
                if (y < 0 || y >= height)
                {
                    continue;
                }

                for (var x = cx - radius; x <= cx + radius; x++)
                {
                    if (x < 0 || x >= width)
                    {
                        continue;
                    }

                    var dx = x - cx;
                    var dy = y - cy;
                    if (dx * dx + dy * dy <= radius * radius)
                    {
                        pixels[y * width + x] = color;
                    }
                }
            }
        }

        /// <summary>Bresenham line clipped to the image rectangle (Liang-Barsky pre-clip).</summary>
        private static void DrawLine(Color32[] pixels, int width, int height, int x0, int y0, int x1, int y1, Color32 color)
        {
            float ax = x0;
            float ay = y0;
            var dx = (float)(x1 - x0);
            var dy = (float)(y1 - y0);
            float t0 = 0f;
            float t1 = 1f;
            if (!ClipTest(-dx, ax, ref t0, ref t1)
                || !ClipTest(dx, (width - 1) - ax, ref t0, ref t1)
                || !ClipTest(-dy, ay, ref t0, ref t1)
                || !ClipTest(dy, (height - 1) - ay, ref t0, ref t1))
            {
                return;
            }

            var sx = Mathf.RoundToInt(ax + t0 * dx);
            var sy = Mathf.RoundToInt(ay + t0 * dy);
            var ex = Mathf.RoundToInt(ax + t1 * dx);
            var ey = Mathf.RoundToInt(ay + t1 * dy);
            var stepX = sx < ex ? 1 : -1;
            var stepY = sy < ey ? 1 : -1;
            var spanX = Mathf.Abs(ex - sx);
            var spanY = Mathf.Abs(ey - sy);
            var err = spanX - spanY;
            while (true)
            {
                if (Inside(sx, sy, width, height))
                {
                    pixels[sy * width + sx] = color;
                }

                if (sx == ex && sy == ey)
                {
                    break;
                }

                var e2 = 2 * err;
                if (e2 > -spanY)
                {
                    err -= spanY;
                    sx += stepX;
                }

                if (e2 < spanX)
                {
                    err += spanX;
                    sy += stepY;
                }
            }
        }

        private static bool ClipTest(float p, float q, ref float t0, ref float t1)
        {
            if (Mathf.Abs(p) < 1e-9f)
            {
                return q >= 0f;
            }

            var r = q / p;
            if (p < 0f)
            {
                if (r > t1)
                {
                    return false;
                }

                if (r > t0)
                {
                    t0 = r;
                }
            }
            else
            {
                if (r < t0)
                {
                    return false;
                }

                if (r < t1)
                {
                    t1 = r;
                }
            }

            return true;
        }

        private static string Sanitise(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "clip";
            }

            var chars = name.ToCharArray();
            for (var i = 0; i < chars.Length; i++)
            {
                var c = chars[i];
                if (!char.IsLetterOrDigit(c) && c != '_' && c != '-')
                {
                    chars[i] = '_';
                }
            }

            return new string(chars);
        }
    }
}
