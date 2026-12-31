# 0036. Management API authentication (PAT)

- Status: Accepted

## Context

ADR 0034 §5 and ADR 0035 §5 both pinned the v1 stance — "no
authentication, loopback only" — as the cost of shipping the HTTP +
WebSocket transports without holding for an authn design. Operators
who needed lab-network access either ran a reverse proxy with its own
auth or accepted that any local user could drive the instruments.
This ADR retires that constraint with a PAT (Personal Access Token)
flow: tokens are minted by a CLI verb, persisted as SHA-256 hashes,
validated by a single middleware that gates both HTTP and WebSocket
entry points.

## Decision

### 1. Token format

```
ivicli_pat_<base64url(32 random bytes)>
```

- 32 bytes from `RandomNumberGenerator.GetBytes` → base64url (no
  padding, `-` and `_` replacements) → ~54-character total length.
- The `ivicli_pat_` prefix lets log scanners / GitHub secret-detection
  tooling recognise leaked tokens.
- Tokens are **shown to the operator exactly once** at creation time;
  only the SHA-256 hex of the raw token is persisted.

### 2. Storage

- File: `<auth-dir>/api-tokens.toml`. `auth-dir` resolves per OS via
  `IviPaths.ResolveAuthDirectory()`:
  - Linux: `$XDG_CONFIG_HOME/ivi-cli/auth/` (default
    `~/.config/ivi-cli/auth/`)
  - macOS: `~/.config/ivi-cli/auth/`
  - Windows: `%LOCALAPPDATA%\ivi-cli\auth\`
- Override: `IVICLI_AUTH_DIR` environment variable.
- Layout: one `[[token]]` table per entry with
  `id` / `hash` / `label` / `createdAt` / `lastUsedAt?` /
  `scopes?` / `expiresAt?`.
- **Strict reading:** The store reads only `[[token]]` tables with the keys
  `id`, `hash`, `label`, `createdAt`, `lastUsedAt`, `scopes`, and `expiresAt`.
  Each key appears once per table. Dates are quoted strings in the form
  `yyyy-MM-ddTHH:mm:ss`, with an optional fraction and an optional offset.
  They are read as UTC when no offset is given. When present, `scopes` is a
  non-empty list of strings. An unknown key or a known key in another form
  makes the whole file unreadable, and the error names the key. This prevents
  a token from being read as absent, a scoped token as unrestricted, or an
  expiring token as never expiring. It also prevents the next write from
  dropping the entry.
- **Atomic write:** The listener and every `api token` command share the
  file. A change reads, changes and writes the document while holding
  `<path>.lock`. The operating system holds the lock and releases it when
  the holder ends. The lock file remains in place. No caller can save a
  document read earlier. New content goes to `<path>.new`, which replaces
  the token file in one step, so a reader never finds the file missing.
  On Windows this uses a rename with POSIX semantics because the ordinary
  move is refused while anybody reads the file.

  On any Windows volume, a program that keeps the file open without sharing
  delete makes the change fail after short retries. The change is then not
  reported as done. A Windows volume that lacks the POSIX rename falls back
  to the ordinary move. There, a reader that keeps the file open makes the
  change fail in the same way.

  On Unix the lock is advisory: it binds the programs that take it, which
  are the listener and the `api token` commands of this version and later.

  The aim is that no token comes back and none is lost through writers
  running at once. Revoking the last token still leaves a store without
  tokens.

### 3. Bypass list

These paths always pass authentication (so reverse proxies and
health-check probes don't need to know about tokens):

- `GET /healthz`
- `GET /openapi/v1.json`

### 4. Non-loopback gate

The CLI `api start` verb refuses to bind a non-loopback address
unless one of:

- ≥ 1 token is configured (`ivicli api token create`).
- `--allow-anonymous` is passed (explicit opt-out).

The gate runs **before** the listener binds, so a misconfigured
operator gets a remediation message immediately instead of an
exposed listener.

When the token file exists but is not in the form the program writes or
cannot be read, `api start` refuses to start with exit code 4 on every
address, including with `--allow-anonymous`, because it cannot know whether
tokens are configured. A file without tokens, which revoking the last token
leaves, is an empty store and follows ADR 0034 §5 on loopback.

### 5. Validation paths

| Transport | Where the token comes from |
| --- | --- |
| HTTP routes | `Authorization: Bearer <token>` header |
| WebSocket upgrade | `Sec-WebSocket-Protocol: ivi-cli-pat.<token>` (one of the requested sub-protocols) |

The WebSocket convention exists because browsers cannot send custom
HTTP headers on the WS handshake; carrying the token as a
sub-protocol is the standard browser-WS auth pattern. The server
**does not echo the token back** in the negotiated sub-protocol —
only the `ivi-cli-pat` prefix.

### 6. Comparison

Token hashes are compared with
`System.Security.Cryptography.CryptographicOperations.FixedTimeEquals`
against the lowercase-ASCII hex of the SHA-256 to eliminate timing
side-channels.

### 7. Last-used touch

The request proceeds without waiting for the last-used update. The update
applies to the current document through the store, so it cannot bring back
a token removed since the authentication read. It is attempted at most once
a minute for each token and listener, whether or not the write succeeds.
The time in `api token list` can therefore be up to a minute old, or older
when the write fails.

### 8. Error envelope

401 responses match the ADR 0034 §3 shape:

```json
{ "error": { "code": "unauthorized", "message": "..." } }
```

Codes:

- `unauthorized` — generic missing / invalid / expired token (v1
  rolls them all into one to avoid an oracle).
- `token_store_unavailable` — the on-disk file could not be read.

## Out of scope (v2 candidates)

- ~~**Token expiry / rotation policy**~~ — landed in
  [ADR 0044](0044-pat-scopes-and-expiry.md). `--expires` accepts
  duration shortcuts or ISO-8601; expired tokens audit
  `AuthFailed("expired_token")` and 401. Refresh-token flow stays
  deferred.
- ~~**Scopes / per-route permissions**~~ — landed in
  [ADR 0044](0044-pat-scopes-and-expiry.md). Four v1 scopes
  (`read:devices`, `read:servers`, `read:scenarios`, `write:scpi`);
  `RoutePermissions` static table maps method+path to required
  scope; mismatches return 403 + `insufficient_scope` audit.
- **TLS / mTLS** — landed in [ADR 0039](0039-management-api-tls.md).
  TLS is opt-in (`[api.tls] enabled = false` by default). PAT and
  mTLS compose: mTLS gates *who* can connect to the listener, PAT
  gates *what* they can do.
- **OIDC / SSO** federation — separate ADR.
- ~~**Audit log of auth events**~~ — landed in
  [ADR 0043](0043-audit-log.md). The middleware emits
  `AuthSucceeded` / `AuthFailed` events with stable reason codes
  (`missing_token`, `invalid_token`, `no_tokens_configured`,
  `token_store_unavailable`, plus `expired_token` /
  `insufficient_scope` from ADR 0044) per request. If a future
  Management-API path mutates config (none today), the
  `IAuditSubject` extension surface lets `ConfigMutated.Subject`
  be sourced from `HttpContext.User` as `api/{token.Label}` —
  mirrors the `cli/{user}` convention.
- **Rate limiting / brute-force protection** — v1 stance is
  loopback-default + opt-in non-loopback; v2 can layer in IP
  throttling once concrete deployments emerge.

## Consequences

- The non-loopback HTTP + WebSocket surface is safe to expose to the
  lab network as long as at least one token is configured.
- ADRs 0034 §5 and 0035 §5 update to point here for the active authn
  contract.
- No new package dependency; SHA-256 +
  `CryptographicOperations.FixedTimeEquals` are BCL-tier.
- The `ivi-cli-pat_` prefix is now a stable identifier that lets
  third-party secret scanners detect leaked tokens.
