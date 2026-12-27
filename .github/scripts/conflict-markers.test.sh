#!/usr/bin/env bash
# Checks conflict-markers.sh: each of the four markers fails the check, a
# longer run of the same character and a marker inside a line do not.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
git -C "$work" init -q
git -C "$work" config user.email test@example.invalid
git -C "$work" config user.name test

check() {
  local expected="$1" content="$2"
  printf '%s\n' "$content" > "$work/file.md"
  git -C "$work" add file.md
  git -C "$work" -c core.hooksPath=/dev/null commit -qm x --allow-empty --no-gpg-sign
  local actual=pass
  (cd "$work" && bash "$here/conflict-markers.sh" >/dev/null) || actual=fail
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
