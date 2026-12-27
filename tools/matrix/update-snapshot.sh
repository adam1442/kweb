#!/usr/bin/env bash
# Refreshes tools/matrix/snapshot from the pinned npm packages (needs network and npm).
# Usage: tools/matrix/update-snapshot.sh   -- versions and integrity values come from snapshot/VERSIONS.json.
# To move to newer data: change VERSIONS.json (version + integrity from `npm view <pkg>@<ver> dist.integrity`), run this script,
# then `dotnet run --project tools/matrix -- import-webref ...` and commit the result with an ADR note.
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
for pkg in @webref/css @webref/elements; do
  ver="$(python3 -c "import json,sys;print(json.load(open('$here/snapshot/VERSIONS.json'))['packages']['$pkg']['version'])")"
  want="$(python3 -c "import json,sys;print(json.load(open('$here/snapshot/VERSIONS.json'))['packages']['$pkg']['integrity'])")"
  got="$(npm view "$pkg@$ver" dist.integrity)"
  [ "$got" = "$want" ] || { echo "integrity mismatch for $pkg@$ver" >&2; exit 1; }
  (cd "$tmp" && npm pack "$pkg@$ver" --silent >/dev/null)
done
(cd "$tmp" && for f in *.tgz; do mkdir -p "x-$f" && tar -xzf "$f" -C "x-$f"; done)
cp "$tmp"/x-webref-css-*.tgz/package/css.json "$here/snapshot/css.json"
cp "$tmp"/x-webref-elements-*.tgz/package/html.json "$tmp"/x-webref-elements-*.tgz/package/html-ruby-extensions.json "$here/snapshot/elements/"
echo "snapshot updated"
