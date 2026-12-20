# Contributing

Thank you for contributing to **NuGet.CredentialProvider.Pass**.

## Principles

- Prioritize security and prevent secret disclosure.
- Maintain compatibility with the official NuGet protocol.
- Keep changes within the requested scope.

## Local setup

```bash
dotnet --version
dotnet build NuGet.CredentialProvider.Pass.slnx -v minimal
dotnet run --project tests/CredentialProvider.Pass.Tests/CredentialProvider.Pass.Tests.csproj
dotnet pack src/CredentialProvider.Pass/CredentialProvider.Pass.csproj -c Release -o ./artifacts/nuget
python3 tests/tool_installation.py ./artifacts/nuget/*.nupkg
```

The tool installation test requires Linux or WSL, Python 3, and OpenSSL. Pass exactly one `.nupkg` if the output directory contains multiple versions. The test installs it into a temporary directory and tests discovery and authentication against a local HTTPS feed using synthetic credentials.

Install [pre-commit](https://pre-commit.com/#installation), then enable and run the checks:

```bash
pre-commit install
pre-commit run --all-files
```

The whitespace and end-of-file hooks may update files automatically; review and stage those changes before committing.
Dependabot checks GitHub Actions and NuGet project dependencies weekly. The projects currently reference NuGet assemblies from the .NET SDK rather than NuGet packages, so those references are not updated by Dependabot.

## Contribution standards

1. Use **Conventional Commits** (`feat:`, `fix:`, `docs:`, `test:`, `chore:`, etc.).
2. Add or update tests for any behavior change.
3. Never introduce real secrets into code, tests, logs, or documentation.
4. Do not automatically modify global user configuration (NuGet, shell, pass/GPG) without an explicit request.

## Security

- Do not log:
  - usernames
  - tokens
  - sensitive payloads
- Prefer synthetic secrets in tests (e.g., `TEST_SECRET_DO_NOT_EXPOSE_123456789`).
- Treat any potential secret-leak regression as a blocker.

## Pull requests

Include in the PR:

- the context for the change,
- the files modified,
- the commands run,
- the expected and observed results,
- any security implications.

## Releases and NuGet.org publishing

The Release workflow uses GitVersion 7 and the GitHub Flow configuration in `GitVersion.yml`. On `main`, `feat` commits increment the minor version, `fix` and `perf` commits increment the patch version, and a breaking-change marker increments the major version. Other commits default to a patch increment. Existing version tags, with or without a `v` prefix, provide the baseline.

### Verify versions locally

The final CI step checks that GitVersion's `MajorMinorPatch` matches both the project's `<Version>` and the first version heading after `[Unreleased]` in `CHANGELOG.md`. To run the same check from the repository root, install GitVersion 7.0.2 in the ignored `.tmp` directory if it is not already there:

```bash
dotnet tool install GitVersion.Tool --tool-path ./.tmp/gitversion --version 7.0.2
```

Then calculate and validate the version:

```bash
CALCULATED_VERSION="$(DO_NOT_TRACK=1 ./.tmp/gitversion/dotnet-gitversion --show-variable MajorMinorPatch)" \
  python3 tests/validate_versions.py
```

The check requires Python 3 and a complete Git history with the version tags. If it fails, compare the calculated version with `<Version>` in `src/CredentialProvider.Pass/CredentialProvider.Pass.csproj` and the latest version heading in `CHANGELOG.md`, then correct any mismatch. GitVersion uses the current commit and branch; a pull request's CI merge commit may calculate a different version.

Run the Release workflow manually on `main` to build a stable version, create its `v`-prefixed tag and GitHub release, and start NuGet publishing. A manually pushed `v`-prefixed tag can also trigger a release; the tag supplies the package version, including any prerelease suffix. A manual release is rejected if its version tag already exists.

NuGet publishing uses the `nuget-org` environment. Configure required reviewers in **Settings > Environments > nuget-org** to require approval. Administrators can bypass approval if administrator bypass is enabled.

Configure an active policy on [nuget.org Trusted Publishing](https://www.nuget.org/account/trustedpublishing):

- **Package owner:** `jasonouellet`
- **Scope:** Push new packages and package versions
- **Glob Patterns / Packages:** `CredentialProvider.Pass` (covers stable and prerelease versions)
- **Publisher:** GitHub Actions
- **Repository owner:** `jasonouellet` (`#6521261`)
- **Repository:** `NuGet.CredentialProvider.Pass` (`#1500946295`)
- **Workflow file:** `publish-nuget.yml`
- **Environment:** `nuget-org`

The publishing job grants `id-token: write` and uses `NuGet/login` to obtain a temporary API key. The action's `user` must be the NuGet.org username of the policy creator, not an email address. If login fails, verify that the policy is active and that the user, repository, workflow, and environment match.

## Documentation

Update related documentation as needed:

- `README.md`
- `DEPLOYMENT.md`
- `CHANGELOG.md`
