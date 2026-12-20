# CredentialProvider.Pass - Deployment Guide

## Prerequisites

- Linux or WSL with .NET SDK 10.
- `pass` and GPG installed and configured for the current user.
- A configured HTTPS source and corresponding `pass` entries, as described in the [README](./README.md#configuration).

## Install

```bash
dotnet tool install --global CredentialProvider.Pass
```

For a prerelease, add `--prerelease`, or use `--version` with a specific version. Ensure the global tools directory, normally `~/.dotnet/tools`, is in `PATH`. NuGet 6.13 and later discover the `nuget-plugin-pass` executable from `PATH`; .NET SDK 10 includes a compatible NuGet client. Restart the shell if needed after installing the SDK or updating `PATH`.

If you previously installed this provider manually under `~/.nuget/plugins/netcore/CredentialProvider.Pass`, remove that old installation after verifying the tool works, to avoid loading two copies. Do not remove unrelated plugins.

## Verify discovery

Check that `command -v nuget-plugin-pass` finds the tool. Then restore a project using a configured private source:

```bash
NUGET_PASS_CONFIG_FILE=/path/to/NuGet.Config \
  dotnet restore /path/to/project.csproj \
  --configfile /path/to/NuGet.Config \
  --no-http-cache --force -v minimal
```

The private feed must actually request authentication for NuGet to invoke the plugin. Plugin lifecycle messages are written to stderr.

## Update and uninstall

```bash
dotnet tool update --global CredentialProvider.Pass
dotnet tool uninstall --global CredentialProvider.Pass
```

Use `--prerelease` when updating to the latest prerelease. To select an older version, use `dotnet tool update --global CredentialProvider.Pass --version <version> --allow-downgrade`. Versions published before the package became a .NET tool cannot be installed this way.

Uninstalling the tool does not remove `NuGet.Config` or `pass`/GPG data.

## Troubleshooting

- **Plugin not invoked:** check `command -v nuget-plugin-pass`, the `PATH` available to the NuGet process, and the NuGet client version. Environment variables that explicitly select plugins can affect discovery.
- **`pass`/GPG failure:** ensure `pass` and `gpg` are installed and usable for the current user. If the GPG key is locked or unavailable, the plugin applies timeouts and reports the failure.
- **Wrong source URL:** ensure the requested HTTPS URL matches a `passCredentials` entry in the configuration used by the plugin. If using `--configfile`, set `NUGET_PASS_CONFIG_FILE` to the same file.

## Security limitations

- Credentials are transmitted only inside the official NuGet authentication protocol response.
- Credentials exist in process memory as managed strings and cannot be guaranteed to be zeroized by the runtime.
- The plugin cannot control downstream redirect behavior once credentials are handed to the NuGet client.
