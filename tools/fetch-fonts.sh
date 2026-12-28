#!/usr/bin/env bash
# Downloads the conformance test fonts from their official repositories at pinned tags and verifies SHA-256.
# Usage: tools/fetch-fonts.sh [--check]
#   (no flag)  download release archives / raw files, verify every checksum, install into tests/conformance/fonts/
#   --check    only verify the files already present in tests/conformance/fonts/ (used by CI, no network)
# The pinned values below were computed on 2026-12-27 from the artefacts of the tags named here (trust on first use,
# recorded in docs/decisions/0019-conformance-harness.md). Any change needs a new tag, new checksums and an ADR update.
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
dest="$root/tests/conformance/fonts"
mkdir -p "$dest"

# name|sha256 of the installed file
installed=(
  "NotoSans-Regular.ttf|f3961a9cde016d41a4879aecda1474d3a36d6bf54fa0e4643de029cc2248b0e8"
  "NotoSans-Bold.ttf|87cb2d84472a7d66da659ee47b6cdb9552326e8c128245231f191b6ac72529d9"
  "NotoSans-Italic.ttf|678288f868807d4d64a6f3b51466871d117d915780381ce9d0ed4b3bcbd06d37"
  "NotoSansMono-Regular.ttf|b08581eed23b186c88738cebd46f40773650fbf8abc985d439a1642b6886af20"
  "Vazirmatn-Regular.ttf|b69fd4c680b8f3f225feabcc655a2c585d97627b8f5f5c0f9985e894069f3a56"
  "OFL-NotoSans.txt|cee9892f9f0cc8fe882c9e9537ee6a89621d86ee7ceaf70b02e2b2b1c25c061a"
  "OFL-NotoSansMono.txt|cee9892f9f0cc8fe882c9e9537ee6a89621d86ee7ceaf70b02e2b2b1c25c061a"
  "OFL-Vazirmatn.txt|17e355067c8284f47743a1ee3b1ef7ff684ff0601eda357f9353b10b3016ab31"
  "LiberationSerif-Regular.ttf|058ea80864aef09a23f45cbec2bb5400bc3dfbdea01c3f10538a21fcb497fb74"
  "LiberationSerif-Bold.ttf|d754ba427cfe0bca54ae052384baa8f842da5bd6550ad4da024ac441e7a7d5ce"
  "LiberationSerif-Italic.ttf|0e3dea9f8d613e006ccfa62201f33e265d19167bd0907725c3e145368b04fc2e"
  "LiberationSerif-BoldItalic.ttf|f17db8af71e24d2066b587546021d4f0b296be389512b658dec3c09affeb11a7"
  "LiberationMono-Regular.ttf|f2b83c763e8afd21709333370bed4774337fae82267937e2b5aea7e2fbd922c1"
  "OFL-Liberation.txt|93fed46019c38bbe566b479d22148e2e8a1e85ada614accb0211c37b2c61c19b"
)

noto_sans_zip="https://github.com/notofonts/latin-greek-cyrillic/releases/download/NotoSans-v2.015/NotoSans-v2.015.zip"
noto_sans_zip_sha="0c34df072a3fa7efbb7cbf34950e1f971a4447cffe365d3a359e2d4089b958f5"
noto_mono_zip="https://github.com/notofonts/latin-greek-cyrillic/releases/download/NotoSansMono-v2.015/NotoSansMono-v2.015.zip"
noto_mono_zip_sha="0ae8a469e7a4bcd2be9c340c3327c8caeb8455bc28d708a70ec3a7a824b8d455"
vazir_base="https://raw.githubusercontent.com/rastikerdar/vazirmatn/v33.003"

sha_of() { sha256sum "$1" | cut -d' ' -f1; }

verify_file() { # path expected
  local actual; actual="$(sha_of "$1")"
  if [ "$actual" != "$2" ]; then echo "CHECKSUM MISMATCH: $1 expected $2 actual $actual" >&2; return 1; fi
}

check_installed() {
  local entry name sha
  for entry in "${installed[@]}"; do
    name="${entry%%|*}"; sha="${entry##*|}"
    [ -f "$dest/$name" ] || { echo "missing $dest/$name" >&2; return 1; }
    verify_file "$dest/$name" "$sha"
  done
  echo "fonts OK: ${#installed[@]} files match their pinned SHA-256"
}

if [ "${1:-}" = "--check" ]; then check_installed; exit $?; fi

tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
fetch() { curl --fail --silent --show-error --location --retry 3 -o "$2" "$1"; }
installed_sha() { local e; for e in "${installed[@]}"; do [ "${e%%|*}" = "$1" ] && echo "${e##*|}"; done; }

fetch "$noto_sans_zip" "$tmp/ns.zip"; verify_file "$tmp/ns.zip" "$noto_sans_zip_sha"
fetch "$noto_mono_zip" "$tmp/nsm.zip"; verify_file "$tmp/nsm.zip" "$noto_mono_zip_sha"
unzip -oq "$tmp/ns.zip" 'NotoSans/unhinted/ttf/NotoSans-Regular.ttf' 'NotoSans/unhinted/ttf/NotoSans-Bold.ttf' 'NotoSans/unhinted/ttf/NotoSans-Italic.ttf' OFL.txt -d "$tmp/ns"
unzip -oq "$tmp/nsm.zip" 'NotoSansMono/unhinted/ttf/NotoSansMono-Regular.ttf' OFL.txt -d "$tmp/nsm"
fetch "$vazir_base/fonts/ttf/Vazirmatn-Regular.ttf" "$tmp/Vazirmatn-Regular.ttf"
fetch "$vazir_base/OFL.txt" "$tmp/OFL-Vazirmatn.txt"

for f in NotoSans-Regular NotoSans-Bold NotoSans-Italic; do cp "$tmp/ns/NotoSans/unhinted/ttf/$f.ttf" "$dest/$f.ttf"; done
cp "$tmp/nsm/NotoSansMono/unhinted/ttf/NotoSansMono-Regular.ttf" "$dest/"
cp "$tmp/Vazirmatn-Regular.ttf" "$dest/"
cp "$tmp/ns/OFL.txt" "$dest/OFL-NotoSans.txt"
cp "$tmp/nsm/OFL.txt" "$dest/OFL-NotoSansMono.txt"
cp "$tmp/OFL-Vazirmatn.txt" "$dest/OFL-Vazirmatn.txt"
# Liberation 2.1.5: what Chromium on the Linux CI runner resolves "Times New Roman" to (ADR-0029).
fetch "https://github.com/liberationfonts/liberation-fonts/files/7261482/liberation-fonts-ttf-2.1.5.tar.gz" "$tmp/lib.tgz"
verify_file "$tmp/lib.tgz" "7191c669bf38899f73a2094ed00f7b800553364f90e2637010a69c0e268f25d0"
tar xzf "$tmp/lib.tgz" -C "$tmp"
for f in LiberationSerif-Regular LiberationSerif-Bold LiberationSerif-Italic LiberationSerif-BoldItalic LiberationMono-Regular; do cp "$tmp/liberation-fonts-ttf-2.1.5/$f.ttf" "$dest/"; done
cp "$tmp/liberation-fonts-ttf-2.1.5/LICENSE" "$dest/OFL-Liberation.txt"
check_installed
