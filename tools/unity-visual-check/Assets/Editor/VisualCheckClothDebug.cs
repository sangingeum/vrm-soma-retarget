using System;
using System.Collections.Generic;
using System.Globalization;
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
        public static readonly Color32 SkinGeometryColor = new Color32(90, 180, 255, 255);
        public static readonly Color32 ClothingGeometryColor = new Color32(255, 90, 255, 255);
        public static readonly Color32 SkinWorstColor = new Color32(255, 255, 255, 255);

        /// <summary>spatial skin-penetration diagnostic region colours, in the report's region order: pelvis, abdomen, chest, upper legs, lower legs, arms, other/unclassified.</summary>
        public static readonly Color32[] RegionColors =
        {
            new Color32(255, 84, 84, 255),
            new Color32(255, 172, 64, 255),
            new Color32(232, 224, 64, 255),
            new Color32(96, 232, 96, 255),
            new Color32(0, 210, 154, 255),
            new Color32(154, 132, 255, 255),
            new Color32(242, 242, 242, 255),
        };

        private static readonly string[] RegionLabels = { "PELVIS", "ABDOMEN", "CHEST", "UPPER LEGS", "LOWER LEGS", "ARMS", "OTHER/UNCLASSIFIED" };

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
            // longitudinal generatrices between them, projected with the frame camera.
            if (frame.ColliderHeads != null && frame.ColliderTails != null && frame.ColliderRadii != null)
            {
                var colliderCount = Mathf.Min(frame.ColliderHeads.Length, Mathf.Min(frame.ColliderTails.Length, frame.ColliderRadii.Length));
                for (var c = 0; c < colliderCount; c++)
                {
                    DrawCapsule(annotated, width, height, camera, frame.ColliderHeads[c], frame.ColliderTails[c], frame.ColliderRadii[c], ColliderColor);
                }
            }

            // 2. Cloth particles: free particles light green (1 px radius), pinned waistband
            // particles yellow (2 px radius).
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
            // last so they sit on top of particles and wireframes.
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
            // body-mesh inside vote places inside the actual body mesh, drawn after
            // the red capsule markers so a capsule overlap that is not a real body penetration
            // stays red only.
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

        /// <summary>
        /// spatial skin-penetration diagnostic penetration diagnostics overlay: writes
        /// <c>penetration-&lt;clip&gt;-f&lt;frame&gt;.png</c> into <paramref name="directory"/>: the eleven
        /// capsules cyan (the worst skin sample's nearest capsule white), cloth particles, the
        /// body-mesh boundary edges of the skin layer (blue) and of the clothing layer (magenta),
        /// clothing-penetration markers as magenta rings, skin-penetration markers as
        /// region-coloured filled discs (a white ring marks a sample outside all capsules, i.e.
        /// missing coverage), the worst skin sample's nearest skin triangle and marker in white,
        /// and text with the clip name, frame, counts and the region legend. The existing
        /// <see cref="Draw"/> path is unchanged and is still used without diagnostics.
        /// </summary>
        public static string DrawDiagnostic(
            Color32[] pixels,
            int width,
            int height,
            Camera camera,
            SkirtClothDebugFrame frame,
            string directory,
            string clipName,
            int frameNumber)
        {
            var annotated = new Color32[pixels.Length];
            Array.Copy(pixels, annotated, pixels.Length);

            if (frame.ColliderHeads != null && frame.ColliderTails != null && frame.ColliderRadii != null)
            {
                var colliderCount = Mathf.Min(frame.ColliderHeads.Length, Mathf.Min(frame.ColliderTails.Length, frame.ColliderRadii.Length));
                for (var c = 0; c < colliderCount; c++)
                {
                    var isWorst = frame.ColliderNames != null && c < frame.ColliderNames.Length
                        && !string.IsNullOrEmpty(frame.SkinWorstCapsule) && frame.ColliderNames[c] == frame.SkinWorstCapsule;
                    DrawCapsule(annotated, width, height, camera, frame.ColliderHeads[c], frame.ColliderTails[c], frame.ColliderRadii[c], isWorst ? SkinWorstColor : ColliderColor);
                }
            }

            if (frame.ParticlePositions != null)
            {
                for (var i = 0; i < frame.ParticlePositions.Length; i++)
                {
                    if (!Project(camera, frame.ParticlePositions[i], width, height, out var px, out var py) || !Inside(px, py, width, height))
                    {
                        continue;
                    }

                    var pinned = frame.ParticlePinned != null && i < frame.ParticlePinned.Length && frame.ParticlePinned[i];
                    DrawDisc(annotated, width, height, px, py, pinned ? 2 : 1, pinned ? PinnedParticleColor : FreeParticleColor);
                }
            }

            DrawSegments(annotated, width, height, camera, frame.ClothBoundarySegments, ClothingGeometryColor);
            DrawSegments(annotated, width, height, camera, frame.SkinBoundarySegments, SkinGeometryColor);

            if (frame.ClothMarkerPositions != null)
            {
                for (var m = 0; m < frame.ClothMarkerPositions.Length; m++)
                {
                    if (!Project(camera, frame.ClothMarkerPositions[m], width, height, out var px, out var py) || !Inside(px, py, width, height))
                    {
                        continue;
                    }

                    var depth = frame.ClothMarkerDepths != null && m < frame.ClothMarkerDepths.Length ? frame.ClothMarkerDepths[m] : 0f;
                    DrawRing(annotated, width, height, px, py, depth > 0.01f ? 3 : 2, ClothingGeometryColor);
                }
            }

            var skinCount = 0;
            var outsideCount = 0;
            var regionCounts = new int[7];
            var worstIndex = -1;
            var worstDepth = -1f;
            if (frame.SkinMarkerPositions != null)
            {
                for (var m = 0; m < frame.SkinMarkerPositions.Length; m++)
                {
                    var depth = frame.SkinMarkerDepths != null && m < frame.SkinMarkerDepths.Length ? frame.SkinMarkerDepths[m] : 0f;
                    if (depth > worstDepth)
                    {
                        worstDepth = depth;
                        worstIndex = m;
                    }
                }

                for (var m = 0; m < frame.SkinMarkerPositions.Length; m++)
                {
                    skinCount++;
                    var regionName = frame.SkinMarkerRegions != null && m < frame.SkinMarkerRegions.Length ? frame.SkinMarkerRegions[m] : string.Empty;
                    var region = RegionIndex(regionName);
                    regionCounts[region]++;
                    var outside = frame.SkinMarkerOutsideAllCapsules != null && m < frame.SkinMarkerOutsideAllCapsules.Length && frame.SkinMarkerOutsideAllCapsules[m];
                    if (outside)
                    {
                        outsideCount++;
                    }

                    if (!Project(camera, frame.SkinMarkerPositions[m], width, height, out var px, out var py) || !Inside(px, py, width, height))
                    {
                        continue;
                    }

                    var depth = frame.SkinMarkerDepths != null && m < frame.SkinMarkerDepths.Length ? frame.SkinMarkerDepths[m] : 0f;
                    DrawDisc(annotated, width, height, px, py, depth > 0.01f ? 4 : 3, RegionColors[region]);
                    if (outside)
                    {
                        DrawRing(annotated, width, height, px, py, depth > 0.01f ? 7 : 6, SkinWorstColor);
                    }
                }
            }

            if (frame.SkinWorstTriangle != null && frame.SkinWorstTriangle.Length == 3)
            {
                DrawSegment(annotated, width, height, camera, frame.SkinWorstTriangle[0], frame.SkinWorstTriangle[1], SkinWorstColor);
                DrawSegment(annotated, width, height, camera, frame.SkinWorstTriangle[1], frame.SkinWorstTriangle[2], SkinWorstColor);
                DrawSegment(annotated, width, height, camera, frame.SkinWorstTriangle[2], frame.SkinWorstTriangle[0], SkinWorstColor);
            }

            if (worstIndex >= 0 && frame.SkinMarkerPositions != null
                && Project(camera, frame.SkinMarkerPositions[worstIndex], width, height, out var worstX, out var worstY)
                && Inside(worstX, worstY, width, height))
            {
                DrawRing(annotated, width, height, worstX, worstY, 8, SkinWorstColor);
            }

            var title = Sanitise(clipName).ToUpperInvariant() + " FRAME " + frameNumber.ToString(CultureInfo.InvariantCulture);
            var line1 = "SKIN PENETRATION SAMPLES " + skinCount.ToString(CultureInfo.InvariantCulture)
                + " WORST " + frame.SkinWorstDepthM.ToString("0.0000", CultureInfo.InvariantCulture) + " M "
                + (string.IsNullOrEmpty(frame.SkinWorstRegion) ? "-" : frame.SkinWorstRegion.ToUpperInvariant())
                + " CAPSULE " + (string.IsNullOrEmpty(frame.SkinWorstCapsule) ? "-" : frame.SkinWorstCapsule.ToUpperInvariant());
            var line2 = "COVERAGE " + outsideCount.ToString(CultureInfo.InvariantCulture) + " OUTSIDE ALL CAPSULES (WHITE RING) "
                + (skinCount - outsideCount).ToString(CultureInfo.InvariantCulture) + " INSIDE A CAPSULE (SOLVER)"
                + " CLOTHING MARKERS " + (frame.ClothMarkerPositions != null ? frame.ClothMarkerPositions.Length : 0).ToString(CultureInfo.InvariantCulture);
            var line3 = "REGION SWATCHES:";
            var line4 = "CAPSULES CYAN SKIN BOUNDARY BLUE CLOTHING BOUNDARY MAGENTA CLOTHING MARKERS MAGENTA RINGS WORST TRIANGLE WHITE";
            const int scale = 2;
            var x0 = 16;
            var lineStep = 7 * scale + 6;
            var y0 = height - 16 - lineStep * 5;
            var textColor = new Color32(235, 235, 235, 255);
            DrawText(annotated, width, height, x0, y0, scale, title, SkinWorstColor);
            DrawText(annotated, width, height, x0, y0 + lineStep, scale, line1, textColor);
            DrawText(annotated, width, height, x0, y0 + lineStep * 2, scale, line2, textColor);
            DrawText(annotated, width, height, x0, y0 + lineStep * 3, scale, line3, textColor);
            var swatchX = x0 + (line3.Length + 1) * 6 * scale;
            for (var r = 0; r < 7; r++)
            {
                DrawRect(annotated, width, height, swatchX, y0 + lineStep * 3, 5 * scale, 7 * scale, RegionColors[r]);
                var label = RegionLabels[r] + " " + regionCounts[r].ToString(CultureInfo.InvariantCulture);
                DrawText(annotated, width, height, swatchX + 7 * scale, y0 + lineStep * 3, scale, label, textColor);
                swatchX += (7 + label.Length + 1) * 6 * scale;
            }

            DrawText(annotated, width, height, x0, y0 + lineStep * 4, scale, line4, textColor);

            var fileName = "penetration-" + Sanitise(clipName) + "-f" + frameNumber.ToString("0000", CultureInfo.InvariantCulture) + ".png";
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            texture.SetPixels32(annotated);
            texture.Apply();
            var bytes = texture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(texture);
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory, fileName), bytes);
            return fileName;
        }

        private static int RegionIndex(string region)
        {
            switch (region)
            {
                case "pelvis": return 0;
                case "abdomen": return 1;
                case "chest": return 2;
                case "upper legs": return 3;
                case "lower legs": return 4;
                case "arms": return 5;
                default: return 6;
            }
        }

        private static void DrawSegments(Color32[] pixels, int width, int height, Camera camera, Vector3[] segments, Color32 color)
        {
            if (segments == null)
            {
                return;
            }

            for (var i = 0; i + 1 < segments.Length; i += 2)
            {
                DrawSegment(pixels, width, height, camera, segments[i], segments[i + 1], color);
            }
        }

        private static void DrawRing(Color32[] pixels, int width, int height, int cx, int cy, int radius, Color32 color)
        {
            var inner = radius - 1;
            var innerSquared = inner * inner;
            var outerSquared = radius * radius;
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
                    var distanceSquared = dx * dx + dy * dy;
                    if (distanceSquared <= outerSquared && distanceSquared >= innerSquared)
                    {
                        pixels[y * width + x] = color;
                    }
                }
            }
        }

        private static void DrawRect(Color32[] pixels, int width, int height, int x, int y, int w, int h, Color32 color)
        {
            for (var yy = y; yy < y + h; yy++)
            {
                if (yy < 0 || yy >= height)
                {
                    continue;
                }

                for (var xx = x; xx < x + w; xx++)
                {
                    if (xx < 0 || xx >= width)
                    {
                        continue;
                    }

                    pixels[yy * width + xx] = color;
                }
            }
        }

        private static readonly Dictionary<char, string> Font = new Dictionary<char, string>
        {
            { 'A', "01110/10001/10001/11111/10001/10001/10001" },
            { 'B', "11110/10001/10001/11110/10001/10001/11110" },
            { 'C', "01110/10001/10000/10000/10000/10001/01110" },
            { 'D', "11110/10001/10001/10001/10001/10001/11110" },
            { 'E', "11111/10000/10000/11110/10000/10000/11111" },
            { 'F', "11111/10000/10000/11110/10000/10000/10000" },
            { 'G', "01110/10001/10000/10111/10001/10001/01111" },
            { 'H', "10001/10001/10001/11111/10001/10001/10001" },
            { 'I', "11111/00100/00100/00100/00100/00100/11111" },
            { 'J', "00111/00010/00010/00010/00010/10010/01100" },
            { 'K', "10001/10010/10100/11000/10100/10010/10001" },
            { 'L', "10000/10000/10000/10000/10000/10000/11111" },
            { 'M', "10001/11011/10101/10101/10001/10001/10001" },
            { 'N', "10001/11001/10101/10011/10001/10001/10001" },
            { 'O', "01110/10001/10001/10001/10001/10001/01110" },
            { 'P', "11110/10001/10001/11110/10000/10000/10000" },
            { 'Q', "01110/10001/10001/10001/10101/10010/01101" },
            { 'R', "11110/10001/10001/11110/10100/10010/10001" },
            { 'S', "01111/10000/10000/01110/00001/00001/11110" },
            { 'T', "11111/00100/00100/00100/00100/00100/00100" },
            { 'U', "10001/10001/10001/10001/10001/10001/01110" },
            { 'V', "10001/10001/10001/10001/10001/01010/00100" },
            { 'W', "10001/10001/10001/10101/10101/10101/01010" },
            { 'X', "10001/10001/01010/00100/01010/10001/10001" },
            { 'Y', "10001/10001/01010/00100/00100/00100/00100" },
            { 'Z', "11111/00001/00010/00100/01000/10000/11111" },
            { '0', "01110/10001/10011/10101/11001/10001/01110" },
            { '1', "00100/01100/00100/00100/00100/00100/01110" },
            { '2', "01110/10001/00001/00010/00100/01000/11111" },
            { '3', "11110/00001/00001/01110/00001/00001/11110" },
            { '4', "00010/00110/01010/10010/11111/00010/00010" },
            { '5', "11111/10000/11110/00001/00001/10001/01110" },
            { '6', "00110/01000/10000/11110/10001/10001/01110" },
            { '7', "11111/00001/00010/00100/01000/01000/01000" },
            { '8', "01110/10001/10001/01110/10001/10001/01110" },
            { '9', "01110/10001/10001/01111/00001/00010/01100" },
            { ':', "00000/00100/00000/00000/00000/00100/00000" },
            { '.', "00000/00000/00000/00000/00000/01100/01100" },
            { '-', "00000/00000/00000/11111/00000/00000/00000" },
            { '_', "00000/00000/00000/00000/00000/00000/11111" },
            { '/', "00001/00010/00010/00100/01000/01000/10000" },
            { '(', "00010/00100/01000/01000/01000/00100/00010" },
            { ')', "01000/00100/00010/00010/00010/00100/01000" },
            { ',', "00000/00000/00000/00000/00100/00100/01000" },
            { '=', "00000/00000/11111/00000/11111/00000/00000" },
            { '%', "11001/11010/00010/00100/01000/01011/10011" },
            { '+', "00000/00100/00100/11111/00100/00100/00000" },
            { '<', "00010/00100/01000/10000/01000/00100/00010" },
            { '>', "01000/00100/00010/00001/00010/00100/01000" },
            { '\'', "00100/00100/00000/00000/00000/00000/00000" },
            { ' ', "00000/00000/00000/00000/00000/00000/00000" },
        };

        private static void DrawText(Color32[] pixels, int width, int height, int x, int y, int scale, string text, Color32 color)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            var shadow = new Color32(0, 0, 0, 255);
            var cursor = x;
            var upper = text.ToUpperInvariant();
            for (var i = 0; i < upper.Length; i++)
            {
                if (!Font.TryGetValue(upper[i], out var glyph))
                {
                    cursor += 6 * scale;
                    continue;
                }

                var rows = glyph.Split('/');
                for (var row = 0; row < rows.Length; row++)
                {
                    var line = rows[row];
                    for (var col = 0; col < line.Length; col++)
                    {
                        if (line[col] != '1')
                        {
                            continue;
                        }

                        DrawTextPixel(pixels, width, height, cursor + col * scale + 1, y + (rows.Length - 1 - row) * scale + 1, scale, shadow);
                        DrawTextPixel(pixels, width, height, cursor + col * scale, y + (rows.Length - 1 - row) * scale, scale, color);
                    }
                }

                cursor += 6 * scale;
            }
        }

        private static void DrawTextPixel(Color32[] pixels, int width, int height, int x, int y, int scale, Color32 color)
        {
            for (var yy = 0; yy < scale; yy++)
            {
                var py = y + yy;
                if (py < 0 || py >= height)
                {
                    continue;
                }

                for (var xx = 0; xx < scale; xx++)
                {
                    var px = x + xx;
                    if (px < 0 || px >= width)
                    {
                        continue;
                    }

                    pixels[py * width + px] = color;
                }
            }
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
