#!/usr/bin/env python3
"""Check relative file links and GitHub-style heading anchors across tracked Markdown files.

Uses only the Python standard library so it runs hermetically in CI and locally.
"""

from __future__ import annotations

import os
import re
import subprocess
import sys
import urllib.parse


def tracked_markdown_files(repo_root: str) -> list[str]:
    result = subprocess.run(
        ["git", "-C", repo_root, "ls-files", "*.md"],
        check=True,
        capture_output=True,
        text=True,
    )
    return sorted(line.strip() for line in result.stdout.splitlines() if line.strip())


def github_slug(heading: str) -> str:
    # Strip inline markdown links [label](url) -> label and inline code backticks.
    text = re.sub(r"\[([^\]]+)\]\([^\)]+\)", r"\1", heading.strip())
    text = text.replace("`", "")
    text = text.lower()
    # GitHub heading slug algorithm: keep word chars, spaces, hyphens; drop punctuation.
    text = re.sub(r"[^\w\s-]", "", text)
    text = re.sub(r"\s", "-", text)
    return text


def collect_heading_slugs(md_path: str) -> set[str]:
    slugs: set[str] = set()
    counts: dict[str, int] = {}
    in_fence = False
    fence_char = ""
    fence_len = 0

    with open(md_path, encoding="utf-8") as handle:
        for raw_line in handle:
            stripped = raw_line.lstrip()
            fence_match = re.match(r"^(`{3,}|~{3,})", stripped)
            if fence_match:
                marker = fence_match.group(1)
                if not in_fence:
                    in_fence = True
                    fence_char = marker[0]
                    fence_len = len(marker)
                elif marker[0] == fence_char and len(marker) >= fence_len and stripped.strip() == marker:
                    in_fence = False
                continue
            if in_fence:
                continue

            heading_match = re.match(r"^#{1,6}\s+(.*)$", raw_line)
            if not heading_match:
                continue
            base = github_slug(heading_match.group(1))
            if not base:
                continue
            seen = counts.get(base, 0)
            slug = base if seen == 0 else f"{base}-{seen}"
            counts[base] = seen + 1
            slugs.add(slug)

    return slugs


def strip_fenced_and_inline_code(text: str) -> str:
    # Remove fenced code blocks line-by-line (preserving line numbers).
    lines = text.splitlines(keepends=True)
    out: list[str] = []
    in_fence = False
    fence_char = ""
    fence_len = 0
    for line in lines:
        stripped = line.lstrip()
        fence_match = re.match(r"^(`{3,}|~{3,})", stripped)
        if fence_match:
            marker = fence_match.group(1)
            if not in_fence:
                in_fence = True
                fence_char = marker[0]
                fence_len = len(marker)
                out.append("\n")
                continue
            if marker[0] == fence_char and len(marker) >= fence_len and stripped.strip() == marker:
                in_fence = False
                out.append("\n")
                continue
        if in_fence:
            out.append("\n")
        else:
            # Blank out inline `code` spans so code literals are not treated as links.
            out.append(re.sub(r"`[^`\n]+`", "", line))
    return "".join(out)


def main() -> int:
    repo_root = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
    files = tracked_markdown_files(repo_root)
    if not files:
        print("FAIL: no tracked markdown files found", file=sys.stderr)
        return 1

    slug_cache: dict[str, set[str]] = {}
    errors: list[str] = []
    checked = 0

    link_re = re.compile(r"!?\[[^\]]*\]\(([^)\s]+)(?:\s+\"[^\"]*\")?\)")

    for rel in files:
        path = os.path.join(repo_root, rel)
        with open(path, encoding="utf-8") as handle:
            content = handle.read()
        cleaned = strip_fenced_and_inline_code(content)

        for lineno, line in enumerate(cleaned.splitlines(), start=1):
            for match in link_re.finditer(line):
                raw_target = match.group(1).strip()
                if raw_target.startswith(("http://", "https://", "mailto:", "tel:")):
                    continue
                checked += 1

                if raw_target.startswith("#"):
                    target_path = path
                    anchor = urllib.parse.unquote(raw_target[1:])
                elif "#" in raw_target:
                    rel_part, anchor_part = raw_target.split("#", 1)
                    rel_part = urllib.parse.unquote(rel_part)
                    anchor = urllib.parse.unquote(anchor_part)
                    target_path = os.path.normpath(os.path.join(os.path.dirname(path), rel_part))
                else:
                    rel_part = urllib.parse.unquote(raw_target)
                    anchor = None
                    target_path = os.path.normpath(os.path.join(os.path.dirname(path), rel_part))

                if not os.path.exists(target_path):
                    errors.append(f"{rel}:{lineno}: broken relative link '{raw_target}'")
                    continue

                if anchor and os.path.isfile(target_path) and target_path.endswith(".md"):
                    if target_path not in slug_cache:
                        slug_cache[target_path] = collect_heading_slugs(target_path)
                    if anchor not in slug_cache[target_path]:
                        target_rel = os.path.relpath(target_path, repo_root)
                        errors.append(f"{rel}:{lineno}: missing anchor '#{anchor}' in '{target_rel}'")

    if errors:
        for err in errors:
            print(f"FAIL: {err}", file=sys.stderr)
        print(f"Markdown link check failed: {len(errors)} error(s) across {len(files)} file(s).", file=sys.stderr)
        return 1

    print(f"OK: {checked} relative links/anchors verified across {len(files)} tracked markdown files.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
