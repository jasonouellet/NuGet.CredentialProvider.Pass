# NuGet.CredentialProvider.Pass

Provider d’authentification NuGet cross-platform pour Linux/WSL, basé sur `pass` + GPG, sans wrapper shell et sans credentials persistés dans `NuGet.Config`.

## Objectif

Permettre l’authentification native pour:

- `dotnet restore`
- `dotnet build`
- `dotnet test`
- `dotnet tool install`

Le provider est volontairement restreint à la source Artifactory autorisée:

- `https://iafgprod.jfrog.io/artifactory/api/nuget/v3/stable-nuget-virtual/index.json`

## Fonctionnalités

- Plugin NuGet officiel (protocole `2.0.0`) via `NuGet.Protocol.Plugins`.
- Découverte native NuGet (installation user-level dans `~/.nuget/plugins/netcore`).
- Lecture des secrets via `pass show jfrog/user` et `pass show jfrog/token`.
- Validation stricte d’URI (scheme/host/path/port/userinfo/query/fragment).
- Gestion défensive: timeout, annulation, erreurs contrôlées, no-leak dans les logs.

## Prérequis

- .NET SDK 10 (build du provider ; la dernière version 10.0 installée est sélectionnée par `global.json`).
- `pass` et `gpg` installés et fonctionnels pour l’utilisateur courant.
- Entrées `pass` existantes:
  - `jfrog/user`
  - `jfrog/token`

## Build et tests

```bash
dotnet build NuGet.CredentialProvider.Pass.slnx -v minimal
dotnet run --project tests/CredentialProvider.Pass.Tests/CredentialProvider.Pass.Tests.csproj
```

## Déploiement

Guide complet: [`DEPLOYMENT.md`](./DEPLOYMENT.md)

Publication nuget.org: voir la section **Trusted Publishing (GitHub Actions)** dans [`DEPLOYMENT.md`](./DEPLOYMENT.md).

## Sécurité (résumé)

- Pas de stockage des credentials dans `NuGet.Config`.
- Pas de variables d’environnement persistantes pour les credentials.
- Logs sur `stderr` sans exposition des secrets.
- Les credentials ne transitent qu’au sein de la réponse protocolaire NuGet officielle.

## Licence

À définir.
