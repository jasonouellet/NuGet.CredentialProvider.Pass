# NuGet.CredentialProvider.Pass

A cross-platform NuGet authentication provider for Linux/WSL, based on `pass` and GPG, with no shell wrapper and no credentials stored in `NuGet.Config`.

## Purpose

Enable native authentication for:

- `dotnet restore`
- `dotnet build`
- `dotnet test`
- `dotnet tool install`

The provider serves only sources explicitly configured in `NuGet.Config`.

## Features

- Official NuGet plugin protocol (`2.0.0`) via `NuGet.Protocol.Plugins`.
- Native NuGet discovery (user-level installation in `~/.nuget/plugins/netcore`).
- Configurable `pass` entries for each source's username and password or token.
- Strict URI validation (scheme/host/path/port/userinfo/query/fragment).
- Defensive handling: timeouts, cancellation, controlled errors, and no secret leakage in logs.

## Prerequisites

- .NET SDK 10 (to build the provider; `global.json` selects the latest installed 10.0 version).
- `pass` and `gpg` installed and working for the current user.
- Existing `pass` entries for each configured source.

## Configuration

Add your source and its `pass` entry paths to `NuGet.Config`:

```xml
<configuration>
  <packageSources>
    <add key="private"
         value="https://packages.example.com/v3/index.json" />
  </packageSources>
  <passCredentials>
    <add key="private"
         value="https://packages.example.com/v3/index.json"
         username="nuget/private-user"
         password="nuget/private-token" />
  </passCredentials>
</configuration>
```

In `passCredentials`, `value` is the exact HTTPS source URL, and `username` and `password` are paths in `pass`, not the secrets themselves. Add one entry per source; URLs must be unique. Only requests matching the configured host, port and path receive credentials. HTTP, userinfo, query strings, fragments and encoded path separators are rejected.

The plugin loads the usual NuGet configuration hierarchy starting at its working directory. NuGet does not pass its `--configfile` argument to plugins, and the working directory may differ from the project directory. When using an explicit file or when the hierarchy differs, set `NUGET_PASS_CONFIG_FILE` to that file and pass the same file to NuGet:

```bash
NUGET_PASS_CONFIG_FILE=/path/to/NuGet.Config dotnet restore --configfile /path/to/NuGet.Config
```

The explicit file is loaded on its own, without merging the hierarchy. A missing explicit file or invalid configuration is reported as an error; an unconfigured source is declined without accessing `pass`.

## Build and tests

```bash
dotnet build NuGet.CredentialProvider.Pass.slnx -v minimal
dotnet run --project tests/CredentialProvider.Pass.Tests/CredentialProvider.Pass.Tests.csproj
```

## Deployment

Full guide: [`DEPLOYMENT.md`](./DEPLOYMENT.md)

Publishing to nuget.org: see the **Trusted Publishing (GitHub Actions)** section in [`DEPLOYMENT.md`](./DEPLOYMENT.md).

## Security summary

- No credentials stored in `NuGet.Config`.
- No persistent environment variables for credentials.
- Logs written to `stderr` without exposing secrets.
- Credentials are transmitted only in the official NuGet protocol response.

## License

To be determined.
