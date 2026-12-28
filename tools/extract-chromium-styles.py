#!/usr/bin/env python3
"""Reduces Chromium capture results (artifact `chromium-captures`, run-a/chromium) to the computed values the style tests compare:
tests/conformance/expected-chromium/<caseId>.json = {caseId, engine, elements:[{property: value}]}.
Usage: extract-chromium-styles.py <capture dir> <case id prefix>... (never edit the output by hand)."""
import json, os, sys
src, prefixes = sys.argv[1], sys.argv[2:]
out = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'tests/conformance/expected-chromium')
os.makedirs(out, exist_ok=True)
n = 0
for f in sorted(os.listdir(src)):
    if not f.endswith('.json') or not any(f.startswith(p) for p in prefixes):
        continue
    r = json.load(open(os.path.join(src, f)))
    elements = [e['styles'] for probe in r['probes'] for e in probe['elements']]
    eng = r['engine']
    json.dump({'caseId': r['caseId'], 'engine': f"{eng['name']} {eng['version']}", 'elements': elements}, open(os.path.join(out, f), 'w'), indent=1, sort_keys=True)
    open(os.path.join(out, f), 'a').write('\n')
    n += 1
print(n, 'files')
