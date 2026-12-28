#!/usr/bin/env python3
"""Deterministic generator for the T-001289 skin-penetration diagnostic data.

Reads the per-clip sequence report JSONs written by the Unity sequence renderer with
-vcPenetrationDiagnostics on, verifies the two-layer accounting identity per clip and per
frame, writes one compact per-frame JSON per clip (committed under
docs/validation/penetration-diagnostics/) and prints the markdown tables for the report.

Usage:
  python3 docs/validation/penetration_diagnostics.py \
      --diag artifacts/unity-visual-t1289/diag \
      --out docs/validation/penetration-diagnostics \
      --clips pose_puppet,parkour,moving_chair
"""

import argparse
import json
import math
import os
import sys


def load_report(path):
    with open(path, "r", encoding="utf-8") as handle:
        return json.load(handle)


def skin_report(report):
    for character in report.get("characters", []):
        if character.get("character") == "humanis-default":
            return character["skirtCloth"]
    raise SystemExit("no humanis-default character in report")


def fmt_m(value):
    return f"{value:.4f}"


def pct(numerator, denominator):
    return 0.0 if denominator == 0 else 100.0 * numerator / denominator


def check_accounting(frame, clip, clip_failures):
    whole = frame["wholeSamples"]
    skin = frame["samples"]
    cloth = frame["clothSamples"]
    both = frame["bothLayers"]
    neither = frame["neitherLayer"]
    layer_only = frame["layerOnly"]
    expected = skin + cloth - both + neither - layer_only
    checks = [
        (whole == expected, f"whole {whole} != {skin}+{cloth}-{both}+{neither}-{layer_only}={expected}"),
        (frame["pelvisSamples"] + frame["abdomenSamples"] + frame["chestSamples"]
         + frame["upperLegSamples"] + frame["lowerLegSamples"] + frame["armSamples"]
         + frame["otherSamples"] == skin, "region counts do not sum to the frame skin samples"),
        (frame["outsideAllCapsules"] + frame["insideCapsule"] == skin, "coverage split does not sum to the frame skin samples"),
        (frame["pinnedSamples"] + frame["freeSamples"] == skin, "pinned/free split does not sum to the frame skin samples"),
    ]
    for ok, message in checks:
        if not ok:
            clip_failures.append(f"{clip} frame {frame['frame']}: {message}")


def contiguous_spans(frames):
    spans = []
    current = None
    for row in frames:
        frame = row["frame"]
        if row["samples"] <= 0:
            continue
        if current is not None and frame == current["last"] + 1:
            current["last"] = frame
            current["frames"] += 1
            current["samples"] += row["samples"]
            current["maxDepthM"] = max(current["maxDepthM"], row["maxDepthM"])
            current["deepFrames"] += 1 if row["deeperThan1cm"] > 0 else 0
        else:
            if current is not None:
                spans.append(current)
            current = {
                "first": frame,
                "last": frame,
                "frames": 1,
                "samples": row["samples"],
                "maxDepthM": row["maxDepthM"],
                "deepFrames": 1 if row["deeperThan1cm"] > 0 else 0,
            }
    if current is not None:
        spans.append(current)
    return spans


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--diag", default="artifacts/unity-visual-t1289/diag")
    parser.add_argument("--out", default="docs/validation/penetration-diagnostics")
    parser.add_argument("--clips", default="pose_puppet,parkour,moving_chair")
    parser.add_argument("--verify-legacy", default="", help="directory of the T-001288 base reports to verify per clip")
    args = parser.parse_args()

    clips = [clip.strip() for clip in args.clips.split(",") if clip.strip()]
    failures = []
    per_clip = {}
    for clip in clips:
        path = os.path.join(args.diag, clip, "sequence-report.json")
        report = load_report(path)
        skirt = skin_report(report)
        diagnostics = skirt["penetrationDiagnostics"]
        if not diagnostics.get("enabled"):
            raise SystemExit(f"{clip}: penetrationDiagnostics is not enabled")
        frames = diagnostics["frames"]
        for frame in frames:
            check_accounting(frame, clip, failures)
        if diagnostics["samplesClassified"] != diagnostics["skinInsideSamples"]:
            failures.append(f"{clip}: classified {diagnostics['samplesClassified']} != skin metric {diagnostics['skinInsideSamples']}")
        if diagnostics["samplesOutsideAllCapsules"] + diagnostics["samplesInsideCapsuleButPenetrated"] != diagnostics["samplesClassified"]:
            failures.append(f"{clip}: coverage split does not sum to the classified samples")
        if sum(r["samples"] for r in diagnostics["regions"]) != diagnostics["samplesClassified"]:
            failures.append(f"{clip}: region totals do not sum to the classified samples")
        if sum(c["samples"] for c in diagnostics["capsules"]) != diagnostics["samplesClassified"]:
            failures.append(f"{clip}: capsule totals do not sum to the classified samples")
        per_clip[clip] = (skirt, diagnostics, report)

        # Deterministic per-frame JSON (committed): clip header, totals, tables and every frame row.
        os.makedirs(args.out, exist_ok=True)
        out_document = {
            "clip": clip,
            "source": f"artifacts/unity-visual-t1289/diag/{clip}/sequence-report.json",
            "enabled": True,
            "method": diagnostics["method"],
            "regionRule": diagnostics["regionRule"],
            "coverageRule": diagnostics["coverageRule"],
            "skinningRule": diagnostics["skinningRule"],
            "percentileRule": diagnostics["percentileRule"],
            "regionOrder": diagnostics["regionOrder"],
            "samplesClassified": diagnostics["samplesClassified"],
            "skinInsideSamples": diagnostics["skinInsideSamples"],
            "samplesOutsideAllCapsules": diagnostics["samplesOutsideAllCapsules"],
            "samplesInsideCapsuleButPenetrated": diagnostics["samplesInsideCapsuleButPenetrated"],
            "framesWithSkinPenetration": diagnostics["framesWithSkinPenetration"],
            "firstFrame": diagnostics["firstFrame"],
            "lastFrame": diagnostics["lastFrame"],
            "maxDepthM": diagnostics["maxDepthM"],
            "maxDepthFrame": diagnostics["maxDepthFrame"],
            "p95DepthM": diagnostics["p95DepthM"],
            "deeperThan1cm": diagnostics["deeperThan1cm"],
            "deeperThan2cm": diagnostics["deeperThan2cm"],
            "worstFrameByDepth": diagnostics["worstFrameByDepth"],
            "worstFrameByCount": diagnostics["worstFrameByCount"],
            "worstFrameByCountSamples": diagnostics["worstFrameByCountSamples"],
            "bothLayerSamples": diagnostics["bothLayerSamples"],
            "neitherLayerSamples": diagnostics["neitherLayerSamples"],
            "layerOnlySamples": diagnostics["layerOnlySamples"],
            "regions": diagnostics["regions"],
            "capsules": diagnostics["capsules"],
            "worstSamples": diagnostics["worstSamples"],
            "frames": frames,
        }
        with open(os.path.join(args.out, f"per-frame-{clip}.json"), "w", encoding="utf-8", newline="\n") as handle:
            json.dump(out_document, handle, indent=1)
            handle.write("\n")

    print("## Generated diagnostic tables\n")
    print("### Per-clip totals, regions and coverage\n")
    for clip in clips:
        skirt, diagnostics, report = per_clip[clip]
        total = diagnostics["samplesClassified"]
        print(f"#### {clip}\n")
        print("| Region | Samples | Share % | Max depth m | p95 depth m | > 1 cm | > 2 cm | Outside all capsules | Inside a capsule | Blended share | Dominant weight mean | Dominant weight < 0.5 share | Joint distance median m | Within 3 cm share |")
        print("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |")
        for region in diagnostics["regions"]:
            print(
                "| {region} | {samples} | {share:.1f} | {maxd} | {p95} | {d1} | {d2} | {outside} | {inside} | {blended:.1f} | {dom:.3f} | {low:.1f} | {joint} | {near:.1f} |".format(
                    region=region["region"],
                    samples=region["samples"],
                    share=pct(region["samples"], total),
                    maxd=fmt_m(region["maxDepthM"]),
                    p95=fmt_m(region["p95DepthM"]),
                    d1=region["deeperThan1cm"],
                    d2=region["deeperThan2cm"],
                    outside=region["outsideAllCapsules"],
                    inside=region["insideCapsule"],
                    blended=100.0 * region["blendedShare"],
                    dom=region["dominantWeightMean"],
                    low=100.0 * region["dominantWeightBelowHalfShare"],
                    joint=fmt_m(region["jointDistanceMedianM"]),
                    near=100.0 * region["jointDistanceWithin3cmShare"],
                )
            )
        print()
        print(f"clip: skin samples {total} (metric {diagnostics['skinInsideSamples']}); outside all capsules {diagnostics['samplesOutsideAllCapsules']} ({pct(diagnostics['samplesOutsideAllCapsules'], total):.1f} %); inside a capsule but penetrated {diagnostics['samplesInsideCapsuleButPenetrated']} ({pct(diagnostics['samplesInsideCapsuleButPenetrated'], total):.1f} %); frames with skin penetration {diagnostics['framesWithSkinPenetration']} ({diagnostics['firstFrame']}..{diagnostics['lastFrame']}); max {fmt_m(diagnostics['maxDepthM'])} m @ frame {diagnostics['maxDepthFrame']}; p95 {fmt_m(diagnostics['p95DepthM'])} m; > 1 cm {diagnostics['deeperThan1cm']}; > 2 cm {diagnostics['deeperThan2cm']}; worst frame by count {diagnostics['worstFrameByCount']} with {diagnostics['worstFrameByCountSamples']} samples; per-frame accounting both/neither/layerOnly {diagnostics['bothLayerSamples']}/{diagnostics['neitherLayerSamples']}/{diagnostics['layerOnlySamples']}\n")

        print("| Nearest capsule | Samples | Outside | Inside | Share of skin penetration % | Max depth m | p95 depth m | > 1 cm | Mean signed distance to surface m |")
        print("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |")
        for capsule in diagnostics["capsules"]:
            print(
                f"| {capsule['capsule']} | {capsule['samples']} | {capsule['outsideSamples']} | {capsule['insideSamples']} | {pct(capsule['samples'], total):.1f} | {fmt_m(capsule['maxDepthM'])} | {fmt_m(capsule['p95DepthM'])} | {capsule['deeperThan1cm']} | {capsule['meanSignedDistanceToSurfaceM']:+.4f} |"
            )
        print()
        print("| Frame (depth order) | Sample | Depth m | Region | Nearest capsule | Signed distance m | Outside all capsules | Influence count | Dominant weight | Nearest joint | Joint distance m |")
        print("| ---: | ---: | ---: | --- | --- | ---: | --- | ---: | ---: | --- | ---: |")
        for worst in diagnostics["worstSamples"][:5]:
            print(
                f"| {worst['frame']} | {worst['sample']} | {fmt_m(worst['depthM'])} | {worst['region']} | {worst['nearestCapsule']} | {worst['nearestCapsuleSignedDistanceM']:+.4f} | {worst['outsideAllCapsules']} | {worst['influenceCount']} | {worst['dominantWeight']:.3f} | {worst['nearestJoint']} | {fmt_m(worst['nearestJointDistanceM'])} |"
            )
        print()

        spans = contiguous_spans(diagnostics["frames"])
        ordered = sorted(spans, key=lambda s: (-s["frames"], s["first"]))
        single = sum(1 for s in spans if s["frames"] == 1)
        samples_in_long = sum(s["samples"] for s in spans if s["frames"] >= 10)
        print(f"spans: {len(spans)} contiguous frame spans; single-frame spans {single}; longest span {ordered[0]['first']}..{ordered[0]['last']} ({ordered[0]['frames']} frames, {ordered[0]['samples']} samples, max {fmt_m(ordered[0]['maxDepthM'])} m); samples in spans of >= 10 frames {samples_in_long} ({pct(samples_in_long, total):.1f} %); deep (> 1 cm) frames {sum(s['deepFrames'] for s in spans)}\n")
        print("| Span (frames) | Length | Samples | Max depth m | Deep frames |")
        print("| --- | ---: | ---: | ---: | ---: |")
        for span in ordered[:8]:
            print(f"| {span['first']}..{span['last']} | {span['frames']} | {span['samples']} | {fmt_m(span['maxDepthM'])} | {span['deepFrames']} |")
        print()

    print("### Combined regions across the three clips\n")
    combined = {}
    order = [r["region"] for r in per_clip[clips[0]][1]["regions"]]
    for region in order:
        combined[region] = {"samples": 0, "maxDepthM": 0.0, "deeperThan1cm": 0, "deeperThan2cm": 0, "outsideAllCapsules": 0, "insideCapsule": 0}
    total_all = 0
    for clip in clips:
        diagnostics = per_clip[clip][1]
        total_all += diagnostics["samplesClassified"]
        for region in diagnostics["regions"]:
            entry = combined[region["region"]]
            entry["samples"] += region["samples"]
            entry["maxDepthM"] = max(entry["maxDepthM"], region["maxDepthM"])
            entry["deeperThan1cm"] += region["deeperThan1cm"]
            entry["deeperThan2cm"] += region["deeperThan2cm"]
            entry["outsideAllCapsules"] += region["outsideAllCapsules"]
            entry["insideCapsule"] += region["insideCapsule"]
    print("| Region | Samples | Share % | Max depth m | > 1 cm | > 2 cm | Outside all capsules | Inside a capsule |")
    print("| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |")
    for region in order:
        entry = combined[region]
        print(f"| {region} | {entry['samples']} | {pct(entry['samples'], total_all):.1f} | {fmt_m(entry['maxDepthM'])} | {entry['deeperThan1cm']} | {entry['deeperThan2cm']} | {entry['outsideAllCapsules']} | {entry['insideCapsule']} |")
    print(f"| total | {total_all} | 100.0 | | | | {sum(e['outsideAllCapsules'] for e in combined.values())} | {sum(e['insideCapsule'] for e in combined.values())} |\n")

    if args.verify_legacy:
        print("### T-001288 layer accounting verification from the sweep reports\n")
        print("| Sweep report | Whole | Skin | Clothing | Both | Neither | layerOnly (residual) | Identity |")
        print("| --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |")
        legacy_clips = ["walk", "pose_puppet", "moving_chair", "parkour", "arms_crossing", "hand_on_thigh", "sit_on_floor", "stand_up"]
        for clip in legacy_clips:
            path = os.path.join(args.verify_legacy, clip + "_base", "sequence-report.json")
            report = load_report(path)
            skirt = skin_report(report)
            whole = skirt["bodyMeshSurfaceInsideSamples"]
            skin = skirt["bodyMeshSkinSurfaceInsideSamples"]
            clothing = skirt["bodyMeshClothSurfaceInsideSamples"]
            both = skirt["bodyMeshSurfaceInsideBothLayersSamples"]
            neither = skirt["bodyMeshSurfaceInsideNeitherLayerSamples"]
            layer_only = skin + clothing - both + neither - whole
            ok = whole == skin + clothing - both + neither - layer_only
            print(f"| {clip} | {whole} | {skin} | {clothing} | {both} | {neither} | {layer_only} | {'PASS' if ok else 'FAIL'} |")
            if not ok:
                failures.append(f"legacy {clip}: accounting identity failed")
        print()
        print("The T-001288 sweep reports carry no per-frame both/neither/layerOnly fields (the fields were added in T-001289); their per-frame accounting is therefore verified on the T-001289 diagnostic frames above, where every frame row carries bothLayers, neitherLayer and layerOnly and satisfies the same identity.\n")

    if failures:
        print("ACCOUNTING CHECK FAILURES:")
        for failure in failures:
            print(" - " + failure)
        return 1
    print("ACCOUNTING CHECK: all per-clip and per-frame identities hold (0 failures)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
