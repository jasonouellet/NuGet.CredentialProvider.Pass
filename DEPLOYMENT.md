# NuGet.CredentialProvider.Pass - User Deployment Guide

## Prerequisites

- Linux user profile with write access to `~/.nuget/plugins/netcore`.
- .NET SDK installed (`dotnet`).
- `pass` and `gpg` available in `PATH`.
- A configured HTTPS source and corresponding `pass` entries, as described in the [README](./README.md#configuration).

## Build (Release)

```bash
cd ~/NuGet.CredentialProvider.Pass
dotnet publish src/CredentialProvider.Pass/CredentialProvider.Pass.csproj -c Release -o .tmp/deploy/publish
```

Expected required files in publish output:

- `CredentialProvider.Pass.dll`
- `NuGet.Configuration.dll`
- `NuGet.Protocol.dll`
- `NuGet.Common.dll`
- `NuGet.Versioning.dll`

## Installation (current user only)

Install location (NuGet netcore convention-based discovery):

- `~/.nuget/plugins/netcore/CredentialProvider.Pass/`
- Entry point: `~/.nuget/plugins/netcore/CredentialProvider.Pass/CredentialProvider.Pass.dll`

Safe staged install with backup:

```bash
set -euo pipefail
umask 077

DEPLOY_ROOT="$HOME/.nuget/plugins/netcore"
PLUGIN_NAME="CredentialProvider.Pass"
TARGET_DIR="$DEPLOY_ROOT/$PLUGIN_NAME"
WORK_DIR="$PWD/.tmp/deploy"
PUBLISH_DIR="$WORK_DIR/publish"
STAGE_DIR="$WORK_DIR/stage/$PLUGIN_NAME"
BACKUP_ROOT="$WORK_DIR/backups"

mkdir -p "$DEPLOY_ROOT" "$WORK_DIR" "$BACKUP_ROOT"
rm -rf "$WORK_DIR/stage"
mkdir -p "$WORK_DIR/stage"
cp -a "$PUBLISH_DIR" "$STAGE_DIR"

find "$STAGE_DIR" -type d -exec chmod 700 {} +
find "$STAGE_DIR" -type f -exec chmod 600 {} +

if [ -d "$TARGET_DIR" ]; then
  ts=$(date -u +%Y%m%dT%H%M%SZ)
  mv "$TARGET_DIR" "$BACKUP_ROOT/${PLUGIN_NAME}-$ts"
fi

TMP_TARGET="$DEPLOY_ROOT/.${PLUGIN_NAME}.new"
rm -rf "$TMP_TARGET"
mv "$STAGE_DIR" "$TMP_TARGET"
mv "$TMP_TARGET" "$TARGET_DIR"
```

## Automatic discovery validation (no `NUGET_PLUGIN_PATHS`)

Use a fresh environment and a temporary project/config:

```bash
env -i HOME="$HOME" PATH="$PATH" DOTNET_ROOT=/usr/share/dotnet \
  NUGET_PASS_CONFIG_FILE=/path/to/NuGet.Config \
  dotnet restore /path/to/AuthRestoreSmoke.csproj \
  --configfile /path/to/NuGet.Config \
  --no-http-cache --force -v minimal
```

In stderr, expect plugin lifecycle lines:

- `Plugin process starting in NuGet protocol mode.`
- `Handshake complete. Negotiated protocol version: 2.0.0.`
- `GetOperationClaims received...`
- `GetAuthenticationCredentials received...`

## Native command validation

- `dotnet restore` (against a configured feed, no cache)
- `dotnet build`
- `dotnet test`
- Safe tool operation example (non-destructive):
  - `dotnet tool install <nonexistent-id> --tool-path <temp-dir> --configfile <temp-NuGet.Config>`
  - Expected: not-found package error, with plugin invocation visible in stderr.

## NuGet.org Trusted Publishing (GitHub Actions)

### Release version and approval

The Release workflow uses GitVersion 7 and the GitHub Flow configuration in `GitVersion.yml`. On `main`, `feat` commits increment the minor version, `fix` and `perf` commits increment the patch version, and a breaking-change marker increments the major version. Other commits default to a patch increment. Existing version tags, with or without a `v` prefix, provide the baseline.

Run the Release workflow manually on `main` to build a stable version, create its `v`-prefixed tag and GitHub release, and start the NuGet publishing workflow. A manually pushed `v`-prefixed tag can also trigger a release; the tag supplies the package version, including any prerelease suffix. A manual release is rejected if its version tag already exists.

NuGet publishing uses the `nuget-org` environment. Configure required reviewers in the repository's **Settings > Environments > nuget-org** to require approval. Administrators can bypass the approval if administrator bypass is enabled.

Configuration to apply at `https://www.nuget.org/account/trustedpublishing` for this repository:

- **Policy name:** `GitHub-NuGet.CredentialProvider.Pass`
- **Status:** `Active`
- **Package owner:** `jasonouellet`
- **Scopes:**
  - Push new packages and package versions
  - Stage packages
  - Unlist or relist package versions
- **Glob Patterns / Packages:**
  - `*`
  - `*-alpha`
  - `*-pre-release`
- **Publisher:** `GitHubActions`
- **Repository Owner:** `jasonouellet` (`#6521261`)
- **Repository:** `NuGet.CredentialProvider.Pass` (`#1500946295`)
- **Workflow file:** `publish-nuget.yml`
- **Environment:** `nuget-org`

### Expected GitHub workflow mapping

The workflow file name must be **exactly**:

- `.github/workflows/publish-nuget.yml` (on nuget.org: `publish-nuget.yml`)

The GitHub Actions environment must match:

- `environment: nuget-org`

For Trusted Publishing (OIDC), the publishing job must include:

- `permissions:`
  - `id-token: write`
  - `contents: read`

and use the action:

- `NuGet/login` (pinned to a commit)

to obtain a temporary API key (no long-lived key required).

### Recommended checks

1. The nuget.org policy is `Active`.
2. The owner and repository IDs match the permanent IDs above.
3. The workflow being run is `publish-nuget.yml`.
4. The GitHub environment used is `nuget-org`.
5. Publishing is started from GitHub Actions, not a local machine.

## Troubleshooting

- **401 with plugin not invoked**
  - Ensure provider exists under `~/.nuget/plugins/netcore/CredentialProvider.Pass/`.
  - Ensure entry point file is `.dll`, not only apphost executable.
- **`pass`/GPG failure**
  - Ensure `pass` and `gpg` are installed and usable for the current user.
  - If GPG key is locked/unavailable, plugin fails safely (no hang expected due timeout/cancellation handling).
- **Wrong source URL**
  - Ensure the requested HTTPS URL exactly matches a `passCredentials` entry in the configuration used by the plugin.
  - If using `--configfile`, set `NUGET_PASS_CONFIG_FILE` to the same file.

## Upgrade

1. Publish new Release artifacts.
2. Stage into a new directory.
3. Move current install to backup.
4. Atomically move new staged directory into:
   `~/.nuget/plugins/netcore/CredentialProvider.Pass`.

## Rollback

If backup exists under `.tmp/deploy/backups/CredentialProvider.Pass-<timestamp>`:

```bash
set -euo pipefail
DEPLOY_ROOT="$HOME/.nuget/plugins/netcore"
PLUGIN_NAME="CredentialProvider.Pass"
TARGET_DIR="$DEPLOY_ROOT/$PLUGIN_NAME"
BACKUP_DIR="/absolute/path/to/CredentialProvider.Pass-<timestamp>"

[ -d "$BACKUP_DIR" ]
rm -rf "$TARGET_DIR"
mv "$BACKUP_DIR" "$TARGET_DIR"
```

This only affects this provider and does not change:

- `NuGet.Config`
- `pass`/GPG data
- repository configuration

## Security limitations

- Credentials are transmitted only inside the official NuGet auth protocol response.
- Credentials exist in process memory as managed strings (cannot be guaranteed zeroized by runtime).
- Plugin cannot control downstream redirect behavior once credentials are handed to NuGet client.
