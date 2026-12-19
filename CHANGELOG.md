# Changelog

This file follows the [Keep a Changelog](https://keepachangelog.com/fr/1.1.0/)
format, and this project adheres to [Semantic Versioning](https://semver.org/lang/fr/).

## [Unreleased]

### Added

- Initial project documentation (`README.md`, `CONTRIBUTING.md`).

## [1.0.1] - 2026-12-17

### Fixed

- Adjusted the `pass` timeout according to the NuGet context:
  - non-interactive request: `8s`
  - interactive request with a usable `GPG_TTY`: `90s`
  - automatic fallback to `8s` if the terminal is unusable.
- Preserved security guarantees (cancellation, process termination, no secret leakage).
- Extended tests for interactive and non-interactive paths and unavailable TTYs.

## [1.0.0] - 2026-12-17

### Added

- Implemented the cross-platform NuGet plugin (protocol `2.0.0`).
- Added native NuGet discovery support (user-level, netcore).
- Authentication via `pass`/GPG (`jfrog/user`, `jfrog/token`).
- Strict URI validation for the authorized Artifactory source.
- Defensive timeout, cancellation, and error handling.
- Bootstrap, security, concurrency, and real integration tests (`dotnet`).
- Deployment guide: `DEPLOYMENT.md`.
