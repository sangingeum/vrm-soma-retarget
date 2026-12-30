#!/usr/bin/env bash
# External-project NuGet packaging smoke test for VrmSomaRetarget.
#
# 1. Reads <Version> from Directory.Build.props.
# 2. Packs src/VrmSomaRetarget into a temporary local NuGet feed (Release, dual-TFM).
# 3. Verifies the .nupkg contains both lib/net10.0 and lib/netstandard2.1 assemblies,
#    README.md, and LICENSE.
# 4. Creates a brand-new console project in a temp directory outside the repository,
#    referencing ONLY the packed NuGet package (no ProjectReference) with an isolated
#    NuGet package cache so stale local caches cannot mask packaging defects.
# 5. Builds and runs an end-to-end public-API smoke program against committed fixtures
#    (VRM read -> SOMA 6D/decode -> RetargetCore -> VRMA export/readback -> ValidationMetrics,
#    plus Kimodo NPZ -> TransferClip + TransferExpanded -> VRMA export/readback).
#
# Usage:
#   ./tools/nuget-smoke.sh
#   DOTNET=/path/to/dotnet ./tools/nuget-smoke.sh

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
DOTNET="${DOTNET:-dotnet}"

PROPS_FILE="${REPO_ROOT}/Directory.Build.props"
[[ -f "${PROPS_FILE}" ]] || { echo "FAIL: ${PROPS_FILE} not found" >&2; exit 1; }

VERSION="$(grep -E '<Version>[^<]+</Version>' "${PROPS_FILE}" | head -n 1 | sed -E 's/.*<Version>([^<]+)<\/Version>.*/\1/' | tr -d '[:space:]')"
[[ -n "${VERSION}" ]] || { echo "FAIL: could not read <Version> from ${PROPS_FILE}" >&2; exit 1; }

WORK_DIR="$(mktemp -d -t vrm-soma-nuget-smoke.XXXXXX)"
cleanup() {
    rm -rf "${WORK_DIR}"
}
trap cleanup EXIT

FEED_DIR="${WORK_DIR}/feed"
CACHE_DIR="${WORK_DIR}/packages"
CONSUMER_DIR="${WORK_DIR}/consumer"
mkdir -p "${FEED_DIR}" "${CACHE_DIR}" "${CONSUMER_DIR}"

echo "[1/4] Packing VrmSomaRetarget ${VERSION} into temporary local feed..."
"${DOTNET}" pack "${REPO_ROOT}/src/VrmSomaRetarget/VrmSomaRetarget.csproj" \
    -c Release \
    -o "${FEED_DIR}" \
    --nologo

NUPKG="${FEED_DIR}/VrmSomaRetarget.${VERSION}.nupkg"
[[ -f "${NUPKG}" ]] || { echo "FAIL: expected package '${NUPKG}' not found" >&2; exit 1; }

echo "[2/4] Verifying .nupkg contents (dual TFM, README.md, LICENSE)..."
python3 - "${NUPKG}" <<'PY'
import sys, zipfile

nupkg = sys.argv[1]
required = [
    "VrmSomaRetarget.nuspec",
    "README.md",
    "LICENSE",
    "lib/net10.0/VrmSomaRetarget.dll",
    "lib/netstandard2.1/VrmSomaRetarget.dll",
]
with zipfile.ZipFile(nupkg) as z:
    names = set(z.namelist())
    missing = [item for item in required if item not in names]
    if missing:
        print(f"FAIL: {nupkg} is missing expected entries: {missing}", file=sys.stderr)
        sys.exit(1)
    nuspec = z.read("VrmSomaRetarget.nuspec").decode("utf-8")
    for token in ("<id>VrmSomaRetarget</id>", "<readme>README.md</readme>", "Apache-2.0"):
        if token not in nuspec:
            print(f"FAIL: VrmSomaRetarget.nuspec is missing '{token}'", file=sys.stderr)
            sys.exit(1)
print(f"OK: {nupkg} contains both TFMs, README.md, LICENSE, and complete nuspec metadata.")
PY

echo "[3/4] Creating isolated external consumer project and adding VrmSomaRetarget ${VERSION}..."
cat > "${CONSUMER_DIR}/NuGet.Config" <<EOF
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local-smoke-feed" value="${FEED_DIR}" />
  </packageSources>
</configuration>
EOF

cat > "${CONSUMER_DIR}/NuGetSmokeConsumer.csproj" <<'EOF'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
</Project>
EOF

NUGET_PACKAGES="${CACHE_DIR}" "${DOTNET}" add "${CONSUMER_DIR}/NuGetSmokeConsumer.csproj" \
    package VrmSomaRetarget \
    --version "${VERSION}" \
    --source "${FEED_DIR}"

if grep -q 'ProjectReference' "${CONSUMER_DIR}/NuGetSmokeConsumer.csproj"; then
    echo "FAIL: consumer project must not contain a ProjectReference" >&2
    exit 1
fi

cat > "${CONSUMER_DIR}/Program.cs" <<'EOF'
using System.Numerics;
using System.Reflection;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Producers;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Validation;
using VrmSomaRetarget.Vrm;
using VrmSomaRetarget.Vrma;

if (args.Length < 3)
{
    Console.Error.WriteLine("Usage: NuGetSmokeConsumer <vrmPath> <kimodoNpzPath> <expectedVersion>");
    return 2;
}

var vrmPath = args[0];
var kimodoPath = args[1];
var expectedVersion = args[2];

var libAssembly = typeof(RetargetCore).Assembly;
var infoVersion = libAssembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? string.Empty;
var actualVersion = infoVersion.Split('+')[0];
if (!string.Equals(actualVersion, expectedVersion, StringComparison.Ordinal))
{
    Console.Error.WriteLine($"FAIL: expected VrmSomaRetarget version '{expectedVersion}', got '{infoVersion}'.");
    return 1;
}

// 1. Read VRM fixture via VrmAdapter.
var avatar = VrmAdapter.ReadFile(vrmPath);
if (!avatar.IsValid || avatar.Skeleton is null)
{
    Console.Error.WriteLine($"FAIL: VrmAdapter.ReadFile failed: {string.Join("; ", avatar.Diagnostics)}");
    return 1;
}
Skeleton vrm = avatar.Skeleton;

// 2. Round-trip a SOMA pose through 6D rotation encoding, RetargetCore, VrmaExporter, VrmaReader, and ValidationMetrics.
var restSoma = SomaAdapter.Encode(SomaAdapter.Skeleton.RestPose());
float[] rot6d = SomaAdapter.ToRotation6D(restSoma);
SomaPose rebuilt = SomaAdapter.FromRotation6D(rot6d, restSoma.Positions, out var rotDiagnostics);
if (rotDiagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
{
    Console.Error.WriteLine($"FAIL: FromRotation6D errors: {string.Join("; ", rotDiagnostics)}");
    return 1;
}

var somaPose = new SomaPose(rebuilt.Positions, rebuilt.GlobalRotations);
Pose soma = SomaAdapter.Decode(somaPose);
RetargetResult retargeted = RetargetCore.Transfer(soma, SomaAdapter.Skeleton, vrm);
byte[] singleVrma = VrmaExporter.Export(vrm, retargeted.Pose);
VrmaClip singleReadBack = VrmaReader.Read(singleVrma);
if (!singleReadBack.IsValid || singleReadBack.Pose is null)
{
    Console.Error.WriteLine($"FAIL: VrmaReader.Read (single pose) failed: {string.Join("; ", singleReadBack.Diagnostics)}");
    return 1;
}

ValidationReport validation = ValidationMetrics.Compare(vrm, vrm.RestPose(), retargeted.Pose);
if (!validation.Passes())
{
    Console.Error.WriteLine($"FAIL: ValidationMetrics did not pass: {validation.Describe()}");
    return 1;
}

// 3. Read a Kimodo NPZ fixture, transfer (SOMA-30 and SOMA-77 expanded), export .vrma and read back.
KimodoNpzResult kimodo = KimodoNpzReader.ReadFile(kimodoPath);
if (!kimodo.IsValid || kimodo.Clip is null)
{
    Console.Error.WriteLine($"FAIL: KimodoNpzReader.ReadFile failed: {string.Join("; ", kimodo.Diagnostics)}");
    return 1;
}

TransferClipResult clipTransfer = TransferClip.Transfer(kimodo.Clip, vrm);
byte[] clipVrma = VrmaExporter.Export(vrm, clipTransfer);
VrmaClip clipReadBack = VrmaReader.Read(clipVrma);
if (!clipReadBack.IsValid || clipReadBack.Samples.Count != kimodo.Clip.FrameCount)
{
    Console.Error.WriteLine($"FAIL: VrmaReader.Read (clip) failed: {string.Join("; ", clipReadBack.Diagnostics)}");
    return 1;
}

TransferClipResult expandedTransfer = TransferClip.TransferExpanded(kimodo.Clip, vrm);
if (!expandedTransfer.Soma77Applied || expandedTransfer.FrameCount != kimodo.Clip.FrameCount)
{
    Console.Error.WriteLine("FAIL: TransferClip.TransferExpanded did not apply SOMA-77.");
    return 1;
}

Console.WriteLine(
    $"PASS: NuGetSmokeConsumer ran VrmSomaRetarget {actualVersion} from '{libAssembly.Location}' " +
    $"(avatar='{vrm.Definition.Name}', singleVrma={singleVrma.Length}B, clipFrames={clipReadBack.Samples.Count}, clipVrma={clipVrma.Length}B).");
return 0;
EOF

echo "[4/4] Building and running external consumer project..."
NUGET_PACKAGES="${CACHE_DIR}" "${DOTNET}" run \
    --project "${CONSUMER_DIR}/NuGetSmokeConsumer.csproj" \
    -c Release \
    -- \
    "${REPO_ROOT}/fixtures/Seed-san/Seed-san.vrm" \
    "${REPO_ROOT}/fixtures/producers/kimodo-somaskel77.npz" \
    "${VERSION}"
