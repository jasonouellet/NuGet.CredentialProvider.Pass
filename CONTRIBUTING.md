# Contributing

Merci de contribuer à **NuGet.CredentialProvider.Pass**.

## Principes

- Prioriser la sécurité et la non-divulgation des secrets.
- Conserver la compatibilité avec le protocole NuGet officiel.
- Limiter les changements au périmètre demandé.

## Setup local

```bash
dotnet --version
dotnet build NuGet.CredentialProvider.Pass.slnx -v minimal
dotnet run --project tests/CredentialProvider.Pass.Tests/CredentialProvider.Pass.Tests.csproj
```

## Standards de contribution

1. Utiliser des commits **Conventional Commits** (`feat:`, `fix:`, `docs:`, `test:`, `chore:`...).
2. Ajouter/adapter les tests pour tout changement de comportement.
3. Ne jamais introduire de secret réel dans le code, les tests, les logs, ou la doc.
4. Ne pas modifier automatiquement les configurations globales utilisateur (NuGet, shell, pass/GPG) sans demande explicite.

## Sécurité

- Ne pas logger:
  - username
  - token
  - payloads sensibles
- Préférer des secrets synthétiques en test (ex: `TEST_SECRET_DO_NOT_EXPOSE_123456789`).
- Toute régression potentielle de fuite doit être traitée comme bloquante.

## Pull requests

Inclure dans la PR:

- le contexte du changement,
- les fichiers modifiés,
- les commandes exécutées,
- le résultat attendu/observé,
- les impacts sécurité éventuels.

## Documentation

Mettre à jour la documentation associée si besoin:

- `README.md`
- `DEPLOYMENT.md`
- `CHANGELOG.md`
