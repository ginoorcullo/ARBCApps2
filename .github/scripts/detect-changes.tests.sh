#!/usr/bin/env bash
# Tests for detect-changes.sh. Each one makes commits in a throwaway git repository and checks the answer.
#
#   bash .github/scripts/detect-changes.tests.sh
#
# Runs in Shared CI, and on Windows in Git Bash. Needs only git. Exits with 1 when a test fails.

set -euo pipefail

script="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/detect-changes.sh"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

# Nobody's own git settings (signing, hooks, line endings) may change the outcome.
export GIT_CONFIG_GLOBAL=/dev/null GIT_CONFIG_NOSYSTEM=1
export GIT_AUTHOR_NAME=test GIT_AUTHOR_EMAIL=test@example.invalid
export GIT_COMMITTER_NAME=test GIT_COMMITTER_EMAIL=test@example.invalid

# The same kinds of pattern as in the workflows: a folder, one file, and a * in the middle.
patterns=('apps/one/*' 'global.json' '.github/workflows/one-*.yml')
no_commit=0000000000000000000000000000000000000000

failures=0
count=0

# Starts a new repository with one commit on main, and goes into it.
new_repo() {
  count=$((count + 1))
  mkdir "$work/$count"
  cd "$work/$count"
  git init --quiet --initial-branch=main
  add apps/one/a.txt
  add apps/two/b.txt
  add global.json
  commit
}

# Creates or changes a file. The content is the path, so no two files look alike to git.
add() {
  mkdir -p "$(dirname "$1")"
  echo "$1" >> "$1"
}

# Commits everything.
commit() {
  git add --all
  git commit --quiet --message commit
}

sha() { git rev-parse "$1"; }

# run <event> <base> <head>: runs the script like GitHub does. Sets `status` and `result` (what it wrote for GitHub).
run() {
  local event="$1" base="$2" head="$3"
  local pr_base="" pr_head="" before="" github_sha=""
  if [ "$event" = "pull_request" ]; then
    # For a PR, GITHUB_SHA is a merge commit that nobody should compare with.
    pr_base="$base"; pr_head="$head"; github_sha="$no_commit"
  else
    before="$base"; github_sha="$head"
  fi

  result_file="$work/output-$count"
  : > "$result_file"
  status=0
  EVENT_NAME="$event" PR_BASE="$pr_base" PR_HEAD="$pr_head" PUSH_BEFORE="$before" \
    GITHUB_SHA="$github_sha" GITHUB_OUTPUT="$result_file" \
    bash "$script" one "${patterns[@]}" > "$work/log" 2>&1 || status=$?
  result="$(cat "$result_file")"
}

# expect <name> <result>: compares with what the last run wrote. An empty result means the script must have failed.
expect() {
  local name="$1" expected="$2" wanted_status="success"
  if [ -z "$expected" ]; then wanted_status="failure"; fi
  local actual_status="success"
  if [ "$status" -ne 0 ]; then actual_status="failure"; fi

  if [ "$result" = "$expected" ] && [ "$actual_status" = "$wanted_status" ]; then
    echo "ok      $name"
  else
    echo "FAILED  $name: expected '$expected' ($wanted_status), got '$result' ($actual_status, exit code $status)"
    sed 's/^/          /' "$work/log"
    failures=$((failures + 1))
  fi
}

# --- Pull requests -----------------------------------------------------------------------------------------------------

new_repo
git switch --quiet --create feature
add apps/one/deep/er/new.txt
commit
run pull_request "$(sha main)" "$(sha feature)"
expect "a changed file in the area counts" "one=true"

new_repo
git switch --quiet --create feature
add apps/two/new.txt
add docs/apps/one/note.md
add other/global.json
add .github/workflows/two-ci.yml
commit
run pull_request "$(sha main)" "$(sha feature)"
expect "files outside the area don't count" "one=false"

new_repo
git switch --quiet --create feature
add global.json
commit
run pull_request "$(sha main)" "$(sha feature)"
expect "a single listed file counts" "one=true"

new_repo
git switch --quiet --create feature
add .github/workflows/one-ci.yml
commit
run pull_request "$(sha main)" "$(sha feature)"
expect "a * in the middle of a pattern works" "one=true"

new_repo
git switch --quiet --create feature
add apps/two/first.txt
add zzz.txt
commit
add apps/one/c.txt
commit
add apps/two/last.txt
commit
run pull_request "$(sha main)" "$(sha feature)"
expect "one matching file among others, in any commit, counts" "one=true"

new_repo
git switch --quiet --create feature
git mv apps/one/a.txt apps/two/a.txt
commit
run pull_request "$(sha main)" "$(sha feature)"
expect "a file moved out of the area counts" "one=true"

new_repo
git switch --quiet --create feature
git rm --quiet apps/one/a.txt
commit
run pull_request "$(sha main)" "$(sha feature)"
expect "a deleted file counts" "one=true"

new_repo
git switch --quiet --create feature
add "apps/one/café menu.txt"
commit
run pull_request "$(sha main)" "$(sha feature)"
expect "a name with an accent and a space counts" "one=true"

new_repo
git switch --quiet --create feature
add apps/two/new.txt
commit
git switch --quiet main
add apps/one/newer.txt
commit
run pull_request "$(sha main)" "$(sha feature)"
expect "newer commits on main don't count" "one=false"

# --- Pushes ------------------------------------------------------------------------------------------------------------

new_repo
before="$(sha main)"
add apps/two/new.txt
commit
add apps/one/new.txt
commit
# Another commit is checked out, so the answer has to come from the pushed one.
git switch --quiet --detach "$before"
run push "$before" "$(sha main)"
expect "a push with a change in the area counts" "one=true"

new_repo
add apps/one/earlier.txt
commit
before="$(sha main)"
add apps/two/new.txt
commit
run push "$before" "$(sha main)"
expect "a push without one doesn't, whatever was pushed before" "one=false"

# --- Nothing to compare with -------------------------------------------------------------------------------------------

new_repo
run push "$no_commit" "$(sha main)"
expect "a new branch (no commit before it) counts as changed" "one=true"

new_repo
run push "1234567890123456789012345678901234567890" "$(sha main)"
expect "a base commit that is gone (force push) counts as changed" "one=true"

new_repo
run push "" "$(sha main)"
expect "an empty base counts as changed" "one=true"

# --- Errors must stop the check, not skip the tests ----------------------------------------------------------------------

new_repo
run pull_request "$(sha main)" "1234567890123456789012345678901234567890"
expect "an unknown head commit is an error" ""

new_repo
all_patterns=("${patterns[@]}")
patterns=()
run push "$(sha main)" "$(sha main)"
expect "a call without patterns is an error" ""
patterns=("${all_patterns[@]}")

echo
if [ "$failures" -gt 0 ]; then
  echo "$failures of $count tests failed."
  exit 1
fi
echo "All $count tests passed."
