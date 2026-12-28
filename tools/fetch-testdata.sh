#!/usr/bin/env bash
# Downloads the html5lib-tests corpus and the css-parsing-tests corpus (CC0) (MIT licence, https://github.com/html5lib/html5lib-tests) at pinned commits into tests/testdata/.
# The directory is gitignored and re-fetched in CI. Tree-construction tests were moved to web-platform-tests upstream
# (commit 224991e); the last commit that still contains the .dat files is pinned separately (see ADR-0020).
set -euo pipefail
TOKENIZER_COMMIT=c5495c539ca8a79c3c5107f5f14010bcff9a35d5
TREE_COMMIT=9329e64694e7835d0dcff9811e22856ef6ad16f9
root="$(cd "$(dirname "$0")/.." && pwd)"
fetch() {
  local dir="$1" commit="$2"
  if [ -f "$dir/.commit" ] && [ "$(cat "$dir/.commit")" = "$commit" ]; then echo "up to date: $dir"; return; fi
  rm -rf "$dir"; mkdir -p "$dir"
  git -C "$dir" init -q
  git -C "$dir" fetch -q --depth 1 https://github.com/html5lib/html5lib-tests.git "$commit"
  git -C "$dir" checkout -q FETCH_HEAD
  rm -rf "$dir/.git"
  echo "$commit" > "$dir/.commit"
  echo "fetched $dir @ $commit"
}
fetch "$root/tests/testdata/html5lib-tokenizer" "$TOKENIZER_COMMIT"
fetch "$root/tests/testdata/html5lib-tree" "$TREE_COMMIT"

# css-parsing-tests (Simon Sapin, CC0 1.0, https://github.com/SimonSapin/css-parsing-tests), pinned commit; see ADR-0022.
CSS_PARSING_COMMIT=203ce36bffd617db7f118c551e32794561fb273d
fetch_css() {
  local dir="$1" commit="$2"
  if [ -f "$dir/.commit" ] && [ "$(cat "$dir/.commit")" = "$commit" ]; then echo "up to date: $dir"; return; fi
  rm -rf "$dir"; mkdir -p "$dir"
  git -C "$dir" init -q
  git -C "$dir" fetch -q --depth 1 https://github.com/SimonSapin/css-parsing-tests.git "$commit"
  git -C "$dir" checkout -q FETCH_HEAD
  rm -rf "$dir/.git"
  echo "$commit" > "$dir/.commit"
  echo "fetched $dir @ $commit"
}
fetch_css "$root/tests/testdata/css-parsing-tests" "$CSS_PARSING_COMMIT"

# Unicode LineBreakTest.txt (Unicode License v3, https://www.unicode.org/license.txt). Version = ICU 78 used by Chromium (ADR-0029).
UCD=17.0.0
mkdir -p "$root/tests/testdata/ucd"
if [ ! -f "$root/tests/testdata/ucd/LineBreakTest-$UCD.txt" ]; then
  curl -fsSL --retry 3 "https://www.unicode.org/Public/$UCD/ucd/auxiliary/LineBreakTest.txt" -o "$root/tests/testdata/ucd/LineBreakTest-$UCD.txt"
  echo "fetched LineBreakTest $UCD"
fi
