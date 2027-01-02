#!/usr/bin/env bash
# Runs the commands of a README's "Try it now" section as they are printed.
# The commands stand in sh blocks. A "visa query" ends its block, and the
# text block after it holds the answer, which is compared with the output.
# Usage: readme-try.sh <README.md | docs/README.jp.md>
# Needs docker, and ivicli on the PATH for the step outside the container.
set -euo pipefail
readme="${1:?usage: readme-try.sh <file>}"

fail() {
  echo "::error::$readme: $1"
  exit 1
}

wait_until_healthy() {
  local i
  for i in $(seq 60); do
    [[ "$(docker inspect --format '{{.State.Health.Status}}' bench)" == healthy ]] && return 0
    sleep 1
  done
  fail "the container did not become healthy"
}

mapfile -t lines < <(tr -d '\r' < "$readme" | awk '
  /^## / { section = ($0 ~ /^## (Try it now|すぐ試す)/); next }
  section && NF')

block=""
question=""
output=""
answers=0
for line in "${lines[@]}"; do
  case "$block:$line" in
    ':```sh' | ':```text')
      block="${line#'```'}"
      [[ "$block" == text || -z "$question" ]] || fail "no answer is shown for: $question"
      ;;
    ':```'*) fail "a block that is neither sh nor text: $line" ;;
    sh:'```' | text:'```') block="" ;;
    sh:'#'*) fail "a comment among the commands: $line" ;;
    sh:*)
      [[ -z "$question" ]] || fail "no answer is shown for: $question"
      echo "\$ $line"
      output="$(bash -c "$line")" || fail "the command failed: $line"
      echo "$output"
      case "$line" in
        'docker run '* | 'docker restart '*) wait_until_healthy ;;
        *'ivicli visa query '*) question="$line" ;;
      esac
      ;;
    text:*)
      [[ -n "$question" ]] || fail "an answer without a question: $line"
      [[ "$output" == "$line" ]] || fail "shows '$line', the command printed '$output': $question"
      question=""
      answers=$((answers + 1))
      ;;
  esac
done

[[ -z "$question" ]] || fail "no answer is shown for: $question"
[[ "$answers" -gt 0 ]] || fail 'no "Try it now" section with a question and its answer'
echo "$readme: every command ran and printed the answer shown"
