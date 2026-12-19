# NuGet.CredentialProvider.Pass

A cross-platform NuGet authentication provider for Linux/WSL, based on `pass` and GPG, with no shell wrapper and no credentials stored in `NuGet.Config`.

## Purpose

Enable native authentication for:

- `dotnet restore`
- `dotnet build`
- `dotnet test`
- `dotnet tool install`

The provider is intentionally restricted to the authorized Artifactory source:

- `https://iafgprod.jfrog.io/artifactory/api/nuget/v3/stable-nuget-virtual/index.json`

## Features

- Official NuGet plugin protocol (`2.0.0`) via `NuGet.Protocol.Plugins`.
- Native NuGet discovery (user-level installation in `~/.nuget/plugins/netcore`).
- Secret retrieval via `pass show jfrog/user` and `pass show jfrog/token`.
- Strict URI validation (scheme/host/path/port/userinfo/query/fragment).
- Defensive handling: timeouts, cancellation, controlled errors, and no secret leakage in logs.

## Prerequisites

- .NET SDK 10 (to build the provider; `global.json` selects the latest installed 10.0 version).
- `pass` and `gpg` installed and working for the current user.
- Existing `pass` entries:
  - `jfrog/user`
  - `jfrog/token`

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
