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

# Only the original release can recover an explicitly failed upload without a saved artifact.
jq -e '.status == "completed" and .conclusion == "failure" and .run_attempt == 1' <<< "$source_run" >/dev/null ||
  reject 'Expected an unambiguous failed first attempt of the original release.'
failure=$(jq -er '
  def step($name; $result): any(.steps[]; .name == $name and .conclusion == $result);
  "Persist OCI image between release jobs" as $upload |
  "Build and verify the multi-platform DocFX OCI artifact" as $build |
  "Verify multi-TFM framework views and run-action assets in OCI archive" as $legacy |
  [.[].jobs[] | select(.name == "Build multi-platform DocFX OCI artifact once")] |
  select(length == 1) | .[0] | select(.conclusion == "failure") |
  select([.steps[] | select(.name == $upload)] | length == 1) |
  if step($upload; "failure") and step($build; "success") and
     all(.steps[]; .name != $legacy or .conclusion == "success") then "upload"
  elif step($upload; "skipped") and
    (step("Generate and validate DocFX run-action scripts"; "failure") or
     step($build; "failure") or step($legacy; "failure")) then "build"
  else empty end' <<< "$source_jobs") || reject 'No failed DocFX build, validation or upload. Use assets for accepted builds.'
saved=$(gh api --paginate --slurp "$repo/actions/runs/$SOURCE_RUN_ID/artifacts?per_page=100" |
  jq -er --arg name "DocFX-OCI-${RELEASE_TAG#v}" '
    select(length > 0 and all(.[]; (.artifacts | type) == "array")) |
    [.[].artifacts[] | select(.name == $name)] | length') || reject 'Cannot inspect source artifacts.'
previous=''
if [[ "$saved" != 0 ]]; then
  [[ "$failure" == upload ]] || reject 'The source run already has a DocFX artifact.'
  # Preflight validates uniqueness, expiry, digest and provenance before attachment.
  previous="$SOURCE_RUN_ID $RELEASE_SHA"
fi

# Check successful jobs even on failed runs. Attachment can fail after persistence.
assurance="Assured $RELEASE_TAG at $RELEASE_SHA"
producer="Complete DocFX $RELEASE_TAG from $SOURCE_RUN_ID"
assured=$(jq --arg name "$assurance" 'any(.[].jobs[]; .name == $name and .conclusion == "success")' <<< "$source_jobs")
runs=$(gh api --paginate --slurp "$repo/actions/workflows/release.yml/runs?event=workflow_dispatch&branch=main&per_page=100")
candidates=$(jq -r --arg repo "$GITHUB_REPOSITORY" --argjson current "$GITHUB_RUN_ID" '
  .[].workflow_runs[] | select(.id != $current and .event == "workflow_dispatch" and .head_branch == "main" and
    .repository.full_name == $repo and .head_repository.full_name == $repo and .path == ".github/workflows/release.yml") |
  [.id, .head_sha] | @tsv' <<< "$runs")
while read -r run sha; do
  [[ -n "$run" ]] || continue
  jobs=$(gh api --paginate --slurp "$repo/actions/runs/$run/jobs?filter=all&per_page=100")
  if jq -e --arg name "$assurance" 'any(.[].jobs[]; .name == $name and .conclusion == "success")' <<< "$jobs" >/dev/null; then
    assured=true
  fi
  # Older jobs required a separate verification step after the combined step.
  accepted=$(jq --arg name "$producer" '
    "Verify multi-TFM framework views and run-action assets in OCI archive" as $legacy |
    [.[].jobs[] | select(.name == $name and
      (.conclusion == "success" or
       any(.steps[]?; .name == "Persist OCI image between release jobs" and .conclusion == "success") or
       ((if any(.steps[]?; .name == $legacy) then $legacy else "Build and verify the multi-platform DocFX OCI artifact" end)
        as $verify | any(.steps[]?; .name == $verify and .conclusion == "success"))))] | length' <<< "$jobs")
  if [[ "$accepted" != 0 ]]; then
    [[ -z "$previous" && "$accepted" == 1 ]] ||
      reject 'Ambiguous completion. Do not rebuild accepted bytes.'
    [[ "$sha" =~ ^[0-9a-f]{40}$ ]] || reject 'Invalid producer SHA. Do not rebuild accepted bytes.'
    previous="$run $sha"
  fi
done <<< "$candidates"
[[ "$assured" == true ]] || reject 'Canonical-main assurance must succeed for this tag and SHA. Use assurance replay first.'
echo "$previous"
