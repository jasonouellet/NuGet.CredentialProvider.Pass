# Changelog

Ce fichier suit le format [Keep a Changelog](https://keepachangelog.com/fr/1.1.0/)
et ce projet respecte [Semantic Versioning](https://semver.org/lang/fr/).

## [Unreleased]

### Added

- Documentation projet initiale (`README.md`, `CONTRIBUTING.md`).

## [1.0.1] - 2026-12-17

### Fixed

- Ajustement du timeout `pass` selon le contexte NuGet:
  - requête non interactive: `8s`
  - requête interactive avec `GPG_TTY` utilisable: `90s`
  - fallback automatique à `8s` si terminal non utilisable.
- Conservation des garanties de sécurité (annulation, arrêt process, pas de fuite de secrets).
- Extension des tests pour les chemins interactifs/non-interactifs et TTY indisponible.

## [1.0.0] - 2026-12-17

### Added

- Implémentation du plugin NuGet cross-platform (protocole `2.0.0`).
- Support de découverte native NuGet (user-level, netcore).
- Authentification via `pass`/GPG (`jfrog/user`, `jfrog/token`).
- Validation stricte d’URI pour la source Artifactory autorisée.
- Gestion de timeout/annulation/erreurs en mode défensif.
- Tests bootstrap, sécurité, concurrence et intégration réelle (`dotnet`).
- Guide de déploiement: `DEPLOYMENT.md`.
