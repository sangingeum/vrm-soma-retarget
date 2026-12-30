#!/usr/bin/env bash
# Builds VrmSomaRetarget (netstandard2.1, Release) and stages its compiled assembly plus
# required .NET Standard 2.1 System.Text.Json plugin dependencies into the UPM package.
#
# Usage:
#   ./tools/sync-unity-plugins.sh
#
# Environment:
#   DOTNET   Path to dotnet CLI (defaults to 'dotnet' in PATH)

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
cd "${REPO_ROOT}"

DOTNET="${DOTNET:-dotnet}"
PLUGIN_DIR="${REPO_ROOT}/unity/com.sangingeum.vrm-soma-retarget/Runtime/Plugins"
STAGE_DIR="$(mktemp -d)"
trap 'rm -rf "${STAGE_DIR}"' EXIT

mkdir -p "${PLUGIN_DIR}"

# Publish netstandard2.1 Release into a staging folder so MSBuild resolves the exact
# System.Text.Json transitive runtime closure from NuGet.
"${DOTNET}" publish src/VrmSomaRetarget/VrmSomaRetarget.csproj \
    -c Release \
    -f netstandard2.1 \
    -o "${STAGE_DIR}" \
    --nologo \
    -v minimal

# Copy VrmSomaRetarget core assembly + XML documentation.
cp -f "${STAGE_DIR}/VrmSomaRetarget.dll" "${PLUGIN_DIR}/VrmSomaRetarget.dll"
if [[ -f "${STAGE_DIR}/VrmSomaRetarget.xml" ]]; then
    cp -f "${STAGE_DIR}/VrmSomaRetarget.xml" "${PLUGIN_DIR}/VrmSomaRetarget.xml"
fi

# Copy System.Text.Json and its netstandard2.1 transitive dependencies that Unity 6000.x
# does not ship in its default .NET Standard 2.1 runtime profile.
# Note: Microsoft.Bcl.AsyncInterfaces and System.Runtime.CompilerServices.Unsafe are also
# staged here so standalone players (not just EditorExtensions) have the full closure.
BCL_DLLS=(
    "System.Text.Json.dll"
    "System.IO.Pipelines.dll"
    "System.Text.Encodings.Web.dll"
    "Microsoft.Bcl.AsyncInterfaces.dll"
    "System.Runtime.CompilerServices.Unsafe.dll"
)

for dll in "${BCL_DLLS[@]}"; do
    src="${STAGE_DIR}/${dll}"
    if [[ ! -f "${src}" ]]; then
        echo "ERROR: expected dependency '${dll}' not found in publish output '${STAGE_DIR}'" >&2
        exit 1
    fi
    cp -f "${src}" "${PLUGIN_DIR}/${dll}"
done

echo "Synced UPM plugins to ${PLUGIN_DIR}:"
ls -lh "${PLUGIN_DIR}"/*.dll
