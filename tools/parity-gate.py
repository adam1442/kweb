#!/usr/bin/env python3
"""Gate for the kweb-vs-Chromium report.

Usage: parity-gate.py <report.json> <known-gaps.txt> [summary.md]

Fails when a case fails that is not listed as a known gap, when a listed case passes (promote it), or when a listed
case no longer exists. Prints a per-feature pass table and the measured findings of every gap.
"""
import collections
import json
import sys


def main() -> int:
    report = json.load(open(sys.argv[1], encoding="utf-8"))
    gaps = {}
    for line in open(sys.argv[2], encoding="utf-8"):
        line = line.strip()
        if line and not line.startswith("#"):
            case, _, reason = line.partition(" ")
            gaps[case] = reason
    out = []
    features = collections.defaultdict(lambda: [0, 0])
    unexpected, promoted, known = [], [], []
    seen = set()
    for case in report["cases"]:
        seen.add(case["id"])
        ok = case["verdict"] == "pass"
        for feature in {f.split("#")[0] for f in case.get("features", [])}:
            features[feature][0] += ok
            features[feature][1] += 1
        findings = "; ".join(str(f) for f in case.get("findings", [])[:2]).replace("|", "\\|")[:200]
        if ok and case["id"] in gaps:
            promoted.append(case["id"])
        elif not ok:
            (known if case["id"] in gaps else unexpected).append((case["id"], findings))
    stale = sorted(set(gaps) - seen)
    passed = sum(c["verdict"] == "pass" for c in report["cases"])
    out.append(f"## kweb parity: {passed}/{len(report['cases'])} cases pass\n")
    out.append("| Feature | Passing | Cases |\n|---|---|---|")
    out += [f"| `{name}` | {p} | {t} |" for name, (p, t) in sorted(features.items())]
    for title, rows in (("Unexpected failures", unexpected), ("Known gaps", known)):
        out.append(f"\n### {title} ({len(rows)})\n\n| Case | Measured difference |\n|---|---|")
        out += [f"| {c} | {f} |" for c, f in rows]
    if promoted:
        out.append("\n### Listed as gap but passing (remove from the list)\n\n" + ", ".join(promoted))
    if stale:
        out.append("\n### Listed cases that do not exist\n\n" + ", ".join(stale))
    text = "\n".join(out) + "\n"
    if len(sys.argv) > 3:
        with open(sys.argv[3], "a", encoding="utf-8") as summary:
            summary.write(text)
    print(f"{passed}/{len(report['cases'])} pass")
    for c, f in unexpected:
        print(f"UNEXPECTED {c}: {f}")
    for c in promoted:
        print(f"PASSES BUT LISTED {c}")
    for c in stale:
        print(f"STALE {c}")
    return 1 if unexpected or promoted or stale else 0


if __name__ == "__main__":
    sys.exit(main())
