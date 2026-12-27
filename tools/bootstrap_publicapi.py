#!/usr/bin/env python3
"""Appends the symbols reported as RS0016 in a build log to a PublicAPI.Unshipped.txt (see docs/PROGRESS.md, prompt 01 handoff)."""
import re, sys
log, target = sys.argv[1], sys.argv[2]
syms = set(re.findall(r"Symbol '(.*?)' is not part of the declared public API", open(log).read()))
existing = [l.rstrip('\n') for l in open(target)]
head = [l for l in existing if l.startswith('#')]
body = sorted(set(l for l in existing if l and not l.startswith('#')) | syms, key=lambda s: s)
open(target, 'w', newline='\n').write('\n'.join(head + body) + '\n')
print(len(syms), 'added')
