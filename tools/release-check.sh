#!/usr/bin/env bash
# Pre-release check for vrm-soma-retarget.
# Verifies:
#   1. Clean git working tree on the main branch (unless --allow-dirty / --allow-branch).
#   2. Single valid SemVer 2.0.0 <Version> in Directory.Build.props (and matches optional arg).
#   3. Matching ## [X.Y.Z] - YYYY-MM-DD entry (plus ## [Unreleased]) in CHANGELOG.md.
#   4. Git tag vX.Y.Z points at HEAD (when --require-tag is passed, or if the tag already exists).
#
# Usage:
#   ./tools/release-check.sh [--require-tag] [--allow-dirty] [--allow-branch] [X.Y.Z]

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
cd "${REPO_ROOT}"

REQUIRE_TAG=0
ALLOW_DIRTY=0
ALLOW_BRANCH=0
EXPECTED_VERSION=""

for arg in "$@"; do
    case "${arg}" in
        --require-tag)
            REQUIRE_TAG=1
            ;;
        --allow-dirty)
            ALLOW_DIRTY=1
            ;;
        --allow-branch)
            ALLOW_BRANCH=1
            ;;
        -h|--help)
            sed -n '2,12p' "${BASH_SOURCE[0]}" | sed 's/^# \{0,1\}//'
            exit 0
            ;;
        -*)
            echo "ERROR: unknown option '${arg}'" >&2
            exit 2
            ;;
        *)
            if [[ -n "${EXPECTED_VERSION}" ]]; then
                echo "ERROR: unexpected extra argument '${arg}'" >&2
                exit 2
            fi
            EXPECTED_VERSION="${arg#v}"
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

# 1. Branch check
BRANCH="$(git rev-parse --abbrev-ref HEAD)"
if [[ "${ALLOW_BRANCH}" -eq 0 && "${BRANCH}" != "main" ]]; then
    fail "current branch is '${BRANCH}'; releases must be cut from 'main' (pass --allow-branch to override)"
fi
ok "branch is '${BRANCH}'"

# 2. Clean working tree check
DIRTY="$(git status --porcelain)"
if [[ -n "${DIRTY}" ]]; then
    if [[ "${ALLOW_DIRTY}" -eq 0 ]]; then
        echo "${DIRTY}" >&2
        fail "working tree is not clean (commit or stash changes first)"
    fi
    ok "working tree check skipped (--allow-dirty)"
else
    ok "working tree clean"
fi

# 3. Single <Version> in Directory.Build.props
PROPS_FILE="Directory.Build.props"
[[ -f "${PROPS_FILE}" ]] || fail "${PROPS_FILE} not found"

mapfile -t VERSION_LINES < <(grep -E '<Version>[^<]+</Version>' "${PROPS_FILE}" || true)
if [[ "${#VERSION_LINES[@]}" -ne 1 ]]; then
    fail "expected exactly 1 <Version> element in ${PROPS_FILE}, found ${#VERSION_LINES[@]}"
fi

VERSION="$(printf '%s\n' "${VERSION_LINES[0]}" | sed -E 's/.*<Version>([^<]+)<\/Version>.*/\1/' | tr -d '[:space:]')"
SEMVER_REGEX='^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(-[0-9A-Za-z-]+(\.[0-9A-Za-z-]+)*)?(\+[0-9A-Za-z-]+(\.[0-9A-Za-z-]+)*)?$'
if [[ ! "${VERSION}" =~ ${SEMVER_REGEX} ]]; then
    fail "Directory.Build.props <Version> '${VERSION}' is not valid SemVer 2.0.0"
fi
ok "${PROPS_FILE} <Version> is valid SemVer 2.0.0 (${VERSION})"

if [[ -n "${EXPECTED_VERSION}" && "${VERSION}" != "${EXPECTED_VERSION}" ]]; then
    fail "expected version '${EXPECTED_VERSION}', but ${PROPS_FILE} has '${VERSION}'"
fi
if [[ -n "${EXPECTED_VERSION}" ]]; then
    ok "requested version matches ${PROPS_FILE} (${VERSION})"
fi

# 4. CHANGELOG.md check
CHANGELOG_FILE="CHANGELOG.md"
[[ -f "${CHANGELOG_FILE}" ]] || fail "${CHANGELOG_FILE} not found"

grep -qx '## \[Unreleased\]' "${CHANGELOG_FILE}" || fail "${CHANGELOG_FILE} is missing a '## [Unreleased]' section"

ESCAPED_VERSION="$(printf '%s' "${VERSION}" | sed 's/[.[\*^$()+?{|]/\\&/g')"
if ! grep -Eq "^## \[${ESCAPED_VERSION}\] - [0-9]{4}-[0-9]{2}-[0-9]{2}$" "${CHANGELOG_FILE}"; then
    fail "${CHANGELOG_FILE} is missing a dated entry '## [${VERSION}] - YYYY-MM-DD'"
fi
ok "${CHANGELOG_FILE} contains [Unreleased] and dated entry for [${VERSION}]"

# 4b. UPM package version coherence check
UPM_PKG="unity/com.sangingeum.vrm-soma-retarget/package.json"
UPM_INFO="unity/com.sangingeum.vrm-soma-retarget/Runtime/VrmSomaRetargetRuntimeInfo.cs"
if [[ -f "${UPM_PKG}" ]]; then
    UPM_VERSION="$(grep -E '"version"[[:space:]]*:[[:space:]]*"[^"]+"' "${UPM_PKG}" | head -n 1 | sed -E 's/.*"version"[[:space:]]*:[[:space:]]*"([^"]+)".*/\1/')"
    if [[ "${UPM_VERSION}" != "${VERSION}" ]]; then
        fail "${UPM_PKG} version '${UPM_VERSION}' does not match ${PROPS_FILE} (${VERSION})"
    fi
    if [[ -f "${UPM_INFO}" ]] && ! grep -q "PackageVersion = \"${VERSION}\";" "${UPM_INFO}"; then
        fail "${UPM_INFO} PackageVersion does not match ${PROPS_FILE} (${VERSION})"
    fi
    ok "UPM package (${UPM_PKG}) version matches ${PROPS_FILE} (${VERSION})"
fi

# 5. Tag check
TAG="v${VERSION}"
if git rev-parse -q --verify "refs/tags/${TAG}" >/dev/null; then
    HEAD_SHA="$(git rev-parse HEAD)"
    TAG_SHA="$(git rev-parse "${TAG}^{commit}")"
    if [[ "${HEAD_SHA}" == "${TAG_SHA}" ]]; then
        ok "tag '${TAG}' points to HEAD (${HEAD_SHA:0:7})"
    elif [[ "${REQUIRE_TAG}" -eq 1 ]]; then
        fail "tag '${TAG}' points to ${TAG_SHA}, expected HEAD (${HEAD_SHA})"
    elif git merge-base --is-ancestor "${TAG_SHA}" "${HEAD_SHA}"; then
        ok "tag '${TAG}' (${TAG_SHA:0:7}) is an ancestor of HEAD (${HEAD_SHA:0:7}); post-release commit"
    else
        fail "tag '${TAG}' points to ${TAG_SHA}, which is not an ancestor of HEAD (${HEAD_SHA})"
    fi
elif [[ "${REQUIRE_TAG}" -eq 1 ]]; then
    fail "tag '${TAG}' does not exist (--require-tag was specified)"
else
    ok "tag '${TAG}' not yet created (ready to tag when releasing)"
fi

echo "Release check passed for v${VERSION}."
