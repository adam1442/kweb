#!/usr/bin/env python3
"""Reduces a comparer report.json to the fields the matrix tool reads (the committed evidence of the support matrix).

Usage: slim-report.py <report.json> <out.json>
The input must come from a CI compare job (or the same commands run on its Chromium capture). Never edit the output.
"""
import json
import sys

report = json.load(open(sys.argv[1], encoding="utf-8"))
slim = {
    "schema": report["schema"],
    "generatedAt": report["generatedAt"],
    "reference": report["reference"],
    "candidate": report["candidate"],
    "cases": [{k: c[k] for k in ("id", "verdict", "features")} for c in report["cases"]],
}
text = json.dumps(slim, separators=(",", ":")).replace('{"id"', '\n{"id"')
open(sys.argv[2], "w", encoding="utf-8", newline="\n").write(text + "\n")
