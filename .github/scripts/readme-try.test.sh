#!/usr/bin/env bash
# Checks readme-try.sh with stand-ins for docker and ivicli: it runs the
# commands of the section and of no other, and fails on a wrong answer, a
# failing command, a question without its answer, and lines or blocks it
# would otherwise skip.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
mkdir "$work/bin"
cat > "$work/bin/docker" <<'STUB'
#!/usr/bin/env bash
echo "docker $*" >> "$CALLS"
case "$1" in
  inspect) echo healthy ;;
  broken) exit 1 ;;
  exec) echo 3.271 ;;
esac
STUB
chmod +x "$work/bin/docker"
export PATH="$work/bin:$PATH" CALLS="$work/calls"

check() {
  local expected="$1" name="$2" body="$3"
  : > "$CALLS"
  printf '## Before\n\n```sh\ndocker broken\n```\n\n## Try it now\n\n%s\n\n## After\n\n```sh\ndocker broken\n```\n' "$body" > "$work/README.md"
  local actual=pass
  bash "$here/readme-try.sh" "$work/README.md" > "$work/out" 2>&1 || actual=fail
  if [[ "$actual" != "$expected" ]]; then
    echo "$name: expected $expected, got $actual" >&2
    cat "$work/out" >&2
    exit 1
  fi
}

fence='```'
ask='docker exec bench ivicli visa query mock1 "X?"'
answer() { printf '%s\n\n%stext\n%s\n%s' "$fence" "$fence" "$1" "$fence"; }

check pass "the printed answer comes" "${fence}sh
docker run -d --name bench image
$ask
$(answer 3.271)"
grep -qx 'docker run -d --name bench image' "$CALLS" || { echo "the commands were not run as printed" >&2; exit 1; }
check pass "the commands of two blocks run" "${fence}sh
docker restart bench
$fence

${fence}sh
$ask
$(answer 3.271)"
grep -qx 'docker restart bench' "$CALLS" || { echo "the first block was not run" >&2; exit 1; }
check fail "another answer comes" "${fence}sh
$ask
$(answer 3.3)"
check fail "a command fails" "${fence}sh
docker broken
$ask
$(answer 3.271)"
check fail "no commands" "Text only."
check fail "no question" "${fence}sh
docker restart bench
$fence"
check fail "a question without its answer" "${fence}sh
$ask
$(answer 3.271)

${fence}sh
$ask
$fence"
check fail "a question with a command after it" "${fence}sh
$ask
docker restart bench
$(answer 3.271)"
check fail "a comment among the commands" "${fence}sh
# -> 9.9
$ask
$(answer 3.271)"
check fail "a block of another kind" "${fence}bash
docker restart bench
$fence

${fence}sh
$ask
$(answer 3.271)"
echo "readme-try rules ok"
