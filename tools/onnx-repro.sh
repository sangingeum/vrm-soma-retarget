#!/usr/bin/env bash
# Reproducible MotionBricks SOMA ONNX validation wrapper.
# Verifies prerequisites and the pinned model SHA-256 without downloading models
# or writing into tracked paths (all outputs go under git-ignored artifacts/).
#
# Usage:
#   ./tools/onnx-repro.sh --check-only [--model <path>]
#   ./tools/onnx-repro.sh --model <path/to/mmm_v6_soma_fp32.onnx> [--with-demos] [--out <dir>]
#
# Environment:
#   MOTIONBRICKS_MODEL  Path to mmm_v6_soma_fp32.onnx (alternative to --model)

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
cd "${REPO_ROOT}"

EXPECTED_SHA256="856419dc72aeb14e591eebf4dd0ea05734a2506ddb00bcd39dd6dac2ad60f4fb"
MODEL_PATH="${MOTIONBRICKS_MODEL:-}"
CHECK_ONLY=0
WITH_DEMOS=0
OUT_DIR="artifacts/onnx-repro"

while [[ $# -gt 0 ]]; do
    case "$1" in
        --model)
            [[ $# -ge 2 ]] || { echo "ERROR: --model requires a path" >&2; exit 2; }
            MODEL_PATH="$2"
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
        --with-demos)
            WITH_DEMOS=1
            shift
            ;;
        -h|--help)
            sed -n '2,12p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'
            exit 0
            ;;
        *)
            echo "ERROR: unknown argument '$1'" >&2
            exit 2
            ;;
    esac
done

fail() {
    echo "FAIL: $*" >&2
    exit 1
}

ok() {
    echo "OK: $*"
}

command -v uv >/dev/null 2>&1 || fail "'uv' not found in PATH"
command -v python3 >/dev/null 2>&1 || fail "'python3' not found in PATH"
ok "uv ($(uv --version)) and python3 ($(python3 --version)) available"

for req in \
    "docs/validation/motionbricks_check.py" \
    "docs/validation/motionbricks_input.json" \
    "tools/motionbricks-demo/generate.py"; do
    [[ -f "${req}" ]] || fail "required repo file missing: ${req}"
done
ok "MotionBricks validation scripts and input fixture present"

echo "[1/3] Running model-free MotionBricks generator unit tests..."
uv run --with numpy python -m unittest discover -s tools/motionbricks-demo -p "test_*.py" -v
ok "model-free generator unit tests passed"

if [[ -n "${MODEL_PATH}" ]]; then
    [[ -f "${MODEL_PATH}" ]] || fail "ONNX model not found at '${MODEL_PATH}'"
    ACTUAL_SHA256="$(sha256sum "${MODEL_PATH}" | awk '{print $1}')"
    if [[ "${ACTUAL_SHA256}" != "${EXPECTED_SHA256}" ]]; then
        fail "ONNX model SHA-256 mismatch: expected ${EXPECTED_SHA256}, got ${ACTUAL_SHA256}"
    fi
    ok "ONNX model SHA-256 matches pin (${EXPECTED_SHA256})"
elif [[ "${CHECK_ONLY}" -eq 1 ]]; then
    ok "no --model / MOTIONBRICKS_MODEL supplied; skipping model hash check (--check-only)"
    echo "Prerequisite check passed (model-free)."
    exit 0
else
    fail "ONNX model path is required: pass --model <path/to/mmm_v6_soma_fp32.onnx> or set MOTIONBRICKS_MODEL (see docs/REPRODUCIBLE-VALIDATION.md)"
fi

if [[ "${CHECK_ONLY}" -eq 1 ]]; then
    echo "Prerequisite check passed (model verified)."
    exit 0
fi

mkdir -p "${OUT_DIR}"

echo "[2/3] Running single-request ONNX convention check..."
uv run --with onnxruntime --with numpy python docs/validation/motionbricks_check.py \
    --model "${MODEL_PATH}" \
    --input docs/validation/motionbricks_input.json \
    --dump-frames "${OUT_DIR}/frames.json"
ok "single-request ONNX check completed (frames dumped to ${OUT_DIR}/frames.json)"

if [[ "${WITH_DEMOS}" -eq 1 ]]; then
    DEMO_OUT="${OUT_DIR}/demo-clips"
    mkdir -p "${DEMO_OUT}"
    echo "[3/3] Regenerating MotionBricks demo clips into ${DEMO_OUT}..."
    uv run --with onnxruntime --with numpy python tools/motionbricks-demo/generate.py \
        --model "${MODEL_PATH}" \
        --out "${DEMO_OUT}"
    echo "Comparing generated demo-clip SHA-256s against committed clips:"
    for clip in moving_chair.json parkour.json pose_puppet.json dynamic.json; do
        gen_sha="$(sha256sum "${DEMO_OUT}/${clip}" | awk '{print $1}')"
        ref_sha="$(sha256sum "tools/visual-clip-generator/demo-clips/${clip}" | awk '{print $1}')"
        if [[ "${gen_sha}" == "${ref_sha}" ]]; then
            ok "${clip} matches committed SHA-256 (${gen_sha})"
        else
            echo "WARN: ${clip} SHA-256 differs (generated ${gen_sha} vs committed ${ref_sha})" >&2
        fi
    done
else
    echo "[3/3] Skipping demo-clip regeneration (pass --with-demos to run tools/motionbricks-demo/generate.py)."
fi

echo "ONNX reproduction run finished (outputs under ${OUT_DIR})."
