#!/usr/bin/env bash
# Fails when a tracked file still holds a line git writes for a merge
# conflict: <<<<<<<, |||||||, ======= or >>>>>>> at the start of the line,
# alone or followed by a space.
# Usage: conflict-markers.sh [REV | --cached]
#   REV       read the files at that revision (default HEAD)
#   --cached  read the staged files in the index
set -euo pipefail
target="${1:-HEAD}"
pattern='^(<{7}|\|{7}|={7}|>{7})( |$)'
if [[ "$target" == --cached ]]; then
  hits_cmd=(git grep --cached -nE -e "$pattern" --)
  prefix=""
else
  hits_cmd=(git grep -nE -e "$pattern" "$target" --)
  prefix="$target:"
fi
if hits="$("${hits_cmd[@]}")"; then
  printf '%s\n' "$hits" | while IFS= read -r hit; do
    echo "::error::conflict marker left in ${hit#"$prefix"}"
  done
  exit 1
fi
echo "no conflict markers in $target"
