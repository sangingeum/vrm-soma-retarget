#!/usr/bin/env bash
# Reproducible Unity + UniVRM visual validation wrapper.
# Verifies Unity project pins (6000.7.0f1, UniVRM v0.131.4) and local prerequisites,
# then executes the documented batch-mode harness or demo sequence render into
# git-ignored artifacts/unity-repro/<mode>/.
#
# Usage:
#   ./tools/unity-repro.sh --check-only [--cloth off|obi]
#   ./tools/unity-repro.sh [--mode harness|walk|pose_puppet|moving_chair|parkour] \
#                          [--cloth off|obi] [--every N] [--out <dir>] [--dry-run]
#
# Environment:
#   UNITY_BIN   Path to Unity 6000.7.0f1 editor binary (defaults to 'Unity' in PATH)
#   DOTNET      Path to dotnet CLI (defaults to 'dotnet' in PATH)

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
cd "${REPO_ROOT}"

EXPECTED_UNITY_VERSION="6000.7.0f1"
EXPECTED_UNIVRM_TAG="v0.131.4"
UNITY_BIN="${UNITY_BIN:-Unity}"
DOTNET="${DOTNET:-dotnet}"
MODE="harness"
CLOTH="off"
EVERY="1"
OUT_DIR=""
CHECK_ONLY=0
DRY_RUN=0

while [[ $# -gt 0 ]]; do
    case "$1" in
        --mode)
            [[ $# -ge 2 ]] || { echo "ERROR: --mode requires a value" >&2; exit 2; }
            MODE="$2"
            shift 2
            ;;
        --cloth)
            [[ $# -ge 2 ]] || { echo "ERROR: --cloth requires off|obi" >&2; exit 2; }
            CLOTH="$2"
            shift 2
            ;;
        --every)
            [[ $# -ge 2 ]] || { echo "ERROR: --every requires an integer" >&2; exit 2; }
            EVERY="$2"
            shift 2
            ;;
        --out)
            [[ $# -ge 2 ]] || { echo "ERROR: --out requires a directory" >&2; exit 2; }
            OUT_DIR="$2"
            shift 2
            ;;
        --check-only)
            CHECK_ONLY=1
            shift
            ;;
        --dry-run)
            DRY_RUN=1
            shift
            ;;
        -h|--help)
            sed -n '2,15p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'
            exit 0
            ;;
        *)
            echo "ERROR: unknown argument '$1'" >&2
            exit 2
            ;;
    esac
done

case "${MODE}" in
    harness|walk|pose_puppet|moving_chair|parkour|dynamic) ;;
    *) echo "ERROR: unsupported --mode '${MODE}' (expected harness|walk|pose_puppet|moving_chair|parkour|dynamic)" >&2; exit 2 ;;
esac

case "${CLOTH}" in
    off|obi) ;;
    *) echo "ERROR: unsupported --cloth '${CLOTH}' (expected off|obi)" >&2; exit 2 ;;
esac

[[ -n "${OUT_DIR}" ]] || OUT_DIR="${REPO_ROOT}/artifacts/unity-repro/${MODE}"

fail() {
    echo "FAIL: $*" >&2
    exit 1
}

ok() {
    echo "OK: $*"
}

# 1. Verify pinned Unity project files
VERSION_FILE="tools/unity-visual-check/ProjectSettings/ProjectVersion.txt"
MANIFEST_FILE="tools/unity-visual-check/Packages/manifest.json"
[[ -f "${VERSION_FILE}" ]] || fail "${VERSION_FILE} not found"
[[ -f "${MANIFEST_FILE}" ]] || fail "${MANIFEST_FILE} not found"

grep -q "m_EditorVersion: ${EXPECTED_UNITY_VERSION}" "${VERSION_FILE}" \
    || fail "${VERSION_FILE} does not pin Unity ${EXPECTED_UNITY_VERSION}"
ok "ProjectVersion.txt pins Unity ${EXPECTED_UNITY_VERSION}"

grep -q "UniVRM.git?path=/Packages/VRM10#${EXPECTED_UNIVRM_TAG}" "${MANIFEST_FILE}" \
    || fail "${MANIFEST_FILE} does not pin UniVRM ${EXPECTED_UNIVRM_TAG}"
ok "manifest.json pins UniVRM ${EXPECTED_UNIVRM_TAG}"

# 2. Verify optional Obi 7.2 local setup if requested
OBI_DIR="tools/unity-visual-check/Assets/Obi"
CSC_RSP="tools/unity-visual-check/Assets/csc.rsp"
OBI_INSTALLED=0
if [[ -d "${OBI_DIR}" && -f "${CSC_RSP}" ]] && grep -q -- '-define:OBI_PRESENT' "${CSC_RSP}"; then
    OBI_INSTALLED=1
fi

if [[ "${CLOTH}" == "obi" ]]; then
    if [[ "${OBI_INSTALLED}" -ne 1 ]]; then
        fail "--cloth obi requested, but local Obi 7.2 install (${OBI_DIR} + ${CSC_RSP} with -define:OBI_PRESENT) is absent"
    fi
    ok "local Obi 7.2 install and OBI_PRESENT define detected"
else
    ok "cloth mode is 'off' (VRM spring-bone skirt; local Obi installed=${OBI_INSTALLED})"
fi

# 3. Check Unity binary & display wrapper
UNITY_FOUND=0
if [[ -x "${UNITY_BIN}" ]] || command -v "${UNITY_BIN}" >/dev/null 2>&1; then
    UNITY_FOUND=1
    ok "Unity binary found (${UNITY_BIN})"
elif [[ "${CHECK_ONLY}" -eq 1 || "${DRY_RUN}" -eq 1 ]]; then
    echo "NOTE: Unity binary '${UNITY_BIN}' not found in PATH; set UNITY_BIN before running."
else
    fail "Unity binary '${UNITY_BIN}' not found; install Unity ${EXPECTED_UNITY_VERSION} and set UNITY_BIN (see docs/REPRODUCIBLE-VALIDATION.md)"
fi

DISPLAY_PREFIX=()
if [[ -z "${DISPLAY:-}" ]]; then
    if command -v xvfb-run >/dev/null 2>&1; then
        DISPLAY_PREFIX=(xvfb-run -a -s "-screen 0 1280x720x24")
        ok "headless mode: will wrap Unity with xvfb-run"
    elif [[ "${CHECK_ONLY}" -eq 1 || "${DRY_RUN}" -eq 1 ]]; then
        echo "NOTE: DISPLAY is unset and xvfb-run is not in PATH; install xvfb before running headless."
    else
        fail "DISPLAY is unset and xvfb-run is not installed (Unity visual check cannot use -nographics)"
    fi
else
    ok "DISPLAY='${DISPLAY}' set (no xvfb-run needed)"
fi

if [[ "${CHECK_ONLY}" -eq 1 ]]; then
    echo "Unity prerequisite check finished (mode=${MODE}, cloth=${CLOTH}, unity_found=${UNITY_FOUND})."
    exit 0
fi

# 4. Build generator & Unity command for the requested mode
GEN_ARGS=()
UNITY_ARGS=(
    -batchmode
    -projectPath "${REPO_ROOT}/tools/unity-visual-check"
)

if [[ "${MODE}" == "harness" ]]; then
    UNITY_ARGS+=(
        -executeMethod UnityVisualCheck.Editor.Harness.Run
        -vcOut "${OUT_DIR}"
        -logFile "${OUT_DIR}/harness.log"
    )
else
    DATA_DIR="${OUT_DIR}/data"
    FRAMES_DIR="${OUT_DIR}/frames"
    case "${MODE}" in
        walk)
            GEN_ARGS=(--clip tools/visual-clip-generator/source-clip-demo.json --out "${DATA_DIR}" --contact-ik --soma77)
            CAM_ARGS=(-vcDirection 0.80,0.10,0.60 -vcDistance 4.2 -vcFollow z -vcStripes off)
            ;;
        pose_puppet)
            GEN_ARGS=(--clip tools/visual-clip-generator/demo-clips/pose_puppet.json --out "${DATA_DIR}" --floor-clamp --soma77)
            CAM_ARGS=(-vcDirection 0.80,0.10,0.60 -vcDistance 5.6 -vcFollow xz -vcStripes off)
            ;;
        moving_chair)
            GEN_ARGS=(--clip tools/visual-clip-generator/demo-clips/moving_chair.json --out "${DATA_DIR}" --soma77)
            CAM_ARGS=(-vcDirection 0.89,0.10,0.44 -vcDistance 5.1 -vcFollow fixed -vcProps "${REPO_ROOT}/tools/visual-clip-generator/demo-clips/moving_chair.props.json")
            ;;
        parkour)
            GEN_ARGS=(--clip tools/visual-clip-generator/demo-clips/parkour.json --out "${DATA_DIR}" --floor-clamp --soma77)
            CAM_ARGS=(-vcDirection 1.00,0.10,0.00 -vcDistance 5.1 -vcFollow z -vcStripes off -vcProps "${REPO_ROOT}/tools/visual-clip-generator/demo-clips/parkour.props.json")
            ;;
        dynamic)
            GEN_ARGS=(--clip tools/visual-clip-generator/demo-clips/dynamic.json --out "${DATA_DIR}" --floor-clamp --soma77)
            CAM_ARGS=(-vcDirection 0.80,0.14,0.59 -vcDistance 6.4 -vcFollow xz -vcStripes off -vcProps "${REPO_ROOT}/tools/visual-clip-generator/demo-clips/dynamic.props.json")
            ;;
    esac

    UNITY_ARGS+=(
        -executeMethod UnityVisualCheck.Editor.Sequence.Run
        -vcData "${DATA_DIR}"
        -vcOut "${FRAMES_DIR}"
        -vcEvery "${EVERY}"
        "${CAM_ARGS[@]}"
        -vcSpringBones on
        -vcSpringGravity 0.3
        -vcSkirtCloth "${CLOTH}"
        -job-worker-count 1
        -logFile "${OUT_DIR}/${MODE}.log"
    )
fi

if [[ "${DRY_RUN}" -eq 1 ]]; then
    if [[ "${#GEN_ARGS[@]}" -gt 0 ]]; then
        echo "DRY-RUN generator: ${DOTNET} run --project tools/visual-clip-generator -c Release -- ${GEN_ARGS[*]}"
    fi
    echo "DRY-RUN unity: ${DISPLAY_PREFIX[*]} ${UNITY_BIN} ${UNITY_ARGS[*]}"
    exit 0
fi

mkdir -p "${OUT_DIR}"
if [[ "${#GEN_ARGS[@]}" -gt 0 ]]; then
    echo "[1/2] Generating clip data into ${OUT_DIR}/data..."
    "${DOTNET}" run --project tools/visual-clip-generator -c Release -- "${GEN_ARGS[@]}"
fi

echo "[2/2] Running Unity (${MODE})..."
"${DISPLAY_PREFIX[@]}" "${UNITY_BIN}" "${UNITY_ARGS[@]}"
echo "Unity reproduction run finished (outputs under ${OUT_DIR})."
