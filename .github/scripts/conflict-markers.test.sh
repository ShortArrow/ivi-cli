#!/usr/bin/env bash
# Checks conflict-markers.sh: each of the four markers fails the check, a
# longer run of the same character and a marker inside a line do not.
# The file is staged in a temporary repository and read from the index, so
# no commit is made.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
git -C "$work" init -q

check() {
  local expected="$1" content="$2"
  printf '%s\n' "$content" > "$work/file.md"
  git -C "$work" add file.md
  local actual=pass
  (cd "$work" && bash "$here/conflict-markers.sh" --cached >/dev/null) || actual=fail
  if [[ "$actual" != "$expected" ]]; then
    echo "expected $expected, got $actual for: $content" >&2
    exit 1
  fi
}

check fail '<<<<<<< HEAD'
check fail '||||||| 160daa0'
check fail '======='
check fail '>>>>>>> origin/main'
check pass '========'
check pass 'text <<<<<<< HEAD'
check pass 'plain text'
echo "conflict-markers rules ok"
