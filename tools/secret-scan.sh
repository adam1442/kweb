#!/usr/bin/env bash
# Fails when a tracked file contains something that looks like a GitHub token, or an assignment of a
# non-placeholder value to KWEB_GH_TOKEN. Prints file names only, never the matching text.
set -uo pipefail
cd "$(git rev-parse --show-toplevel)"

# The patterns are assembled from quoted pieces so that this file does not match itself.
TOKEN_PATTERN='gh[pousr]'_'[A-Za-z0-9]{20,}|github'_'pat'_'[A-Za-z0-9_]{20,}'
ASSIGN_PATTERN='KWEB_GH_TOKEN=['"'"'"]?[A-Za-z0-9_]{8,}'
PLACEHOLDER_WORDS='placeholder|redacted|your[_-]?token|example|xxxx|changeme'

status=0

if files=$(git grep -lIE "$TOKEN_PATTERN" -- . 2>/dev/null) && [ -n "$files" ]; then
  echo "SECRET PATTERN (GitHub token format) found in:"
  echo "$files"
  status=1
fi

# Assignments: list a file only when at least one matching line is not an obvious placeholder.
while IFS= read -r file; do
  [ -z "$file" ] && continue
  if git grep -hIE "$ASSIGN_PATTERN" -- "$file" | grep -viE "$PLACEHOLDER_WORDS" | grep -q .; then
    echo "KWEB_GH_TOKEN assigned a non-placeholder value in: $file"
    status=1
  fi
done < <(git grep -lIE "$ASSIGN_PATTERN" -- . 2>/dev/null || true)

if [ "$status" -eq 0 ]; then
  echo "scan clean"
fi
exit "$status"
