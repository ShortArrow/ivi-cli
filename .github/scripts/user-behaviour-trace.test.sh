#!/usr/bin/env bash
# Checks user-behaviour-trace.sh: every test a row names exists, and every
# test carrying a UserAction trait is named by the row whose ID it carries.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
dir="$(mktemp -d)"
trap 'rm -rf "$dir"' EXIT

doc() {
  cat >"$dir/doc.md" <<EOF
# User behaviour

### visa query
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VI-query-01 | psu1 answers | \`visa query psu1 "*IDN?"\` | response on stdout | VisaQueryUserActions.An_explicit_alias_prints_the_response | no | |
| VI-query-02 | current device | \`visa query "*IDN?"\` | response on stdout | QueryHandlerTests.Implicit_device_answers (handler only) | no | |
| VI-query-03 | none | \`visa query\` | usage error | — | unknown | |
$1
EOF
}

tests() {
  printf '%s\n' "$@" >"$dir/tests.tsv"
}

failures=0
expect() {
  local name="$1" want="$2" out status=0
  out="$("$here/user-behaviour-trace.sh" "$dir/tests.tsv" "$dir/doc.md" 2>&1)" || status=$?
  if [ "$want" = pass ] && [ "$status" -ne 0 ]; then
    echo "FAIL: $name: want pass, got exit $status: $out"
    failures=$((failures + 1))
  elif [ "$want" != pass ] && { [ "$status" -eq 0 ] || ! grep -qF -- "$want" <<<"$out"; }; then
    echo "FAIL: $name: want failure naming '$want', got exit $status: $out"
    failures=$((failures + 1))
  fi
}

all_tests=(
  $'VisaQueryUserActions.An_explicit_alias_prints_the_response\tVI-query-01'
  $'QueryHandlerTests.Implicit_device_answers\t'
  $'Unrelated.Some_test\t'
)

doc ''
tests "${all_tests[@]}"
expect "matching table and tests" pass

tests $'VisaQueryUserActions.An_explicit_alias_prints_the_response\tVI-query-01' $'Unrelated.Some_test\t'
expect "a row naming a test that does not exist" "QueryHandlerTests.Implicit_device_answers"
expect "the row naming a missing test is named" "VI-query-02"

tests "${all_tests[@]}" $'VisaQueryUserActions.A_current_device_answers\tVI-query-03'
expect "a tagged test its row does not name" "VisaQueryUserActions.A_current_device_answers"

tests "${all_tests[@]}" $'VisaQueryUserActions.Orphan\tVI-query-99'
expect "a test tagged with an ID no row has" "VI-query-99"

tests $'VisaQueryUserActions.An_explicit_alias_prints_the_response\t' $'QueryHandlerTests.Implicit_device_answers\t'
expect "a row naming an untagged scenario test still passes" pass

doc '| VI-query-04 | x | `y` | z | Twice.Named_test; QueryHandlerTests.Implicit_device_answers | no | |'
tests "${all_tests[@]}" $'Twice.Named_test\t'
expect "a row naming two tests" pass

tests "${all_tests[@]}"
expect "the second of two named tests missing" "Twice.Named_test"

doc '| VI-query-05 | x | see cli-reference.md | z | — (docs silent) | unknown | |'
tests "${all_tests[@]}"
expect "file names in other cells are not tests" pass

if [ "$failures" -gt 0 ]; then
  echo "$failures case(s) failed"
  exit 1
fi
echo "user-behaviour-trace: all cases pass"
