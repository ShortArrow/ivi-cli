#!/usr/bin/env bash
# Fails when a tracked file at the given revision (default HEAD) still holds
# a line git writes for a merge conflict: <<<<<<<, |||||||, ======= or
# >>>>>>> at the start of the line, alone or followed by a space.
set -euo pipefail
rev="${1:-HEAD}"
pattern='^(<{7}|\|{7}|={7}|>{7})( |$)'
if hits="$(git grep -nE "$pattern" "$rev" --)"; then
  printf '%s\n' "$hits" | while IFS= read -r hit; do
    echo "::error::conflict marker left in ${hit#"$rev":}"
  done
  exit 1
fi
echo "no conflict markers in $rev"
