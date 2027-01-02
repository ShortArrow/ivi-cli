**English** | [日本語](CONTRIBUTING.jp.md)

# Contributing to ivi-cli

Thanks for considering a contribution. This file is a **navigation hub** — each topic links to the Architecture Decision Record (ADR) that governs it. Policies live in those ADRs so they have a single source of truth.

## Getting started

```sh
git clone https://github.com/ShortArrow/ivi-cli.git
cd ivi-cli
dotnet tool restore
dotnet restore --locked-mode
dotnet build
dotnet test --filter "Category!=Integration"
```

The first `dotnet build` runs `dotnet husky install` and wires the local hooks.

## Branching & commits

GitHub Flow (single `main`, short-lived topic branches, squash-merge, Conventional Commits) — see [ADR 0022](adr/0022-branching-strategy.md).

## Local hooks

Husky.Net pre-commit runs CSharpier. Pre-push runs the documents check described under [Documentation](#documentation) against `origin/main`, so fetch first. Build and tests are not run on push — that is CI's job (`pr.yml`) — see [ADR 0025](adr/0025-dev-automation-hooks.md).

## CI gating

`pr.yml` (PR), `nightly.yml` (scheduled, includes Integration), `release.yml` (tagged) — see [ADR 0020](adr/0020-ci-cd-strategy.md). The `docs-sync-check` job enforces that the documents follow the change, bilingual pairs included (see [Documentation](#documentation)).

## Adding a dependency

A new package reference is also a redistribution obligation: its assembly ships beside `ivicli` in the release archives, the container image, and the tool package. Add an entry for it to `THIRD-PARTY-NOTICES.md` in the same PR — the `notices-sync` job compares that file against `src/IviCli.Cli/packages.lock.json` and fails on a package with no entry as well as on an entry with no package. Read the terms from the project itself rather than from the package: several dependencies declare no license at all in their NuGet metadata. See [ADR 0046](adr/0046-licensing.md).

## Documentation

All repository documentation is English-primary. Japanese mirrors (`*.jp.md`) are required for the PRD, README, and this file via an `**English** | [日本語](...)` switcher header — see [ADR 0024](adr/0024-documentation-policy.md).

The documents change in the same pull request as the code they describe. `.github/scripts/docs-follow.sh` fails a pull request, and a push, when:

- the PRD, README, this file, the conformance document or the guide `simulated-or-real` changes in one language only. A page may change alone when the other language has nothing to follow: end the commit subject with `[jp-only]` for the Japanese page, `[en-only]` for the English page or `[wording-only]` for either, and this holds for a page only when every commit that touched it, merges aside, carries a mark for that page's language;
- a `feat`, `fix` or `perf` change, or a breaking one, touches `src/` without an entry under `[Unreleased]` in `docs/CHANGELOG.md`;
- `docs/cli-reference.md` changes without the PRD and the CHANGELOG, or a command is added or removed without the README's command map;
- a `*FormatterTests.cs` changes an existing expected output without the PRD and the CHANGELOG.

`docs/cli-reference.md` is generated: after changing a command, an argument, an option or its `--help` text, run `IVICLI_UPDATE_CLI_REFERENCE=1 dotnet test --project tests/IviCli.Cli.Tests -- --filter-class "*CliReferenceTests"` and commit the page. When no document describes a change, add a line `Docs-Unaffected: <reason>` to a commit message; the check prints the reason for the reviewer. The check sees that a document changed, not that it is right, and review still owns that.

## Architecture

Clean Architecture + DDD + handler-level CQRS (see [ADR 0003](adr/0003-architecture-style.md)) realised across the layer assemblies under `src/` and `tests/` (see [ADR 0021](adr/0021-repository-layout.md)); DI composition is governed by [ADR 0010](adr/0010-dependency-injection.md). The `NetArchTest` suite under `tests/IviCli.Cli.Tests/Architecture/` enforces the dependency direction on every PR.

## Tests

xUnit v3 + Shouldly + Testably.Abstractions. Tests mirror `src/` 1:1 (`IviCli.<Layer>.Tests`). TDD (Red → Green → Refactor) is expected for behavioural changes.

[user-behaviour.md](user-behaviour.md) lists what a user does and what should happen, and its "Pinned by" column names the tests for each row. A test that acts out a row through the real `ivicli` carries `[Trait("UserAction", "<row ID>")]`, and that row must name it; rows may also name ordinary tests, which carry no trait. Write a test's full name as `Class.Method`, or name a whole test class by its class name alone; if a test is renamed, update the rows that name it in the same pull request. `.github/scripts/user-behaviour-trace.sh`, run by `pr.yml`, fails on a name that does not exist, on a tagged test its row does not name, or on two rows with the same ID. The check does not tell whether the test asserts what the row says; review owns that.

Integration tests carry `[Trait("Category", "Integration")]`; they are skipped by default in the PR build, and run on `nightly.yml`.

## Quality assurance & support scope

What each release verifies, the pre-1.0 compatibility contract, the verified-instrument policy, and the support level — see [ADR 0047](adr/0047-quality-assurance-and-support-scope.md). Platform coverage (native test + smoke per shipped RID) — see [ADR 0016](adr/0016-cross-platform-policy.md). Vulnerabilities go through [SECURITY.md](../SECURITY.md), not public issues.

## ADRs

Every accepted decision lives under [`docs/adr/`](adr/). An ADR states the decision in force: when a decision changes, its ADR is rewritten in place through a normal PR, never superseded by a new one. [ADR 0000](adr/0000-adr-policy.md) sets the conventions.
