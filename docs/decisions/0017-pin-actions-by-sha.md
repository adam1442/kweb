# ADR-0017: Pin third-party GitHub Actions by full commit SHA

- **Status:** Accepted
- **Date:** 2026-12-27

## Context

Workflows run with repository permissions; a moved tag of a third-party action would run unreviewed code.

## Decision

Every `uses:` of a third-party action is pinned to a full 40-character commit SHA with the human-readable tag in a trailing comment. SHAs were looked up through the GitHub API (`releases/latest`, then `git/ref/tags/<tag>`; each tag object was a plain commit) on 2026-12-27: `actions/checkout` v7.0.1 = `3d3c42e5aac5ba805825da76410c181273ba90b1`; `actions/setup-dotnet` v6.1.0 = `0f4a354dd5547a28c70b7853dbd95d5b67886e73`; `actions/upload-artifact` v7.0.2 = `cf430e030ddbb5b0abf93d22962f4752f3646cd9` (not used yet, recorded for the conformance workflow). `.github/dependabot.yml` proposes SHA bumps weekly. Workflow `permissions` default to `contents: read`.

## Justification

GitHub's hardening guide states: “For repositories that cannot adopt a lockfile, you can: Pin actions to a full-length commit SHA Pin references to actions to a commit SHA in your workflow files.”

## Alternatives considered

Tag pinning (`@v7`): mutable. Branch pinning: worse.

## Consequences

Dependabot PRs must be reviewed; the pinned SHA's tag must be re-checked on each bump.

## Sources

- <https://docs.github.com/en/actions/security-for-github-actions/security-guides/security-hardening-for-github-actions> — security hardening for GitHub Actions (retrieved 2026-12-27)
- <https://api.github.com/repos/actions/checkout/releases/latest> — latest release tag of actions/checkout (retrieved 2026-12-27)
- <https://api.github.com/repos/actions/setup-dotnet/releases/latest> — latest release tag of actions/setup-dotnet (retrieved 2026-12-27)
- <https://api.github.com/repos/actions/upload-artifact/releases/latest> — latest release tag of actions/upload-artifact (retrieved 2026-12-27)
