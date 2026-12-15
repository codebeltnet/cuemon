#!/usr/bin/env bash
# Called by release preflight after tag, ancestry, source run and NuGet checks.
# Return the previous producer run ID and head SHA, or nothing for a first build.
set -euo pipefail
source_run=$1
source_jobs=$(cat)

reject() { echo "::error::$*" >&2; exit 1; }

repo="repos/$GITHUB_REPOSITORY"
[[ "$GITHUB_EVENT_NAME" == workflow_dispatch && "$GITHUB_REF" == refs/heads/main &&
   "$GITHUB_RUN_ATTEMPT" == 1 && "$VALIDATOR_SHA" == "$GITHUB_SHA" &&
   "$GITHUB_SHA" == "$(git rev-parse HEAD)" ]] ||
  reject 'Dispatch a new run from main with its reviewed full validator SHA.'
[[ "$(gh api "$repo/collaborators/$GITHUB_ACTOR/permission" --jq .permission)" == admin ]] ||
  reject 'Only a repository administrator can authorize DocFX completion.'

# A failed transfer, expired artifact or deleted artifact is never a build failure.
jq -e '.status == "completed" and .conclusion == "failure" and .run_attempt == 1' <<< "$source_run" >/dev/null ||
  reject 'Expected an unambiguous failed first attempt of the original release.'
jq -e '
  [.[].jobs[] | select(.name == "Build multi-platform DocFX OCI artifact once")] |
  length == 1 and (.[0] | .conclusion == "failure" and
    any(.steps[]; .name == "Persist OCI image between release jobs" and .conclusion == "skipped") and
    any(.steps[]; .conclusion == "failure" and
      (.name == "Generate and validate DocFX run-action scripts" or
       .name == "Build and verify the multi-platform DocFX OCI artifact" or
       .name == "Verify multi-TFM framework views and run-action assets in OCI archive")))' \
  <<< "$source_jobs" >/dev/null || reject 'No failed DocFX build or validation before persistence. Use assets for accepted builds.'
gh api --paginate --slurp "$repo/actions/runs/$SOURCE_RUN_ID/artifacts?per_page=100" |
  jq -e --arg name "DocFX-OCI-${RELEASE_TAG#v}" 'all(.[].artifacts[]; .name != $name)' >/dev/null ||
  reject 'The source run already has a DocFX artifact.'

# Check successful jobs even on failed runs. Attachment can fail after persistence.
assurance="Assured $RELEASE_TAG at $RELEASE_SHA"
producer="Complete DocFX $RELEASE_TAG from $SOURCE_RUN_ID"
assured=$(jq --arg name "$assurance" 'any(.[].jobs[]; .name == $name and .conclusion == "success")' <<< "$source_jobs")
runs=$(gh api --paginate --slurp "$repo/actions/workflows/release.yml/runs?event=workflow_dispatch&branch=main&per_page=100")
candidates=$(jq -r --arg repo "$GITHUB_REPOSITORY" --argjson current "$GITHUB_RUN_ID" '
  .[].workflow_runs[] | select(.id != $current and .event == "workflow_dispatch" and .head_branch == "main" and
    .repository.full_name == $repo and .head_repository.full_name == $repo and .path == ".github/workflows/release.yml") |
  [.id, .head_sha] | @tsv' <<< "$runs")
previous=''
while read -r run sha; do
  [[ -n "$run" ]] || continue
  jobs=$(gh api --paginate --slurp "$repo/actions/runs/$run/jobs?filter=all&per_page=100")
  if jq -e --arg name "$assurance" 'any(.[].jobs[]; .name == $name and .conclusion == "success")' <<< "$jobs" >/dev/null; then
    assured=true
  fi
  accepted=$(jq --arg name "$producer" '[.[].jobs[] | select(.name == $name and
    (.conclusion == "success" or any(.steps[]?; .conclusion == "success" and
      (.name == "Build and verify the multi-platform DocFX OCI artifact" or
       .name == "Verify multi-TFM framework views and run-action assets in OCI archive" or
       .name == "Persist OCI image between release jobs"))))] | length' <<< "$jobs")
  if [[ "$accepted" != 0 ]]; then
    [[ -z "$previous" && "$accepted" == 1 ]] ||
      reject 'Ambiguous completion. Do not rebuild accepted bytes.'
    [[ "$sha" =~ ^[0-9a-f]{40}$ ]] || reject 'Invalid producer SHA. Do not rebuild accepted bytes.'
    previous="$run $sha"
  fi
done <<< "$candidates"
[[ "$assured" == true ]] || reject 'Canonical-main assurance must succeed for this tag and SHA. Use assurance replay first.'
echo "$previous"
