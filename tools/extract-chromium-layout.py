#!/usr/bin/env python3
"""Extracts the geometry of the layout-block captures into tests/conformance/expected-layout/.

Usage: extract-chromium-layout.py <chromium capture dir>. The conformance workflow runs this on a fresh capture and fails
when the checked-in file differs, so the expectations are provably Chromium's output and never edited by hand.
"""
import json
import pathlib
import sys

ROOT = pathlib.Path(__file__).resolve().parents[1]
OUT = ROOT / "tests/conformance/expected-layout/layout-block.json"


def main(capture):
    cases = {}
    for file in sorted(pathlib.Path(capture).glob("layout-block.*.json")):
        result = json.loads(file.read_text(encoding="utf-8"))
        for probe in result["probes"]:
            for element in probe["elements"]:
                del element["textFragments"]
        cases[result["caseId"]] = {"document": result["document"], "probes": result["probes"]}
    if not cases:
        sys.exit("no layout-block captures in " + capture)
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text("{\n" + ",\n".join(f"{json.dumps(k)}: {json.dumps(v, separators=(',', ':'))}" for k, v in cases.items()) + "\n}\n", encoding="utf-8")
    print(f"{len(cases)} cases")


if __name__ == "__main__":
    main(sys.argv[1])
