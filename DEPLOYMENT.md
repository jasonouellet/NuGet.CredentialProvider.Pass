# CredentialProvider.Pass - User Deployment Guide

## Prerequisites

- Linux user profile with write access to `~/.nuget/plugins/netcore`.
- .NET SDK 10 installed (`dotnet`).
- `pass` and `gpg` available in `PATH`.
- A configured HTTPS source and corresponding `pass` entries, as described in the [README](./README.md#configuration).

## Build (Release)

```bash
git clone https://github.com/jasonouellet/NuGet.CredentialProvider.Pass.git
cd NuGet.CredentialProvider.Pass
dotnet publish src/CredentialProvider.Pass/CredentialProvider.Pass.csproj -c Release -o .tmp/deploy/publish
```

Keep the entire publish output together, including the `.deps.json`, `.runtimeconfig.json`, and dependency DLLs. The `.nupkg` is not a self-contained plugin installation.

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
