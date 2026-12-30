#!/usr/bin/env python3
"""Generate docs/API-REFERENCE.md from PublicApi.snapshot.txt and VrmSomaRetarget.xml.

Combines curated consumer-facing usage snippets for the primary entry points with the
complete XML-documented reference for all 75 public types across all 10 namespaces.

Usage:
  dotnet build src/VrmSomaRetarget -c Release
  python3 tools/generate-api-reference.py
  python3 tools/generate-api-reference.py --check   # exit 1 if docs/API-REFERENCE.md is stale
"""

from __future__ import annotations

import argparse
import os
import re
import sys
import xml.etree.ElementTree as ET
from dataclasses import dataclass, field


@dataclass
class TypeBlock:
    header: str
    namespace: str
    full_name: str
    short_name: str
    kind: str
    members: list[str] = field(default_factory=list)


# Curated consumer usage snippets for the primary entry-point types.
TYPE_USAGE_SNIPPETS: dict[str, tuple[str, str]] = {
    "VrmSomaRetarget.Vrm.VrmAdapter": (
        "Reads VRM 1.0 and VRM 0.x `.vrm`/`.glb` files directly from glTF JSON with zero Unity dependency.",
        """```csharp
using VrmSomaRetarget.Vrm;

VrmModel model = VrmAdapter.ReadFile("avatar.vrm");
if (!model.IsValid)
{
    foreach (var d in model.Diagnostics)
        Console.Error.WriteLine(d);
    return;
}

Skeleton vrm = model.Skeleton!;
// model.Version is VrmVersion.Vrm0 or VrmVersion.Vrm1; VRM 0.x is migrated to +Z forward automatically.
```""",
    ),
    "VrmSomaRetarget.Soma.SomaAdapter": (
        "Encodes and decodes 30-joint SOMA poses, 6D rotations, and MotionBricks feature frames.",
        """```csharp
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Soma;

SomaPose somaPose = SomaAdapter.FromRotation6D(rot6d, positions, out var diagnostics);
Pose canonical = SomaAdapter.Decode(
    somaPose,
    SomaRotationConvention.Absolute,
    SomaRestReference.ProducerTpose);
```""",
    ),
    "VrmSomaRetarget.Soma.Soma77Adapter": (
        "Expands SOMA-30 poses/clips onto the 77-joint SOMA skeleton with Kimodo's relaxed-hands template so all 30 VRM finger bones articulate.",
        """```csharp
using VrmSomaRetarget.Soma;

Soma77Clip expanded = Soma77Adapter.ExpandClip(soma30Clip);
// Or pass soma30Clip directly to TransferClip.TransferExpanded(soma30Clip, vrm).
```""",
    ),
    "VrmSomaRetarget.Retarget.RetargetCore": (
        "Single-pose rest-pose-normalized rotation transfer and hip-height-scaled root motion between any two canonical skeletons.",
        """```csharp
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;

RetargetResult result = RetargetCore.Transfer(somaPose, SomaAdapter.Skeleton, vrmSkeleton);
Pose targetPose = result.Pose;
// Inspect result.Diagnostics for folded/interpolated/dropped joints.
```""",
    ),
    "VrmSomaRetarget.Retarget.TransferClip": (
        "Transfers a full `SomaClip` or `Soma77Clip` onto a target skeleton with cross-frame quaternion sign continuity, deduplicated clip diagnostics, and optional foot-contact IK / floor clamp.",
        """```csharp
using VrmSomaRetarget.Retarget;

// Default (FK transfer, IK off):
TransferClipResult fkResult = TransferClip.Transfer(somaClip, vrmSkeleton);

// Opt-in foot-contact IK (planted-foot anchors, E32 root height, two-bone leg IK):
TransferClipResult ikResult = TransferClip.Transfer(somaClip, vrmSkeleton, new ContactIkOptions());

// Sole-plane floor clamp alone (without planted-foot anchors):
TransferClipResult clamped = TransferClip.Transfer(
    somaClip, vrmSkeleton, new ContactIkOptions { Enable = false, FloorClamp = true });

// SOMA-30 -> SOMA-77 relaxed-hands expansion (drives all 30 VRM finger bones):
TransferClipResult withFingers = TransferClip.TransferExpanded(somaClip, vrmSkeleton);
```""",
    ),
    "VrmSomaRetarget.Vrma.VrmaExporter": (
        "Exports a single canonical pose, pose list, or `TransferClipResult` as a VRM Animation 1.0 (`.vrma`) GLB.",
        """```csharp
using VrmSomaRetarget.Vrma;

byte[] vrmaBytes = VrmaExporter.Export(vrmSkeleton, transferResult);
VrmaExporter.WriteFile("output.vrma", vrmSkeleton, transferResult);
```""",
    ),
    "VrmSomaRetarget.Vrm.VrmaReader": (
        "Reads a `.vrma` file back into a canonical skeleton and sampled poses (`LINEAR`, `STEP`, and `CUBICSPLINE` across arbitrary node chains).",
        """```csharp
using VrmSomaRetarget.Vrm;

VrmaClip clip = VrmaReader.Read(vrmaBytes);
if (clip.IsValid)
{
    Console.WriteLine($"Read {clip.Samples.Count} frames, {clip.RotationChannelCount} rotation channels.");
}
```""",
    ),
    "VrmSomaRetarget.Producers.SomaMotionBricksDecoder": (
        "Decodes MotionBricks `pred_global_motions` tensors (366-float rows + `pred_num_tokens`) into a `SomaClip` with boundary trim and clamped foot-contact confidences.",
        """```csharp
using VrmSomaRetarget.Producers;

NpzArchive npz = NpzArchive.ReadFile("motionbricks-pred-global-motions.npz");
npz.TryGet("pred_global_motions", out var motions);
npz.TryGet("pred_num_tokens", out var tokens);

var tensor = new SomaMotionBricksTensor(motions.AsFloat32(), motions.Shape[^2], tokens.AsInt32()[0]);
SomaMotionBricksDecodeResult decoded = SomaMotionBricksDecoder.Decode(tensor);
SomaClip clip = decoded.Clip!;
```""",
    ),
    "VrmSomaRetarget.Producers.KimodoNpzReader": (
        "Reads Kimodo `somaskel77` (or 30-joint) NPZ exports into both a 30-joint `SomaClip` (`Clip`) and a native 77-joint `Soma77Clip` (`Clip77`).",
        """```csharp
using VrmSomaRetarget.Producers;
using VrmSomaRetarget.Retarget;

KimodoNpzResult kimodo = KimodoNpzReader.ReadFile("kimodo-somaskel77.npz");
// 30-joint transfer:
TransferClipResult r30 = TransferClip.Transfer(kimodo.Clip!, vrmSkeleton);
// Native 77-joint transfer (drives all 30 VRM finger bones directly):
TransferClipResult r77 = TransferClip.Transfer(kimodo.Clip77!, vrmSkeleton);
```""",
    ),
    "VrmSomaRetarget.Validation.ValidationMetrics": (
        "Within-rig round-trip regression metrics (rotation, position, bone length, contact height change).",
        """```csharp
using VrmSomaRetarget.Validation;

ValidationReport report = ValidationMetrics.Compare(vrmSkeleton, referencePose, roundTripPose);
if (!report.Passes())
{
    Console.WriteLine(report.Describe());
}
```""",
    ),
    "VrmSomaRetarget.Validation.SourceRelativeMetrics": (
        "Cross-rig source-relative metrics (arm/leg segment direction error against the 6° bar, planted-foot height/drift, lowest sole gap, body-relative hand position).",
        """```csharp
using VrmSomaRetarget.Validation;

SourceRelativeReport report = SourceRelativeMetrics.Evaluate(
    SomaAdapter.GetSkeleton(clip.RestReference),
    vrmSkeleton,
    sourcePoses,
    transferResult.Poses,
    clip.ContactLabelsPerFrame,
    clip.Fps);
Console.WriteLine(report.Describe());
```""",
    ),
    "VrmSomaRetarget.Collision.CollisionProfileDocument": (
        "Loads, validates, queries, and serialises character collision profiles (`character-collision-profile/1`).",
        """```csharp
using VrmSomaRetarget.Collision;

CollisionProfileDocument profile = CollisionProfileDocument.Load("humanis-default.profile.json");
CollisionProfilePrimitive? thigh = profile.FindPrimitive("leftUpperLeg");
```""",
    ),
    "VrmSomaRetarget.Clips.SourceClip": (
        "Loads the repository's keyframe JSON clip format and converts it to a `SomaClip`.",
        """```csharp
using VrmSomaRetarget.Clips;

SourceClip source = SourceClip.Load("source-clip-demo.json");
SomaClip clip = source.ToSomaClip();
```""",
    ),
    "VrmSomaRetarget.Custom.CustomSkeletonAdapter": (
        "Validates a versioned `CustomSkeletonMapping` (`custom-skeleton-mapping/1`) against an arbitrary skeleton, builds a canonical `Skeleton`, and retargets poses or clips onto any VRM or SOMA target.",
        """```csharp
using VrmSomaRetarget.Custom;
using VrmSomaRetarget.Vrm;

var mapping = CustomSkeletonMapping.ReadFile("fixtures/custom/synthetic-stylized-biped.mapping.json", out var mapDiags)!;
var clip = CustomSkeletonClip.FromJson(File.ReadAllText("fixtures/custom/synthetic-stylized-biped.clip.json"), out var clipDiags)!;
var rig = CustomSkeletonAdapter.BuildRig(clip.Skeleton, mapping);
var vrm = VrmAdapter.ReadFile("avatar.vrm").Skeleton!;

var poses = CustomSkeletonAdapter.RetargetClip(rig, clip, vrm, out var diagnostics);
```""",
    ),
    "VrmSomaRetarget.Mapping.BoneMappingOverride": (
        "Versioned manual bone-mapping override layer (`bone-mapping-override/1`) applied on top of built-in VRM, Mixamo, BVH, or custom mappings to replace, add, or mark joints intentionally absent.",
        """```csharp
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Mixamo;

var ov = new BoneMappingOverride
{
    Name = "FixRenamedArm",
    Overrides = new Dictionary<string, HumanoidJoint> { ["Custom_Arm_L"] = HumanoidJoint.LeftUpperArm },
    AbsentJoints = new[] { HumanoidJoint.LeftHand },
};

// Apply over Mixamo, BVH (BvhConvertOptions.MappingOverride), VRM (VrmAdapter.ReadFile(path, ov)), or Custom:
var rig = MixamoAdapter.BuildRig(mixamoSkeleton, ov);
string json = ov.ToJson(); // schemaVersion: "bone-mapping-override/1"
```""",
    ),
    "VrmSomaRetarget.Custom.AutoBoneMapper": (
        "Automatically infers a `CustomSkeletonMapping` from bone names, hierarchy, and rest-pose cues, returning per-joint confidences and diagnostics with `BoneMappingOverride` as the recovery path.",
        """```csharp
using VrmSomaRetarget.Custom;
using VrmSomaRetarget.Mapping;

var inferred = AutoBoneMapper.Infer(customSkeleton);
foreach (var match in inferred.Matches.Values)
    Console.WriteLine($"{match.Joint} <- {match.BoneName} ({match.Confidence:F2}, {match.Source})");

// Recover any ambiguous or missing joint with a manual BoneMappingOverride:
var mapping = inferred.WithManualOverride(manualFix, out var ovDiags, customSkeleton);
var rig = CustomSkeletonAdapter.BuildRig(customSkeleton, mapping);
```""",
    ),
    "VrmSomaRetarget.Retarget.BatchRetargeter": (
        "Retargets one `SomaClip` or `Soma77Clip` onto many characters (`Skeleton` or `CharacterRetargetProfile`) in a single call, sharing source decoding / SOMA-77 expansion and reusing per-character rest caches with optional `Parallel.For` execution and deterministic output order.",
        """```csharp
using VrmSomaRetarget.Retarget;

var profiles = skeletons
    .Select((s, i) => new CharacterRetargetProfile($"agent-{i}", s))
    .ToArray();

BatchRetargetResult batch = BatchRetargeter.Transfer(
    somaClip,
    profiles,
    new BatchRetargetOptions { EnableParallelism = true });

// Deterministic order: batch.Results[i] is bit-identical to TransferClip.Transfer(somaClip, profiles[i].Skeleton).
RuntimeClipPlayer[] players = batch.CreatePlayers();
```""",
    ),
    "VrmSomaRetarget.Canonical.SimdQuaternionMath": (
        "Portable zero-allocation SIMD batch quaternion and vector kernels (`Vector<float>` 8-wide AVX2 / 4-wide SSE2-NEON for `SlerpBatch`; 128-bit AoS `Quaternion`/`Vector3` intrinsics for `NormalizeBatch`, `MultiplyBatch`, `DeltaBatch`, `RelativeBatch`, `RotateBatch`, and `AlignSignBatch`) with automatic scalar fallback.",
        """```csharp
using VrmSomaRetarget.Canonical;

Span<Quaternion> blended = stackalloc Quaternion[poseA.JointCount];
SimdQuaternionMath.SlerpBatch(poseA.LocalRotations, poseB.LocalRotations, 0.37f, blended);

// Inspect portable SIMD capabilities on the current CPU/runtime:
Console.WriteLine($"SIMD accelerated={SimdQuaternionMath.IsHardwareAccelerated}, width={SimdQuaternionMath.SimdWidth}");
```""",
    ),
    "VrmSomaRetarget.Retarget.SkeletonCache": (
        "Thread-safe, bounded-LRU cache for parsed `VrmModel` files/bytes (content-addressed by SHA-256 + `BoneMappingOverride`) and explicit-key canonical `Skeleton` instances.",
        """```csharp
using VrmSomaRetarget.Retarget;

var cache = new SkeletonCache(maxEntries: 64);
var model = cache.GetOrLoadVrmFile("avatar.vrm");   // miss: parses GLB + builds Skeleton
var again = cache.GetOrLoadVrmFile("avatar.vrm");   // hit: returns cached VrmModel (auto-invalidates if file SHA-256 changes)
Console.WriteLine($"HitRate={cache.GetStatistics().HitRate:P1}");
```""",
    ),
    "VrmSomaRetarget.Retarget.RestPoseCache": (
        "Thread-safe, leak-free (`ConditionalWeakTable<Skeleton, CachedRestPoseData>`) engine-agnostic cache for precomputed rest poses, joint positions, bone lengths, and hip heights.",
        """```csharp
using VrmSomaRetarget.Retarget;

var restCache = new RestPoseCache();
CachedRestPoseData rest = restCache.GetOrCompute(vrmSkeleton); // weak-referenced: GC collects when skeleton is dropped
```""",
    ),
    "VrmSomaRetarget.Retarget.PoseCache": (
        "Thread-safe, bounded-LRU (`MaxEntries` + `MaxEstimatedBytes`) memoization cache for repeated `RetargetCore.Transfer` calls and quantized `RuntimeClipPlayer.Sample` frames.",
        """```csharp
using VrmSomaRetarget.Retarget;

var poseCache = new PoseCache(maxEntries: 1024, maxEstimatedBytes: 16 * 1024 * 1024);
RetargetResult result = poseCache.GetOrTransfer(sourcePose, somaSkeleton, vrmSkeleton);

// Quantized crowd sampling straight into a reusable RuntimePoseBuffer:
bool hit = poseCache.SampleInto("walk", player, timeSeconds, buffer, loop: true, quantizationHz: 60);
```""",
    ),
}


def parse_snapshot(snapshot_path: str) -> list[TypeBlock]:
    blocks: list[TypeBlock] = []
    current: TypeBlock | None = None
    header_re = re.compile(
        r"^public\s+(?:(?:static|abstract|sealed|readonly)\s+)*(class|struct|interface|enum)\s+([^\s:]+)"
    )

    with open(snapshot_path, encoding="utf-8") as handle:
        for raw in handle:
            line = raw.rstrip("\r\n")
            if not line:
                continue
            if not line.startswith("  "):
                m = header_re.match(line)
                if not m:
                    raise ValueError(f"Unparseable snapshot header: {line}")
                kind, full_name = m.group(1), m.group(2)
                ns, _, short = full_name.rpartition(".")
                current = TypeBlock(
                    header=line,
                    namespace=ns,
                    full_name=full_name,
                    short_name=short,
                    kind=kind,
                )
                blocks.append(current)
            else:
                assert current is not None
                current.members.append(line[2:])
    return blocks


def render_xml_node(elem: ET.Element | None) -> str:
    if elem is None:
        return ""
    parts: list[str] = []

    def walk(node: ET.Element) -> None:
        if node.text:
            parts.append(node.text)
        for child in node:
            tag = child.tag
            if tag == "see" or tag == "seealso":
                cref = child.attrib.get("cref", "")
                if ":" in cref:
                    cref = cref.split(":", 1)[1]
                # Trim long namespace prefix for readability
                cref = re.sub(r"^VrmSomaRetarget\.[A-Za-z0-9_]+\.", "", cref)
                cref = re.sub(r"^System\.(?:Collections\.Generic\.|Numerics\.)?", "", cref)
                parts.append(f"`{cref}`")
            elif tag == "paramref":
                parts.append(f"`{child.attrib.get('name', '')}`")
            elif tag == "c":
                parts.append(f"`{(child.text or '').strip()}`")
            elif tag == "para":
                parts.append(" ")
                walk(child)
                parts.append(" ")
            elif tag in ("list", "item", "description"):
                parts.append(" ")
                walk(child)
            else:
                walk(child)
            if child.tail:
                parts.append(child.tail)

    walk(elem)
    text = re.sub(r"\s+", " ", "".join(parts)).strip()
    return text


def load_xml_docs(xml_path: str) -> tuple[dict[str, str], dict[str, list[str]]]:
    """Return (type_summaries, member_summaries_by_type_and_name)."""
    tree = ET.parse(xml_path)
    root = tree.getroot()
    type_docs: dict[str, str] = {}
    member_docs: dict[str, list[str]] = {}

    for member in root.findall("./members/member"):
        name = member.attrib.get("name", "")
        summary = render_xml_node(member.find("summary"))
        if not summary:
            continue
        if name.startswith("T:"):
            type_docs[name[2:]] = summary
        elif len(name) > 2 and name[1] == ":":
            body = name[2:]
            # Strip parameter list for lookup by DeclaringType.MemberName
            base = body.split("(", 1)[0]
            member_docs.setdefault(base, []).append(summary)

    return type_docs, member_docs


def extract_member_name(member_line: str, type_kind: str, short_name: str) -> str:
    if type_kind == "enum":
        return member_line.split("=", 1)[0].strip()
    # Constructor: public TypeName(...)
    if re.match(rf"^(?:public|protected)\s+{re.escape(short_name)}\s*\(", member_line):
        return "#ctor"
    # Property: ... PropName { ... } or ... PropName[...] { ... }
    if "{" in member_line:
        before_brace = member_line.split("{", 1)[0].strip()
        before_idx = before_brace.split("[", 1)[0].strip()
        return before_idx.split()[-1]
    # Method: ... MethodName(...)
    if "(" in member_line:
        before_paren = member_line.split("(", 1)[0].strip()
        token = before_paren.split()[-1]
        return token.split("<", 1)[0]
    # Field/const: ... FieldName [= ...]
    before_eq = member_line.split("=", 1)[0].strip()
    return before_eq.split()[-1]


def generate_markdown(blocks: list[TypeBlock], type_docs: dict[str, str], member_docs: dict[str, list[str]]) -> str:
    by_ns: dict[str, list[TypeBlock]] = {}
    for b in blocks:
        by_ns.setdefault(b.namespace, []).append(b)

    lines: list[str] = [
        "# API Reference",
        "",
        "> Generated from [`tests/VrmSomaRetarget.Tests/PublicApi.snapshot.txt`](../tests/VrmSomaRetarget.Tests/PublicApi.snapshot.txt)",
        "> and the library's XML documentation (`VrmSomaRetarget.xml`) by",
        "> [`tools/generate-api-reference.py`](../tools/generate-api-reference.py).",
        "> For the SemVer stability promise and snapshot update procedure, see [`docs/API.md`](API.md).",
        "> For architecture and data flow, see [`docs/ARCHITECTURE.md`](ARCHITECTURE.md);",
        "> for diagnostic codes and failure remedies, see [`docs/TROUBLESHOOTING.md`](TROUBLESHOOTING.md).",
        "",
        "To regenerate after an intentional public API or XML-doc update:",
        "",
        "```bash",
        "dotnet build src/VrmSomaRetarget -c Release",
        "python3 tools/generate-api-reference.py",
        "```",
        "",
        "## Namespaces",
        "",
    ]

    for ns in sorted(by_ns.keys()):
        slug = ns.lower().replace(".", "")
        count = len(by_ns[ns])
        noun = "type" if count == 1 else "types"
        lines.append(f"- [`{ns}`](#{slug}) ({count} {noun})")
    lines.append("")

    for ns in sorted(by_ns.keys()):
        lines.append(f"## `{ns}`")
        lines.append("")
        for block in by_ns[ns]:
            lines.append(f"### `{block.short_name}`")
            lines.append("")
            summary = type_docs.get(block.full_name, "")
            if summary:
                lines.append(summary)
                lines.append("")
            elif block.full_name in TYPE_USAGE_SNIPPETS:
                lines.append(TYPE_USAGE_SNIPPETS[block.full_name][0])
                lines.append("")

            if block.full_name in TYPE_USAGE_SNIPPETS:
                lines.append("**Usage**")
                lines.append("")
                lines.append(TYPE_USAGE_SNIPPETS[block.full_name][1])
                lines.append("")

            lines.append("```csharp")
            lines.append(block.header)
            lines.append("```")
            lines.append("")

            if block.members:
                if block.kind == "enum":
                    lines.append("| Value | Numeric | Notes |")
                    lines.append("| --- | ---: | --- |")
                    for m in block.members:
                        name, _, val = m.partition("=")
                        name = name.strip()
                        val = val.strip()
                        doc = (member_docs.get(f"{block.full_name}.{name}") or [""])[0]
                        doc = doc.replace("|", "\\|")
                        lines.append(f"| `{name}` | `{val}` | {doc} |")
                else:
                    lines.append("| Member | Summary |")
                    lines.append("| --- | --- |")
                    seen_counts: dict[str, int] = {}
                    for m in block.members:
                        mname = extract_member_name(m, block.kind, block.short_name)
                        key = f"{block.full_name}.{mname}"
                        docs_list = member_docs.get(key) or []
                        idx = seen_counts.get(key, 0)
                        seen_counts[key] = idx + 1
                        doc = docs_list[idx] if idx < len(docs_list) else (docs_list[0] if docs_list else "")
                        sig_escaped = m.replace("|", "\\|")
                        doc_escaped = doc.replace("|", "\\|")
                        lines.append(f"| `{sig_escaped}` | {doc_escaped} |")
                lines.append("")

    return "\n".join(lines).rstrip() + "\n"


def main() -> int:
    parser = argparse.ArgumentParser(description="Generate docs/API-REFERENCE.md from XML docs and API snapshot.")
    parser.add_argument("--check", action="store_true", help="Exit non-zero if docs/API-REFERENCE.md differs from generated output.")
    parser.add_argument("--out", default=None, help="Output file path (default: docs/API-REFERENCE.md).")
    args = parser.parse_args()

    repo_root = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
    snapshot_path = os.path.join(repo_root, "tests", "VrmSomaRetarget.Tests", "PublicApi.snapshot.txt")
    xml_path = os.path.join(repo_root, "src", "VrmSomaRetarget", "bin", "Release", "net10.0", "VrmSomaRetarget.xml")
    out_path = args.out or os.path.join(repo_root, "docs", "API-REFERENCE.md")

    if not os.path.isfile(snapshot_path):
        print(f"FAIL: snapshot not found at {snapshot_path}", file=sys.stderr)
        return 1
    if not os.path.isfile(xml_path):
        print(
            f"FAIL: XML documentation not found at {xml_path}. Run 'dotnet build src/VrmSomaRetarget -c Release' first.",
            file=sys.stderr,
        )
        return 1

    blocks = parse_snapshot(snapshot_path)
    type_docs, member_docs = load_xml_docs(xml_path)
    rendered = generate_markdown(blocks, type_docs, member_docs)

    if args.check:
        if not os.path.isfile(out_path):
            print(f"FAIL: {out_path} does not exist.", file=sys.stderr)
            return 1
        existing = open(out_path, encoding="utf-8").read()
        if existing != rendered:
            print("FAIL: docs/API-REFERENCE.md is out of date. Run 'python3 tools/generate-api-reference.py'.", file=sys.stderr)
            return 1
        print(f"OK: docs/API-REFERENCE.md is up to date ({len(blocks)} types).")
        return 0

    with open(out_path, "w", encoding="utf-8", newline="\n") as handle:
        handle.write(rendered)
    print(f"Wrote docs/API-REFERENCE.md ({len(blocks)} public types, {len(rendered)} bytes).")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
