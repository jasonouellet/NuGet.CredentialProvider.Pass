# CredentialProvider.Pass

CredentialProvider.Pass is a NuGet authentication plugin for Linux and WSL. It retrieves credentials from [`pass`](https://www.passwordstore.org/) for explicitly configured HTTPS package sources, without storing those credentials in `NuGet.Config`.

## Requirements

- .NET SDK 10.
- `pass` and GPG installed and configured for the current user.
- A username and password or token stored as separate `pass` entries.

The first line of each entry is used as the credential.

## Installation

The NuGet package does not currently install or register the plugin and does not contain all runtime dependencies. Do not use `dotnet add package` or `dotnet tool install` to install it.

Build from source and install the complete publish output for the current user instead. See the [installation and deployment guide](https://github.com/jasonouellet/NuGet.CredentialProvider.Pass/blob/main/DEPLOYMENT.md) for the commands, discovery checks, upgrades, and rollback.

## Configuration

Create the `pass` entries interactively, for example:

```bash
pass insert nuget/private-user
pass insert nuget/private-token
```

Add your package source and its `pass` entry paths to `NuGet.Config`:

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

The `username` and `password` values are paths in `pass`, not the credentials themselves. Add one entry per source; source URLs must be unique. The plugin supplies credentials only for an HTTPS request matching the configured host, port, and path. URLs containing user information, query strings, fragments, or encoded path separators are rejected.

The plugin loads the NuGet configuration hierarchy starting at its working directory. NuGet does not pass its `--configfile` argument to plugins, and their working directory may differ from the project directory. When using an explicit configuration file, set `NUGET_PASS_CONFIG_FILE` to the same file:

```bash
NUGET_PASS_CONFIG_FILE=/path/to/NuGet.Config dotnet restore --configfile /path/to/NuGet.Config
```

The explicit file is loaded without merging the hierarchy. A missing file or invalid configuration is reported as an error; an unconfigured source is declined without accessing `pass`.

## Security

Credentials are passed to NuGet through its plugin authentication protocol and are not written to `NuGet.Config` or logs. See the [deployment guide](https://github.com/jasonouellet/NuGet.CredentialProvider.Pass/blob/main/DEPLOYMENT.md#security-limitations) for limitations and troubleshooting.

## Project

- [Contributing and local development](https://github.com/jasonouellet/NuGet.CredentialProvider.Pass/blob/main/CONTRIBUTING.md)
- [Changelog](https://github.com/jasonouellet/NuGet.CredentialProvider.Pass/blob/main/CHANGELOG.md)

## License

Licensed under the [MIT License](https://github.com/jasonouellet/NuGet.CredentialProvider.Pass/blob/main/LICENSE).
