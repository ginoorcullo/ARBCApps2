#!/usr/bin/env bash
# Decides from the changed files whether a CI workflow's jobs have to run, and writes <output>=true or <output>=false to
# $GITHUB_OUTPUT. Used by the "detect changes" job of every CI workflow. Tests: detect-changes.tests.sh
#
#   detect-changes.sh <output> <pattern>...
#
#   <output>   the name of the step output, for example "conference"
#   <pattern>  a path from the repository root. * matches any text, also across folders. Quote each pattern in the
#              workflow, or the shell replaces it with the files that match it there.
#
# The workflow passes these in `env:`; GitHub sets GITHUB_SHA and GITHUB_OUTPUT itself:
#   EVENT_NAME   github.event_name
#   PR_BASE      github.event.pull_request.base.sha
#   PR_HEAD      github.event.pull_request.head.sha
#   PUSH_BEFORE  github.event.before
#
# The checkout needs the full history (fetch-depth: 0). When git can't compare, the script fails and so does the required
# check. It never answers "false" because of an error, since that would skip the tests.

set -euo pipefail

if [ "$#" -lt 2 ]; then
  echo "Usage: detect-changes.sh <output> <pattern>..." >&2
  exit 2
fi

output="$1"
shift

if [ "$EVENT_NAME" = "pull_request" ]; then
  base="${PR_BASE:-}"; head="${PR_HEAD:-}"
else
  base="${PUSH_BEFORE:-}"; head="${GITHUB_SHA:-}"
fi

# A new branch or a force push has no usable base: run everything rather than guess.
if ! git cat-file -e "${base}^{commit}" 2> /dev/null; then
  echo "No base commit to compare with; treating ${output} as changed."
  echo "${output}=true" | tee -a "$GITHUB_OUTPUT"
  exit 0
fi

# A PR is compared from where it left main (three dots), so newer commits on main don't count as its changes.
range="${base}..${head}"
if [ "$EVENT_NAME" = "pull_request" ]; then range="${base}...${head}"; fi

# --no-renames lists both sides of a move, so moving a file OUT of an area counts too.
# quotePath=false: git otherwise writes a name with an accent as "apps/caf\303\251" in quotes, which matches no pattern.
files=$(git -c core.quotePath=false diff --name-only --no-renames "$range")
echo "Changed files:"
echo "$files"

changed=false
while IFS= read -r file; do
  for pattern in "$@"; do
    # Unquoted on purpose: quotes would make * an ordinary character.
    # shellcheck disable=SC2254
    case "$file" in
      $pattern)
        changed=true
        break 2
        ;;
    esac
  done
done <<< "$files"

echo "${output}=${changed}" | tee -a "$GITHUB_OUTPUT"
