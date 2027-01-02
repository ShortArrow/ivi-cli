#!/usr/bin/env bash
# Checks docs-follow.sh's decision against its rules: a bilingual pair
# changes together; a feat, fix, perf or breaking change to src/ updates the
# CHANGELOG; a change to the command reference or to a pinned output updates
# the PRD and the CHANGELOG; a command added or removed updates the README;
# a change to a file that decides what is stored or sent updates the privacy
# policy; a Docs-Unaffected trailer lifts every rule but the bilingual pairs;
# a one-language mark in a commit's subject lets the page it touched change
# alone.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

reference_v1='# Command reference

## `ivicli`

## `ivicli visa`
'
reference_v2_added="$reference_v1"'
## `ivicli visa wipe`
'
reference_v2_reworded='# Command reference

## `ivicli`

Reworded.

## `ivicli visa`
'

failures=0
# expect <case name> <pass|fail> <title> <changed files, one per line>
#        [messages] [old reference] [new reference] [pinned-output diff]
expect() {
  local name="$1" want="$2" title="$3" files="$4"
  local messages="${5:-}" old="${6:-$reference_v1}" new="${7:-$reference_v1}" pinned="${8:-}"
  printf '%s\n' "$files" >"$work/files"
  printf '%s\n' "$messages" >"$work/messages"
  printf '%s' "$old" >"$work/old"
  printf '%s' "$new" >"$work/new"
  printf '%s\n' "$pinned" >"$work/pinned"
  local got=pass
  "$here/docs-follow.sh" decide "$work/files" "$work/messages" "$title" \
    "$work/old" "$work/new" "$work/pinned" >"$work/out" 2>&1 || got=fail
  if [ "$got" != "$want" ]; then
    echo "FAIL: $name -> $got, want $want"
    sed 's/^/    /' "$work/out"
    failures=$((failures + 1))
  fi
}

expect "docs only" pass "docs: Fix a typo" "docs/guides/x.md"
expect "storage paths change without the privacy policy" fail "refactor: Move the log folder" "src/IviCli.Cli/Paths/IviPaths.cs"
expect "telemetry default changes without the privacy policy" fail "refactor: Tidy defaults" "src/IviCli.Domain/Configuration/TelemetryConfig.cs"
expect "storage paths change with the privacy policy" pass "refactor: Move the log folder" "src/IviCli.Cli/Paths/IviPaths.cs
docs/privacy-policy.md"
expect "privacy-relevant change lifted by Docs-Unaffected" pass "refactor: Rename a local" "src/IviCli.Cli/Paths/IviPaths.cs" \
  "Docs-Unaffected: names only, no stored data moves"
expect "refactor of src" pass "refactor: Rename a helper" "src/IviCli.Cli/A.cs"
expect "fix without changelog" fail "fix: Escape a quote" "src/IviCli.Cli/A.cs"
expect "fix with changelog" pass "fix: Escape a quote" "src/IviCli.Cli/A.cs
docs/CHANGELOG.md"
expect "scoped feat without changelog" fail "feat(serial): Open ports" "src/IviCli.Backends.Serial/A.cs"
expect "perf without changelog" fail "perf: Pool buffers" "src/IviCli.Server/A.cs"
expect "breaking chore without changelog" fail "chore!: Drop a setting" "src/IviCli.Cli/A.cs"
expect "fix touching only tests" pass "fix: Flaky timing" "tests/IviCli.Server.Tests/A.cs"
expect "no title: a feat commit in the range decides" fail "" "src/IviCli.Cli/A.cs" \
  "refactor: Move a helper
feat: Add a flag"
expect "no title: only refactor commits" pass "" "src/IviCli.Cli/A.cs" "refactor: Move a helper"

expect "reference reworded without PRD" fail "docs: Reword help" "docs/cli-reference.md
docs/CHANGELOG.md" "" "$reference_v1" "$reference_v2_reworded"
expect "reference reworded with PRD and changelog" pass "docs: Reword help" "docs/cli-reference.md
docs/CHANGELOG.md
docs/PRD.md
docs/PRD.jp.md" "" "$reference_v1" "$reference_v2_reworded"
expect "command added without README" fail "feat: Add visa wipe" "src/IviCli.Cli/A.cs
docs/cli-reference.md
docs/CHANGELOG.md
docs/PRD.md
docs/PRD.jp.md" "" "$reference_v1" "$reference_v2_added"
expect "command added with README" pass "feat: Add visa wipe" "src/IviCli.Cli/A.cs
docs/cli-reference.md
docs/CHANGELOG.md
docs/PRD.md
docs/PRD.jp.md
README.md
docs/README.jp.md" "" "$reference_v1" "$reference_v2_added"

expect "reference introduced" pass "docs: Add the reference" "docs/cli-reference.md" "" "" "$reference_v1"

expect "pinned output changed without PRD" fail "fix: Escape JSON" \
  "tests/IviCli.Cli.Tests/Commands/AFormatterTests.cs
src/IviCli.Cli/A.cs
docs/CHANGELOG.md" "" "" "" '-            .ShouldBe("""{"a":1}""");'
expect "pinned output only added to" pass "test: Pin JSON" \
  "tests/IviCli.Cli.Tests/Commands/AFormatterTests.cs" "" "" "" '+            .ShouldBe("""{"a":1}""");'

expect "PRD without its mirror" fail "docs: Edit PRD" "docs/PRD.md"
expect "README with its mirror" pass "docs: Edit README" "README.md
docs/README.jp.md"
expect "conformance mirror alone" fail "docs: Edit" "docs/conformance.jp.md"
expect "simulated-or-real mirror alone" fail "docs: Edit" "docs/guides/simulated-or-real.jp.md"

expect "trailer lifts the changelog rule" pass "fix: Internal retry" "src/IviCli.Cli/A.cs" \
  "fix: Internal retry

Docs-Unaffected: the retry is not observable"
expect "empty trailer lifts nothing" fail "fix: Internal retry" "src/IviCli.Cli/A.cs" \
  "fix: Internal retry

Docs-Unaffected:"
expect "trailer does not lift the pair rule" fail "docs: Edit PRD" "docs/PRD.md" \
  "docs: Edit PRD

Docs-Unaffected: wording only"

# The marks are read from the commits, so these cases run on a real history.
# expect_history <case name> <pass|fail> [<subject>|<message body>|<files>]...
export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_NOSYSTEM=1
export GIT_AUTHOR_NAME=t GIT_AUTHOR_EMAIL=t@example.com GIT_COMMITTER_NAME=t GIT_COMMITTER_EMAIL=t@example.com
repo="$work/repo"
git init -q "$repo"
mkdir -p "$repo/docs" "$repo/src"
touch "$repo/README.md" "$repo/docs/README.jp.md" "$repo/docs/PRD.md" "$repo/docs/PRD.jp.md" "$repo/src/A.cs"
git -C "$repo" add -A
git -C "$repo" commit -qm "docs: Start"
start="$(git -C "$repo" rev-parse HEAD)"
expect_history() {
  local name="$1" want="$2" commit subject body files file got=pass
  shift 2
  git -C "$repo" reset -q --hard "$start"
  for commit in "$@"; do
    IFS='|' read -r subject body files <<<"$commit"
    for file in $files; do echo "$subject" >>"$repo/$file"; done
    git -C "$repo" commit -qam "$subject" -m "$body"
  done
  (cd "$repo" && "$here/docs-follow.sh" "$start" HEAD) >"$work/out" 2>&1 || got=fail
  if [ "$got" != "$want" ]; then
    echo "FAIL: $name -> $got, want $want"
    sed 's/^/    /' "$work/out"
    failures=$((failures + 1))
  fi
}

expect_history "[jp-only] lets a Japanese page change alone" pass \
  "docs: Reword [jp-only]||docs/README.jp.md"
expect_history "[jp-only] does not let an English page change alone" fail \
  "docs: Reword [jp-only]||README.md"
expect_history "[en-only] lets an English page change alone" pass \
  "docs: Reword [en-only]||docs/PRD.md"
expect_history "[en-only] does not let a Japanese page change alone" fail \
  "docs: Reword [en-only]||docs/PRD.jp.md"
expect_history "[wording-only] lets either page change alone" pass \
  "docs: Reword [wording-only]||docs/PRD.md" "docs: Reword [wording-only]||docs/README.jp.md"
expect_history "one unmarked commit to the same page ends the exemption" fail \
  "docs: Reword [jp-only]||docs/PRD.jp.md" "docs: Add a rule||docs/PRD.jp.md"
expect_history "a mark covers only the pages its commit touched" fail \
  "docs: Reword [jp-only]||docs/README.jp.md" "docs: Add a rule||docs/PRD.jp.md"
expect_history "a mark in the message body is no mark" fail \
  "docs: Add a rule|Follows docs: Reword [jp-only]|docs/PRD.jp.md"
expect_history "a mark lifts no other rule" fail \
  "fix: Escape a quote [jp-only]||src/A.cs docs/README.jp.md"

# A merge of main brings changes to the same page that passed the check there.
git -C "$repo" reset -q --hard "$start"
printf '%s\n' one two three four five six seven >"$repo/docs/PRD.jp.md"
cp "$repo/docs/PRD.jp.md" "$repo/docs/PRD.md"
git -C "$repo" commit -qam "docs: Add text"
git -C "$repo" branch -qf topic
sed -i 's/^one$/1/' "$repo/docs/PRD.jp.md" "$repo/docs/PRD.md"
git -C "$repo" commit -qam "docs: Change both"
git -C "$repo" branch -qf trunk
git -C "$repo" checkout -q topic
sed -i 's/^seven$/7/' "$repo/docs/PRD.jp.md"
git -C "$repo" commit -qam "docs: Reword [jp-only]"
git -C "$repo" merge -q --no-edit trunk
if ! (cd "$repo" && "$here/docs-follow.sh" trunk HEAD) >"$work/out" 2>&1; then
  echo "FAIL: a merge of main does not end the exemption -> fail, want pass"
  sed 's/^/    /' "$work/out"
  failures=$((failures + 1))
fi

# A renamed or moved source would silently stop guarding the privacy policy.
root="$(cd "$here/../.." && pwd)"
while read -r source; do
  if [ ! -f "$root/$source" ]; then
    echo "FAIL: privacy source $source does not exist; update privacy_sources in docs-follow.sh"
    failures=$((failures + 1))
  fi
done < <(sed -n '/^readonly privacy_sources="/,/"$/p' "$here/docs-follow.sh" | sed 's/^readonly privacy_sources="//; s/"$//')

# A file that writes to disk or exports telemetry must be in privacy_sources,
# or a change to it would reach users without the privacy policy following.
while read -r writer; do
  if ! grep -qx -- "$writer" <(sed -n '/^readonly privacy_sources="/,/"$/p' "$here/docs-follow.sh" | sed 's/^readonly privacy_sources="//; s/"$//'); then
    echo "FAIL: $writer writes files or exports telemetry; add it to privacy_sources in docs-follow.sh"
    failures=$((failures + 1))
  fi
done < <(cd "$root" && grep -rlE 'WriteAllText|WriteAllBytes|AppendAllText|FileMode\.(Append|Create|OpenOrCreate)|File\.Create\(|WriteTo\.File|AddOtlpExporter' src --include='*.cs' | grep -v '/obj/' | sort)

if [ "$failures" -ne 0 ]; then
  echo "$failures case(s) failed"
  exit 1
fi
echo "docs-follow: all cases pass"
