#!/usr/bin/env bash
# Checks docs/user-behaviour.md against the tests. Fails when a row's
# "Pinned by" cell names a test that does not exist, or when a test carrying
# a UserAction trait is not named by the row whose ID the trait gives.
#
# A test name is Class.Method, where Method contains an underscore, as every
# test method in this repository does; other words in the cell are notes.
#
# Usage: user-behaviour-trace.sh <tests-file> <user-behaviour.md>
# The tests file has one line per test: "<Class.Method><TAB><IDs>", where
# <IDs> is the comma-separated values of the test's UserAction traits, or
# empty.
set -euo pipefail
tests_file="$1"
doc="$2"

# Prints "<ID><TAB><test name>" for each test a row's Pinned by cell names.
cited() {
  awk -F'|' '
    /^[|] *:?-{3,}/ { body = header; next }
    /^[|]/ && !body {
      id = 0; pin = 0
      for (i = 2; i < NF; i++) {
        cell = $i; gsub(/^ +| +$/, "", cell)
        if (cell == "ID") id = i
        if (cell == "Pinned by") pin = i
      }
      header = (id && pin); next
    }
    /^[|]/ && body {
      rowid = $id; gsub(/^ +| +$/, "", rowid)
      cell = $pin
      while (match(cell, /[A-Z][A-Za-z0-9]*[.][A-Z][A-Za-z0-9]*_[A-Za-z0-9_]*/)) {
        print rowid "\t" substr(cell, RSTART, RLENGTH)
        cell = substr(cell, RSTART + RLENGTH)
      }
      next
    }
    !/^[|]/ { body = 0 }
  ' "$doc"
}

errors=0
pairs="$(cited)"
names="$(cut -f1 "$tests_file")"

while IFS=$'\t' read -r id test; do
  [ -n "$test" ] || continue
  if ! grep -qxF -- "$test" <<<"$names"; then
    echo "::error::$id names $test, which is not a test."
    errors=$((errors + 1))
  fi
done <<<"$pairs"

while IFS=$'\t' read -r test ids; do
  [ -n "$ids" ] || continue
  IFS=',' read -ra list <<<"$ids"
  for id in "${list[@]}"; do
    if ! grep -qxF -- "$id"$'\t'"$test" <<<"$pairs"; then
      if cut -f1 <<<"$pairs" | grep -qxF -- "$id" || grep -qE "^[|] *$id *[|]" "$doc"; then
        echo "::error::$test carries UserAction $id, but row $id does not name it."
      else
        echo "::error::$test carries UserAction $id, and no row has that ID."
      fi
      errors=$((errors + 1))
    fi
  done
done <"$tests_file"

if [ "$errors" -gt 0 ]; then
  echo "$errors problem(s) between docs/user-behaviour.md and the tests."
  exit 1
fi
