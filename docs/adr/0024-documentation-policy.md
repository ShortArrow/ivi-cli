# 0024. Documentation Policy

- Status: Accepted

## Context

IVI-CLI is a CLI tool that operates on VISA / IVI / HiSLIP / VXI-11 — all international standards — and is positioned as OSS. Its primary contributors today are Japanese-native, but the audience and potential contributor base are international.

We need a single source of truth for:

- Which kinds of documents the project keeps, where they live, and who they target.
- The natural language of those documents (English-primary vs bilingual).
- Inline code documentation scope (XML doc comments).
- CHANGELOG strategy.
- The pattern for paired bilingual documents (PRD-style language switcher).

This ADR establishes those conventions. It is the first ADR written in English; pre-existing Japanese ADRs and the domain glossary will be translated in a follow-up commit per this policy.

## Decision

### 1. Document catalog

| Category | Location | Purpose |
| --- | --- | --- |
| PRD | `docs/PRD.md` (+ optional `docs/PRD.jp.md`) | Product requirements; reader-facing |
| ADR | `docs/adr/NNNN-*.md` | Architectural decisions; living documents tracked in git |
| Domain Glossary | `docs/domain-glossary.md` | Ubiquitous-language catalog of Entities / Value Objects / Domain Services |
| README | `/README.md` (+ optional `docs/README.jp.md`) | Project intro, install, quick start; reader-facing. The English `README.md` stays at the repo root so GitHub renders it on the project home page; translations live under `docs/` so added languages don't clutter the root. |
| CONTRIBUTING | `docs/CONTRIBUTING.md` (+ optional `docs/CONTRIBUTING.jp.md`) | Developer onboarding. Under `docs/`; GitHub still surfaces it as the repository's contributing guideline. |
| CHANGELOG | `docs/CHANGELOG.md` | Release-by-release user-visible changes |
| Conformance | `docs/conformance.md` (+ optional `docs/conformance.jp.md`) | How ivi-cli relates to each standard it implements: what it follows, where it deviates, and what it defines where the standard is silent; reader-facing |
| Guides | `docs/guides/` | How to do one thing, or how to tell one thing, for a user; reader-facing |
| User manual / tutorials | `docs/user/` (future) | Long-form user-facing docs |
| API reference | Generated from XML doc comments (future) | Public API surface |
| `--help` text | Embedded in code via System.CommandLine annotations | Authoritative source for CLI usage |
| Command reference | `docs/cli-reference.md`, generated from the command tree | Every command, argument and option with its `--help` text; never edited by hand (§11) |

README, CONTRIBUTING, and CHANGELOG are deferred until they have a non-trivial first revision (README when Phase 1 scaffolding is runnable; CONTRIBUTING when an external contributor is anticipated; CHANGELOG at the `v0.1.0` release tag).

### 2. Language policy

- **English is the primary language for all repository artifacts** — ADRs, domain glossary, code identifiers, code comments, docstrings, commit messages, PR titles/descriptions, `--help` text, CHANGELOG, CONTRIBUTING.
- **Japanese translations are permitted only for reader-facing documents** as i18n companions: PRD, README, CONTRIBUTING, conformance and the guide `docs/guides/simulated-or-real.md`, which decides whether a command reaches hardware. ADR / glossary / source artifacts are English-only.
- Paired bilingual documents use the language-switcher pattern (see §4).
- Translations must be kept in sync within the same PR that changes the canonical English. If sync is broken and not repairable, the lagging translation file is archived rather than left misleading.
- A page may change on its own when the other language has nothing to follow: end the commit subject with `[jp-only]` for the Japanese page, `[en-only]` for the English page or `[wording-only]` for either; this holds only when every commit that touched the page, merges aside, carries a mark for its language. The mark holds per page, so one marked commit does not excuse another page in the same pull request.

### 3. ADR conventions

[ADR 0000](0000-adr-policy.md) sets how ADRs are numbered, structured and kept.

### 4. Bilingual document switcher

Paired documents place the switcher at the top, with the current language emphasized in bold and the other as a relative link:

```markdown
**English** | [日本語](PRD.jp.md)
```

and on the JP side:

```markdown
[English](PRD.md) | **日本語**
```

Both files share the same heading structure and section order so cross-reference is trivial.

**Navigation links point to the English canonical only.** When one document links to another (e.g. the README's documentation index linking to the PRD or CONTRIBUTING), it links the English file and does *not* append inline per-language variants such as `([日本語](...))`. Readers switch language via the target document's own top-of-file switcher. This keeps index lines from growing one entry longer per added language; the whole-document switcher header is the single place a language choice is offered.

### 5. Domain glossary

`docs/domain-glossary.md` is a living document:

- Updated via normal PRs without requiring a new ADR.
- Classification changes (e.g. promoting a Value Object to an Entity) must be justified in the PR description.
- The glossary is the single source of truth for type names and terminology used in code, tests, logs, and other documents.

### 6. Code documentation (XML doc comments)

- **Scope**: XML doc comments are **required on the public API surface** — public types, public methods, public properties, and public records exposed by each assembly's public namespace.
- **Internal and private** members get comments only when the *why* is non-obvious. Names should carry the *what*.
- **`<summary>`** is required on public members. **`<param>`, `<returns>`, `<exception>`** are required when relevant (side effects, failure modes, exception contracts).
- **`<remarks>`** is the place to document contract evolution and forward compatibility notes.
- Inline `//` comments inside method bodies are reserved for non-obvious *why* (hidden constraints, subtle invariants, workarounds). Do not narrate *what* the code does.

### 7. CHANGELOG

- Format: [Keep a Changelog](https://keepachangelog.com/) style, hand-curated.
- Conventional Commits in git history serve as a hint, not an auto-generation source. Maintainer decides what is user-visible and how to phrase it.
- The file is created at the `v0.1.0` release tag, not before.

### 8. README (deferred)

When created, it must contain:

- One-sentence project description.
- Stability indicator (`alpha` / `beta` / `stable`).
- Quick install and quick usage example.
- Links to PRD, the ADR directory, and the domain glossary.
- License.

It does not contain a hand-maintained ADR index (manual index files are explicitly excluded from this project's documentation set due to maintenance burden).

### 9. CONTRIBUTING (deferred)

When created, it must reference:

- Required toolchain versions (.NET, OS support).
- Branching strategy (ADR 0022).
- Testing requirements (ADR 0009).
- Commit message convention (Conventional Commits).
- The fact that the documentation language is English (this ADR).

### 10. Migration plan for pre-existing Japanese documents

In effect as of this ADR's acceptance:

1. The five accepted Japanese ADRs (`0003`, `0009`, `0021`, `0022`, `0023`) will be translated to English in a single follow-up commit. The translation is an in-place update; no supersession is required.
2. `docs/domain-glossary.md` will be translated to English in the same follow-up commit.
3. Skeleton ADRs `0001`–`0020` already have English titles; their bodies remain `TBD` and are unaffected.
4. `docs/PRD.md` (English) is already the canonical PRD; `docs/PRD.jp.md` remains as the optional bilingual companion under §4.

### 11. Documents follow the change

A user learns ivi-cli from its documents, and a document that lags the code
misleads without any error. Review alone missed it: commands reached `main`
before the PRD described them, and feature and fix changes before their
CHANGELOG entry. So the rules that a machine can decide are checked by
`.github/scripts/docs-follow.sh`, in the `docs-sync-check` job on every pull
request and in the pre-push hook against `origin/main`:

- A bilingual pair (§2) changes on both sides or on neither.
- A pull request whose title is a `feat`, `fix` or `perf`, or marks a breaking
  change, and that changes `src/`, adds to `docs/CHANGELOG.md`. Without a
  title, as before a push, the subjects of its commits decide.
- `docs/cli-reference.md` is generated from the command tree, and a test fails
  when the two differ, so any change to a command, an argument, an option or
  its `--help` text changes that page. When it changes, the PRD and the
  CHANGELOG change too, and when a command is added or removed, so does the
  README's command map.
- A test that pins command output, a `*FormatterTests.cs`, that loses or
  rewrites an expected line marks a change to an output contract, which the
  PRD and the CHANGELOG follow. Adding an expectation does not.

A commit line `Docs-Unaffected: <reason>` lifts every rule but the pairs; the
job prints the reason, so the exception is reviewed rather than silent.

The check sees that a document changed, not that it says the right thing, and
it does not see a change in behaviour that alters no command and is not typed
`feat`, `fix` or `perf`, nor human-readable output, exit codes, log text or the
`config.toml` and scenario formats. Those stay with review.

## Consequences

**Pros**

- Documentation is accessible to international contributors and users.
- Single language for the repository reduces sync overhead (only PRD/README have i18n companions).
- Authoritative source of `--help` text being in code prevents drift between code and docs.

**Cons**

- Japanese-native contributors carry a small reading-comprehension cost for ADRs and glossary.
- Bilingual PRD / README require synchronized PRs; partial updates are not allowed.

**Mitigations**

- ADRs are short, structured, and follow a fixed template. Reading-comprehension cost amortizes as contributors become familiar with the recurring vocabulary.
- For paired documents, the `docs-sync-check` job and the pre-push hook enforce sync (§11).
- AI-assisted reading is a practical fallback for any contributor who needs a quick summary in their native language.
