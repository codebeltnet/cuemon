# Contributing to Cuemon for .NET

This repository is part of the Codebelt .NET library estate. The instructions below describe the current checkout and its CI contract. Please keep changes focused and preserve the shared Codebelt build skeleton unless a deliberate policy change is being made.

## Before you start

- Read the repository `README.md` and open an issue before starting a non-trivial feature or behavioral change.
- Use a .NET 11 SDK to build this repository. The current target frameworks are **net11.0, net10.0, net48, netstandard2.0, netstandard2.1**.
- The solution is `Cuemon.slnx`. Central package versions are maintained in `Directory.Packages.props`.
- The shared build behavior is in `Directory.Build.props` and `Directory.Build.targets`; repository-specific TFMs, package references and metadata remain local to this library.

## Repository shape

- `src/` contains production projects.
- `test/` contains xUnit v3 test projects.
- `Cuemon.slnx` is the solution used for local development.
- `.github/workflows/verify.yml` defines the shared verification (build, test matrix and analysis) that pull requests, prereleases and post-release assurance reuse.
- `.github/workflows/pr.yml` runs that verification for pull requests and owns the blocking PR quality gate.
- `.github/workflows/prerelease.yml` publishes NuGet prereleases when a SemVer prerelease tag is pushed, with a manual break-glass run from the tag.
- `.github/workflows/release.yml` publishes packages from a `vX.Y.Z` tag in `main` history; post-release assurance and the DocFX image build follow NuGet publication.
- `.github/workflows/assurance.yml` checks the published release and assurance evidence before deployment or downstream dispatch.
- `.github/workflows/deploy.yml` promotes the published DocFX image to JCR without rebuilding it.
- `.github/workflows/trigger-downstream.yml` dispatches service updates to the repositories in `.github/dispatch-targets.json` when a final release is published.
- See [Release and deployment](#release-and-deployment) for how these workflows hand off to each other.
- `testenvironments.json` declares the supported `WSL-Ubuntu`, `Docker-Ubuntu (net10.0)`, and `Docker-Ubuntu (net11.0)` test environments.

Cuemon discovers test projects for its matrix and runs SQL Server integration tests separately. Fork and Dependabot pull requests use unsigned builds and skip privileged jobs. The DocFX PR check validates generated run actions and the multi-platform OCI archive.

## Build

Restore and build the solution from the repository root:

```powershell
dotnet restore "Cuemon.slnx"
dotnet build "Cuemon.slnx" --configuration Release --no-restore
```

CI builds both Debug and Release configurations. A clean build should complete before opening a pull request.

## Test

Run tests one project at a time so a failing or hanging project is attributable. This mirrors the CI matrix; it does not silently turn skipped integration tests into passing tests.

```powershell
$testProjects = Get-ChildItem test -Filter *.csproj -Recurse
$testProjects = $testProjects | Where-Object { $_.BaseName -notin @('Cuemon.Data.SqlClient.Tests') }
foreach ($project in $testProjects) {
    dotnet test --project $project.FullName --configuration Release --no-restore
}
```

The CI test plan currently runs **38** project(s) and excludes **1** project(s). The workflow also has an optional macOS test job.

## Integration and infrastructure

- `WSL-Ubuntu` — WSL distribution `Ubuntu-26.04`.
- `Docker-Ubuntu (net10.0)` — Docker image `codebeltnet/ubuntu-testrunner:10`.
- `Docker-Ubuntu (net11.0)` — Docker image `codebeltnet/ubuntu-testrunner:11`.

This repository has `docker-compose.yml` with these services: `database`.

Start the services before running the opt-in integration tests and remove them afterwards:

```powershell
docker compose up -d
docker compose down
```

The normal CI test matrix excludes these integration-dependent projects:
- `Cuemon.Data.SqlClient.Tests`

## Package and documentation

Create packages using the same solution and Release configuration:

```powershell
dotnet pack "Cuemon.slnx" --configuration Release --no-restore
```

Package-specific release notes live under `.nuget/<ProjectName>/PackageReleaseNotes.txt` and package README files live beside them. `Directory.Build.targets` imports the release notes during packing. Public API changes also require XML documentation updates; DocFX documentation is built by the repository automation.

## Release and deployment

Every step from a tag to its consumers starts with a deliberate human action, and each protected environment is a separate approval. Environment names are kebab-case.

| Step | Workflow | Started by | Approval |
| --- | --- | --- | --- |
| Prerelease | `prerelease.yml` | Pushing a `vX.Y.Z-<prerelease>` tag | `nuget-org` |
| Release | `release.yml` | Pushing a `vX.Y.Z` tag in `main` history | `nuget-org` |
| Deployment | `deploy.yml` | Publishing the draft GitHub Release of a final release | `codebelt-net` |
| Downstream | `trigger-downstream.yml` | Publishing the GitHub Release of a final release | None |

Both NuGet workflows publish through NuGet Trusted Publishing. The `nuget-org` environment admits only `v*` tags; `codebelt-net` admits `v*` tags and `main` for a manual retry.

### Prereleases

Use **Prerelease Flow** (`prerelease.yml`) for Preview and Release Candidate packages, typically developed on long-lived branches for upcoming .NET releases, such as .NET 12. Tag the intended branch tip with a SemVer prerelease tag, for example `v12.0.0-preview.1` or `v12.0.0-rc.1`, and push the branch and the tag. The tag push starts the workflow from any branch, including `main`. The workflow requires the tag to identify the triggering commit and MinVer's calculated version to match the tag. No workflow changes are required for future package versions. SDK installation uses stable releases by default; branches targeting a preview SDK must opt in to preview SDK installation in their workflows.

As a break-glass, use **Actions → Prerelease Flow → Run workflow** and select the prerelease tag under **Use workflow from**. A manual run validates the tag exactly like a tag push and may opt in to the macOS test matrix, which tag pushes skip because of its additional cost. Selecting a branch instead of a tag is rejected. GitHub lists the manual trigger only once the workflow is on the default branch.

Analysis reports under the branch that carries the tagged commit, never under the tag. A branch other than `main` is preferred; `main` is used when no other branch contains the commit. When several branches contain it, a tag push chooses the branch whose tip is the tagged commit. Otherwise, run the workflow manually from the tag and set `analysis-branch`.

Shared verification builds signed Debug and Release packages, runs the Linux and Windows test matrices and SQL integration tests, and requires SonarCloud and Codecov success. CodeQL follows the shared workflow's explicit support policy. After approval, the protected `nuget-org` job rechecks the tag, downloads this run's `Verification-NuGet-Release` artifact, validates it and publishes that same artifact with NuGet Trusted Publishing. No packages are rebuilt for publication.

After NuGet publication, the workflow creates a draft GitHub Release marked as a prerelease. A maintainer reviews it and presses **Publish**. Publishing a prerelease neither deploys DocFX nor dispatches downstream repositories. This workflow does not create tags or DocFX release assets, and prerelease tags do not start the release flow.

### Releases from main

After PR validation and merge, a maintainer creates and pushes a `vX.Y.Z` tag for the intended commit in `main` history. The tag push starts `release.yml`, which checks the tag identity and ancestry, builds signed Release packages from that commit and hands the package artifact to the protected `nuget-org` publication job. After approval, that job rechecks the live tag, then validates every package's version and repository commit, compares the package IDs with the solution's packable projects as MSBuild evaluates them, and compares any version already on nuget.org by content before it publishes with NuGet Trusted Publishing. There is no package list to maintain: adding, removing or renaming a packable project changes the expected IDs.

After NuGet publication, the workflow runs post-release tests and analysis and builds the multi-platform DocFX OCI image from the same commit. The verified archive and SHA-256 checksum are attached to a draft GitHub Release using its numeric release ID. The workflow leaves the release as a draft. A maintainer reviews and edits the release and its assurance results, then presses **Publish** to declare it deployable. Post-release assurance failures do not roll back published packages; inspect the release summary and resolve failures against its recorded commit.

The Git tag identifies the release, `main` identifies repository health, and the released SHA ties them together. Post-release assurance reuses `verify.yml`, the same verification that pull requests run, and checks out the exact released commit even if `main` has advanced. SonarCloud reports `sonar.branch.name=main` with the released SemVer as project version and the released SHA as SCM revision. Codecov reports `branch: main` and `commit: <released SHA>`. CodeQL reports `refs/heads/main` at the released SHA. Analysis uses Debug builds, matching pull requests. Release tags never become analysis branches.

Successful uploads alone do not establish assurance. Post-release verification waits for processing and then confirms the service records: SonarCloud's `api/project_analyses/search?project=Cuemon&branch=main` must contain the released `revision` and `projectVersion`; Codecov's `api/v2/github/codebeltnet/repos/cuemon/commits/<released SHA>/` must report `branch: main` and the expected `commitid`; GitHub's `repos/codebeltnet/cuemon/code-scanning/analyses?tool_name=CodeQL&ref=refs%2Fheads%2Fmain` must contain the expected `commit_sha`.

### Recovery

Fix orchestration on `main` and resume from the last durable successful boundary. Never replay immutable publication because a later step failed, and keep release tags fixed: publication rechecks the live tag against the built commit and rejects a mismatch.

- **NuGet publication.** A partially completed push may already have published some packages. Rerun the failed publication job on the same workflow run to reuse its verified artifact; validation accepts versions already published with identical content, and `--skip-duplicate` skips them. Do not rebuild packages or move the tag. A symbol package that failed to publish can be pushed manually. Administrators can bypass rulesets and environment approvals, but no bypass applies when validation reports different content under a published version: nuget.org versions are immutable, so release a new version.
- **Draft GitHub Release.** If NuGet publication succeeded but the draft was not resolved, rerun the failed draft job. An existing draft is reused, never duplicated.
- **DocFX release assets.** If attachment fails after NuGet publication and the OCI build succeeded, dispatch `release.yml` from `main` with `recovery: assets` (the default), the existing `tag` and the original `source-run-id`. This mode never rebuilds packages or images, invokes NuGet publication, reruns assurance, creates a replacement release or publishes the draft. It verifies the artifact's download digest, archive checksum, OCI version and revision, and `linux/amd64` and `linux/arm64` coverage before attachment. Exact existing assets are accepted, conflicting bytes fail before mutation, and only missing assets are uploaded, so the dispatch can be repeated after a partial upload. Actions artifacts are retained for 30 days; recover while the source artifact is available.
- **Interrupted DocFX build.** Only a repository administrator may dispatch a fresh `release.yml` run from `main` with `recovery: complete-docfx`, the existing `tag`, the original `source-run-id`, the reviewed full `validator-commit-sha` at the tip of `main` and the existing numeric `draft-release-id`. The original first attempt must have published NuGet and failed DocFX generation, validation or upload. For a failed upload, completion reuses the original artifact if present. A build is allowed only if no source artifact, accepted completion or draft DocFX assets exist. Assurance must already have succeeded for the released commit. Completion uses the approved validator against the tagged source and reuses an accepted completion artifact on retries. Never use completion to replace a successfully uploaded, deleted or expired artifact.
- **Assurance.** To correct or replay repository-health telemetry, dispatch `release.yml` from `main` with `recovery: assurance`, the existing `tag` and its original tag-push `source-run-id`. Preflight confirms the source run's successful tag validation and NuGet publication, resolves the unchanged tag and checks its membership in `main` history. This mode regenerates tests, coverage and all three analyses from the exact released SHA, may opt in to the macOS matrix with `run-mac-tests`, and does not alter NuGet packages, OCI assets, the GitHub Release or deployment. It fails unless the service records above confirm `main` at the released SHA. Rerunning a historical job does not pick up corrected workflow parameters.

```powershell
gh workflow run release.yml --repo codebeltnet/cuemon --ref main -f recovery=assurance -f tag=<vX.Y.Z> -f source-run-id=<original tag-push run ID>
```

### Deployment and downstream updates

Publishing the draft GitHub Release of a final release starts `deploy.yml`. Deployment requires successful release assurance for the tag, the versioned OCI archive and checksum on the release, and the tag to resolve to its released commit. It then promotes the verified image to JCR through the protected `codebelt-net` environment without rebuilding it. Publishing the GitHub Release and approving `codebelt-net` are separate human decisions. To retry, dispatch `deploy.yml` from `main` with the existing published release tag. The workflow reports the immutable image digest for a Kubernetes handoff; this repository does not perform the Kubernetes rollout. Prereleases are never deployed.

Publishing the GitHub Release of a final release also starts `trigger-downstream.yml`. After confirming release assurance for the tag, it dispatches a service update to each repository listed in `.github/dispatch-targets.json`. Prereleases are not dispatched. The dispatch payload sends `source-repo` and `source-version` alongside `source_repo` and `source_version` until downstream consumers migrate.

## Pull requests

1. Create or join an issue before substantial work, then fork the repository and create a branch from `main`.
2. Add or update focused tests and public API documentation where applicable.
3. Run restore, build, and the relevant per-project tests locally.
4. Keep the pull request small, explain the behavior change and validation performed, and wait for the CI checks to pass.

## Issues

Include the affected project, target framework, operating system, SDK version, exact command, expected result, actual result, and a minimal reproduction. Identify whether the behavior differs between local Windows/WSL, Docker-Ubuntu and GitHub Actions.

## Coding guidelines

Follow the existing style, the Framework Design Guidelines, the repository `.editorconfig`, and the shared Codebelt conventions. Do not make unrelated formatting or infrastructure changes in a feature pull request.

## License

By contributing to Cuemon for .NET, you agree that your contributions will be licensed under the MIT license.
