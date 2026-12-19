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
```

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

## Documentation

Update related documentation as needed:

- `README.md`
- `DEPLOYMENT.md`
- `CHANGELOG.md`
