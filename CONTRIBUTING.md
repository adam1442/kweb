# Contributing to kweb

1. Read [docs/SPEC.md](docs/SPEC.md) first. It is normative; if code and SPEC disagree, fix the code or write an ADR.
2. Verify any API, package version or CSS/HTML behaviour against an official source (learn.microsoft.com,
   docs.avaloniaui.net, nuget.org, W3C/WHATWG, MDN, the library's own repository) and record it, with the URL and
   retrieval date, in a new `docs/decisions/NNNN-title.md` (copy [the template](docs/decisions/0000-template.md)).
3. Build and test locally with the commands in the [README](README.md). Warnings are errors. Public API is tracked in
   `PublicAPI.Shipped.txt` / `PublicAPI.Unshipped.txt` per library.
4. No placeholders, no `NotImplementedException`, no skipped or disabled tests, no `Assert.True(true)`. If something
   cannot be finished, implement a smaller real slice and record the rest in [docs/PROGRESS.md](docs/PROGRESS.md).
5. A feature is "supported" only when its conformance tests pass in CI against Chromium. Never edit expected results
   to make a test pass and never loosen a tolerance without an ADR.
6. Things that need a human eye go to [docs/MANUAL_CHECKS.md](docs/MANUAL_CHECKS.md).
7. Versions live only in `Directory.Packages.props` (never put `Version=` on a `PackageReference`). Third-party GitHub
   Actions are pinned by full commit SHA ([ADR-0017](docs/decisions/0017-pin-actions-by-sha.md)).
8. Before every commit run `bash tools/secret-scan.sh` and `python3 tools/check_doc_links.py docs README.md CONTRIBUTING.md THIRD_PARTY_NOTICES.md`.
   Never commit credentials.
