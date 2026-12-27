#!/usr/bin/env python3
"""Validate that every relative Markdown link [text](path) in the given files/directories resolves.

Usage: check_doc_links.py PATH [PATH ...]   (a PATH is a .md file or a directory searched recursively)
Links inside fenced code blocks and inline code spans are ignored. Absolute URLs (any scheme) and pure
#fragment links are skipped; for 'path#fragment' only the path is checked. Paths starting with '/' are
resolved against the repository root (the parent of the 'tools' directory).
Exit status: 0 = all links resolve, 1 = at least one broken link, 2 = usage error.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
LINK = re.compile(r"!?\[(?:[^\[\]]|\[[^\]]*\])*\]\(\s*(<[^>]*>|[^)\s]+)(?:\s+(?:\"[^\"]*\"|'[^']*'))?\s*\)")
SCHEME = re.compile(r"^[A-Za-z][A-Za-z0-9+.-]*:")
INLINE_CODE = re.compile(r"`+[^`]*`+")


def iter_markdown(paths: list[Path]) -> list[Path]:
    files: list[Path] = []
    for path in paths:
        if path.is_dir():
            files.extend(sorted(path.rglob("*.md")))
        elif path.suffix.lower() == ".md":
            files.append(path)
    return files


def extract_links(text: str) -> list[tuple[int, str]]:
    links: list[tuple[int, str]] = []
    fence: str | None = None
    for number, line in enumerate(text.splitlines(), start=1):
        stripped = line.lstrip()
        marker = stripped[:3]
        if marker in ("```", "~~~"):
            if fence is None:
                fence = marker
            elif marker == fence:
                fence = None
            continue
        if fence is not None:
            continue
        for match in LINK.finditer(INLINE_CODE.sub("", line)):
            links.append((number, match.group(1).strip("<>")))
    return links


def check(files: list[Path], root: Path = REPO_ROOT) -> list[str]:
    problems: list[str] = []
    for file in files:
        for line, target in extract_links(file.read_text(encoding="utf-8")):
            if not target or target.startswith("#") or SCHEME.match(target):
                continue
            path_part = target.split("#", 1)[0].split("?", 1)[0]
            base = root if path_part.startswith("/") else file.parent
            resolved = (base / path_part.lstrip("/")).resolve()
            if not resolved.exists():
                problems.append(f"{file}:{line}: broken link '{target}'")
    return problems


def main(argv: list[str]) -> int:
    if not argv:
        print(__doc__)
        return 2
    files = iter_markdown([Path(a) for a in argv])
    if not files:
        print("no markdown files found")
        return 2
    problems = check(files)
    for problem in problems:
        print(problem)
    print(f"checked {len(files)} file(s): {len(problems)} broken link(s)")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
