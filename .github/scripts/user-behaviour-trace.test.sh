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

printf '| ID | Tests |\n|---|---|\n| VI-query-01 | Unrelated.Some_test |\n' >"$dir/doc.md"
tests $'Unrelated.Some_test\t'
expect "a document whose table lost its Pinned by column is still read" pass
tests $'Other.Some_test\t'
expect "a missing test in a table without the Pinned by column" "Unrelated.Some_test"

doc ''
tests "${all_tests[@]}" $'VisaQueryUserActions.Two_rows\tVI-query-01,VI-query-02'
expect "a test tagged with two IDs is checked against the second" "VI-query-02, but row"

row='| VI-query-06 | x | `y` | z |'
tests "${all_tests[@]}"
doc "$row QueryHandlerTests.Implicit_device_answers; …Implicit_gone | no | |"
expect "a shortened test name" "Implicit_gone, which is not a full"

doc "$row QueryHandlerTests.mTLS_gone | no | |"
expect "a missing test whose method starts in lower case" "QueryHandlerTests.mTLS_gone"

doc "$row GoneTests (class) | no | |"
expect "a test class that does not exist" "GoneTests, which is not a test class"

doc "$row QueryHandlerTests (class) | no | |"
expect "a test class that exists" pass

doc '| VI-query-07 | psu1 \| psu2 | `y` | z | Gone.Named_test | no | |'
expect "an escaped pipe before the cell" "Gone.Named_test"

doc '| VI-query-07 | psu1 | psu2 | `y` | z | Gone.Named_test | no | |'
expect "a row with a cell too many" "Gone.Named_test"

doc '
| ID | Given | Tests |
|---|---|---|
| VI-read-01 | x | Gone.Named_test |'
expect "one table of two without its Pinned by column" "Gone.Named_test"

doc '
| ID | Pinned by |
|--|:-:|
| VI-read-01 | Gone.Named_test |'
expect "a table with a short separator" "Gone.Named_test"

doc "$row QueryHandlerTests.Gone | no | |"
expect "a missing test whose method has no underscore" "QueryHandlerTests.Gone, which is not a test"

doc "$row GoneUserActions (class) | no | |"
expect "a missing class of user actions" "GoneUserActions, which is not a test class"

doc " $row Gone.Named_test | no | |"
expect "an indented row" "Gone.Named_test"

doc 'VI-query-06 | x | `y` | z | Gone.Named_test | no |'
expect "a row that does not start with a pipe" "Gone.Named_test"

doc '
ID | Pinned by
---|---
VI-read-01 | Gone.Named_test'
expect "a table that does not start with a pipe" "Gone.Named_test"

doc '| VI-query-01 | x | `y` | z | — | no | |'
expect "two rows with one ID" "VI-query-01 is the ID of two rows"

doc 'Skipped: nothing.
| VI-query-08 | x | `y` | z | Gone.Named_test | no | |'
expect "a row after a line of text inside the table" "VI-query-08 names Gone.Named_test"

doc 'See `Program.cs`, README.md and ASP.NET; the class is in VisaQueryUserActions.cs.
- a list item | with a pipe'
expect "file names and other words with a dot are not tests" pass

doc "$row Gone_method_name | no | |"
expect "a method name without its class" "Gone_method_name, which is not a full"

doc "$row IVICLI_CONFIG is set | no | |"
expect "the name of an environment variable is not a test" pass

doc "$row QueryHandlerTests.Works | no | |"
tests "${all_tests[@]}" $'QueryHandlerTests.Works\t'
expect "an existing test whose method has no underscore" pass
tests "${all_tests[@]}"

doc '| **VI-query-01** | x | `y` | z | — | no | |'
expect "two rows with one ID, one of them in bold" "VI-query-01 is the ID of two rows"

printf 'No table here.\n' >"$dir/doc.md"
expect "a document without rows" "no row with an ID"

if [ "$failures" -gt 0 ]; then
  echo "$failures case(s) failed"
  exit 1
fi
echo "user-behaviour-trace: all cases pass"
