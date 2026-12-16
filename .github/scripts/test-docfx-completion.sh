#!/usr/bin/env bash
# Offline policy checks. No GitHub token or release writes.
set -euo pipefail
export GITHUB_REPOSITORY=example/library GITHUB_EVENT_NAME=workflow_dispatch GITHUB_REF=refs/heads/main
export GITHUB_RUN_ATTEMPT=1 GITHUB_RUN_ID=3 GITHUB_ACTOR=operator SOURCE_RUN_ID=1
export RELEASE_TAG=v1.0.0 RELEASE_SHA=abc
GITHUB_SHA=$(git rev-parse HEAD)
export GITHUB_SHA VALIDATOR_SHA=$GITHUB_SHA
source_run='{"status":"completed","conclusion":"failure","run_attempt":1}'
source_jobs='[{"jobs":[
  {"name":"Assured v1.0.0 at abc","conclusion":"success"},
  {"name":"Build multi-platform DocFX OCI artifact once","conclusion":"failure","steps":[
    {"name":"Build and verify the multi-platform DocFX OCI artifact","conclusion":"success"},
    {"name":"Verify multi-TFM framework views and run-action assets in OCI archive","conclusion":"failure"},
    {"name":"Persist OCI image between release jobs","conclusion":"skipped"}]}]}]'
export artifacts='[{"artifacts":[]}]'
export prior='[{"jobs":[]}]'
gh() {
  case "$*" in
    */permission*) echo "${role:-admin}" ;;
    */artifacts*) echo "$artifacts" ;;
    */release.yml/runs*) printf '[{"workflow_runs":[{"id":2,"event":"workflow_dispatch","head_branch":"main",
      "repository":{"full_name":"example/library"},"head_repository":{"full_name":"example/library"},
      "path":".github/workflows/release.yml","head_sha":"%s"}]}]' "${producer_sha:-$GITHUB_SHA}" ;;
    */2/jobs*) echo "$prior" ;;
    *) echo "Unexpected request $*" >&2; exit 1 ;;
  esac
}

export -f gh
expect() {
  local result
  if result=$(bash .github/scripts/resolve-docfx-completion.sh "$source_run" 2>&1 <<< "$source_jobs"); then
    [[ "$1" == "$result" ]] || { echo "Unexpected producer '$result', expected '$1'"; exit 1; }
  else
    [[ "$result" == *"::error::$1"* && -n "$1" ]] || { echo "$result"; exit 1; }
  fi
}

expect ''
failed_upload=$(jq '.[0].jobs[1].steps |= [.[0], (.[2] | .conclusion = "failure")]' <<< "$source_jobs")
source_jobs=$failed_upload expect ''
saved='[{"artifacts":[{"name":"DocFX-OCI-1.0.0"}]}]'
source_jobs=$failed_upload artifacts=$saved expect "1 $RELEASE_SHA"
source_jobs=$failed_upload artifacts='[{"artifacts":null}]' expect 'Cannot inspect'
source_jobs=$(jq '.[0].jobs[1].steps[1].conclusion = "success"' <<< "$failed_upload") expect 'No failed DocFX'
source_jobs=$(jq '.[0].jobs[1].steps[0].conclusion = "failure" | .[0].jobs[1].steps[1].conclusion = "skipped"' <<< "$source_jobs")
expect ''
role='write' expect 'Only a repository administrator'
VALIDATOR_SHA=wrong expect 'Dispatch a new run'
GITHUB_REF=refs/heads/topic expect 'Dispatch a new run'
GITHUB_RUN_ATTEMPT=2 expect 'Dispatch a new run'
artifacts=$saved expect 'The source run already has'
source_jobs=$(jq '.[0].jobs[1].conclusion = "success"' <<< "$source_jobs") expect 'No failed DocFX'
source_jobs=$(jq '.[0].jobs[1].steps[2].conclusion = "failure"' <<< "$source_jobs") expect 'No failed DocFX'
source_jobs=$(jq 'del(.[0].jobs[0])' <<< "$source_jobs")
expect 'Canonical-main assurance'
prior='[{"jobs":[{"name":"Assured v1.0.0 at abc","conclusion":"success"}]}]'
expect ''
prior=$(jq '.[0].jobs += [{"name":"Complete DocFX v1.0.0 from 1","conclusion":"success"}]' <<< "$prior")
expect "2 $GITHUB_SHA"
export producer_sha=1234567890123456789012345678901234567890
expect "2 $producer_sha"
prior=$(jq '.[0].jobs[1] += {"conclusion":"failure","steps":[{"name":"Verify multi-TFM framework views and run-action assets in OCI archive","conclusion":"success"}]}' <<< "$prior") expect "2 $producer_sha"
prior=$(jq '.[0].jobs[1] += {"conclusion":"failure","steps":[
  {"name":"Build and verify the multi-platform DocFX OCI artifact","conclusion":"success"},
  {"name":"Persist OCI image between release jobs","conclusion":"failure"}]}' <<< "$prior")
expect "2 $producer_sha"
source_jobs=$failed_upload expect "2 $producer_sha"
source_jobs=$failed_upload artifacts=$saved expect 'Ambiguous completion'
prior=$(jq '.[0].jobs[1] |= (.conclusion = "cancelled" | .steps[1].conclusion = "cancelled")' <<< "$prior") expect "2 $producer_sha"
prior=$(jq '.[0].jobs[1].steps = .[0].jobs[1].steps[:1] + [
  {"name":"Verify multi-TFM framework views and run-action assets in OCI archive","conclusion":"failure"},
  {"name":"Persist OCI image between release jobs","conclusion":"skipped"}]' <<< "$prior") expect ''
producer_sha=invalid expect 'Invalid producer SHA'
prior=$(jq '.[0].jobs += [.[0].jobs[1]]' <<< "$prior")
expect 'Ambiguous completion'
echo 'DocFX completion policy checks passed.'
