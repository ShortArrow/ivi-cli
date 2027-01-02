#!/usr/bin/env bash
# Fails a change whose documents did not follow it:
#   - a bilingual pair (PRD, README, CONTRIBUTING, conformance, the guide
#     simulated-or-real) changes on one side only;
#   - a feat, fix, perf or breaking change to src/ leaves docs/CHANGELOG.md
#     alone;
#   - docs/cli-reference.md changes, or a test's pinned output loses a line,
#     without docs/PRD.md and docs/CHANGELOG.md changing;
#   - a command is added or removed without README.md changing;
#   - a file that decides what ivi-cli stores or sends changes without
#     docs/privacy-policy.md changing.
# A commit line "Docs-Unaffected: <reason>" lifts every rule but the pairs.
# A mark at the end of a commit's subject lets a page of a pair change alone:
# [jp-only] the Japanese page, [en-only] the English one, [wording-only]
# either. It holds for a page only when every commit that touched the page
# carries a mark for it.
#
# Usage:
#   docs-follow.sh <base> <head> [<title>]
#       Reads the change since the merge base of <base> and <head> from
#       git. <title> is the pull request title, the
#       subject of the squashed commit; without it every commit subject in
#       <base>..<head> is read for its type.
#   docs-follow.sh decide <files> <messages> <title> <old-ref> <new-ref> <pinned-diff> [<alone>]
#       Decides from files: the changed paths, the commit messages, the
#       command reference before and after, and the diff of the tests that
#       pin output, and the pages that may change alone.
set -euo pipefail

readonly reference=docs/cli-reference.md
readonly pinned_tests=':(glob)tests/**/*FormatterTests.cs'
readonly pairs="docs/PRD.md docs/PRD.jp.md
README.md docs/README.jp.md
docs/CONTRIBUTING.md docs/CONTRIBUTING.jp.md
docs/conformance.md docs/conformance.jp.md
docs/guides/simulated-or-real.md docs/guides/simulated-or-real.jp.md"
readonly privacy_policy=docs/privacy-policy.md
# Files that decide where data is stored, what is on by default, or what is
# sent; docs/privacy-policy.md states each of these as a promise to users.
readonly privacy_sources="src/IviCli.Cli/Paths/IviPaths.cs
src/IviCli.Cli/Logging/SerilogConfiguration.cs
src/IviCli.Cli/Telemetry/TelemetryBootstrapper.cs
src/IviCli.Domain/Configuration/TelemetryConfig.cs
src/IviCli.Domain/Configuration/AuditConfig.cs
src/IviCli.Application/Audit/AuditEvent.cs
src/IviCli.Infrastructure/Audit/NdjsonAuditLog.cs
src/IviCli.Domain/Auth/ApiToken.cs
src/IviCli.Infrastructure/Auth/TomlApiTokenStore.cs
src/IviCli.Application/Capture/ITrafficWriter.cs
src/IviCli.Infrastructure/Capture/NdjsonTrafficWriter.cs
src/IviCli.Infrastructure/Configuration/TomlConfigStore.cs
src/IviCli.Infrastructure/Mock/TomlScenarioStore.cs
src/IviCli.Infrastructure/Servers/FilePidRegistry.cs
src/IviCli.Infrastructure/Session/JsonSessionStore.cs
src/IviCli.Infrastructure/InfrastructureServiceCollectionExtensions.cs"
readonly needs_changelog='^((feat|fix|perf)(\([^)]*\))?!?|[a-z]+(\([^)]*\))?!): |^BREAKING[ -]CHANGE: '

decide() {
  local files_file="$1" messages_file="$2" title="$3" old_ref="$4" new_ref="$5" pinned="$6" alone="${7:-/dev/null}"
  local errors=0

  changed() { grep -qx -- "$1" "$files_file"; }
  may_change_alone() { grep -qx -- "$1" "$alone"; }
  error() {
    echo "::error::$1"
    errors=$((errors + 1))
  }

  while read -r en jp; do
    if changed "$en" && ! changed "$jp" && ! may_change_alone "$en"; then
      error "$en changed but $jp did not; change both in the same pull request, or end the subject of each commit that touched it with [en-only] when the Japanese has nothing to follow."
    elif changed "$jp" && ! changed "$en" && ! may_change_alone "$jp"; then
      error "$jp changed but $en did not; change both in the same pull request, or end the subject of each commit that touched it with [jp-only] when the English has nothing to follow."
    fi
  done <<<"$pairs"

  local reasons
  reasons="$(grep -E '^Docs-Unaffected:[[:space:]]*[^[:space:]]' "$messages_file" || true)"
  if [ -n "$reasons" ]; then
    echo "Documents not required:"
    echo "$reasons" | sed 's/^Docs-Unaffected:[[:space:]]*/  - /'
    [ "$errors" -eq 0 ] || return 1
    return 0
  fi

  local types
  if [ -n "$title" ]; then types="$title"; else types="$(cat "$messages_file")"; fi
  if grep -qE '^src/' "$files_file" && grep -qE "$needs_changelog" <<<"$types" \
    && ! changed docs/CHANGELOG.md; then
    error "This change to src/ is a feat, fix, perf or breaking change, so docs/CHANGELOG.md needs an entry under [Unreleased]."
  fi

  if [ -s "$old_ref" ] && ! cmp -s "$old_ref" "$new_ref"; then
    changed docs/PRD.md || error "$reference changed, so the commands it lists changed; update docs/PRD.md and docs/PRD.jp.md."
    changed docs/CHANGELOG.md || error "$reference changed; add a docs/CHANGELOG.md entry for the command change."
    if ! diff -q <(grep '^## `' "$old_ref" | sort) <(grep '^## `' "$new_ref" | sort) >/dev/null; then
      changed README.md || error "A command was added or removed; update the command map in README.md and docs/README.jp.md."
    fi
  fi

  if grep -qE '^-[^-].*"' "$pinned"; then
    changed docs/PRD.md || error "A test that pins command output changed an existing expectation; update the output contract in docs/PRD.md and docs/PRD.jp.md."
    changed docs/CHANGELOG.md || error "A test that pins command output changed an existing expectation; add a docs/CHANGELOG.md entry."
  fi

  local source
  while read -r source; do
    if changed "$source" && ! changed "$privacy_policy"; then
      error "$source decides what ivi-cli stores or sends; update $privacy_policy to match."
    fi
  done <<<"$privacy_sources"

  if [ "$errors" -ne 0 ]; then
    echo "If no document describes this change, add a line 'Docs-Unaffected: <reason>' to a commit message."
    return 1
  fi
  echo "docs-follow: the documents follow the change"
}

# marked_alone <page> <mark>: every commit in the range that touched the page
# ends its subject with the mark or with [wording-only]. Merges are left out:
# what a merge of main brings was checked there.
marked_alone() {
  local subjects
  subjects="$(git log --no-show-signature --full-history --no-merges --format=%s "$base..$head" -- "$1")"
  [ -n "$subjects" ] && ! grep -qvE "\[($2|wording-only)\]\$" <<<"$subjects"
}

if [ "${1:-}" = decide ]; then
  shift
  decide "$@"
  exit
fi

head="${2:?usage: docs-follow.sh <base> <head> [<title>]}"
base="$(git merge-base "${1:?usage: docs-follow.sh <base> <head> [<title>]}" "$head")"
title="${3:-}"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
git diff --name-only "$base" "$head" >"$work/files"
git log --format='%B' "$base..$head" >"$work/messages"
git show "$base:$reference" >"$work/old" 2>/dev/null || : >"$work/old"
git show "$head:$reference" >"$work/new" 2>/dev/null || : >"$work/new"
git diff "$base" "$head" -- "$pinned_tests" >"$work/pinned"
while read -r en jp; do
  if marked_alone "$en" en-only; then echo "$en"; fi
  if marked_alone "$jp" jp-only; then echo "$jp"; fi
done <<<"$pairs" >"$work/alone"
decide "$work/files" "$work/messages" "$title" "$work/old" "$work/new" "$work/pinned" "$work/alone"
