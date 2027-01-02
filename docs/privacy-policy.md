# Privacy Policy

The author of ivi-cli receives no information from its users. ivi-cli has no
analytics, no crash reporting, no update check and no account. This document
describes what the tool stores on the user's computer, what it sends, and
where it sends it.

This policy covers ivi-cli 0.5.0 and later, and the mock instrument container
image built from the same source. It is published by the author of ivi-cli
(ShortArrow) in the repository https://github.com/ShortArrow/ivi-cli. The
person who installs and runs ivi-cli (the operator) controls all of the data
below.

## What is stored, and where

All files live under one per-user folder. The table shows the Windows and
Linux defaults; macOS differences are described below the table. Each location
can be moved with the setting in the last column.

| Data | Windows | Linux | Override |
| --- | --- | --- | --- |
| Configuration (`config.toml`): device aliases, VISA resource addresses (host names, IP addresses and serial ports), servers, routes and settings | `%LOCALAPPDATA%\ivi-cli\config.toml` | `$XDG_CONFIG_HOME/ivi-cli/config.toml` | `IVICLI_CONFIG` |
| Current device (`session.json`) and mock scenarios (`scenarios/`) | in the same folder as `config.toml` | in the same folder as `config.toml` | follows `IVICLI_CONFIG` |
| Management API tokens (`api-tokens.toml`): id, SHA-256 hash, label, creation time, last-use time, scopes, expiry | `%LOCALAPPDATA%\ivi-cli\auth\` | `$XDG_CONFIG_HOME/ivi-cli/auth/` | `IVICLI_AUTH_DIR` |
| Audit log (`audit.ndjson`) | `%LOCALAPPDATA%\ivi-cli\audit\` | `$XDG_CONFIG_HOME/ivi-cli/audit/` | `IVICLI_AUDIT_DIR` or `[audit].path` |
| Application logs (`ivi-cli-*.log`) | `%LOCALAPPDATA%\ivi-cli\logs\` | `$XDG_STATE_HOME/ivi-cli/logs/` | `IVICLI_LOG_DIR` or `--log-file` |
| Background server process ids, with the time of each record, the start of the process and, on Linux, the random id the system gives each boot | `%LOCALAPPDATA%\ivi-cli\servers\` | `$XDG_STATE_HOME/ivi-cli/servers/` | `IVICLI_SERVER_STATE_DIR` |
| Plugins the operator installs | `%LOCALAPPDATA%\ivi-cli\plugins\` | `$XDG_CONFIG_HOME/ivi-cli/plugins/` | `IVICLI_PLUGINS_DIR` |
| Traffic captures (opt-in) | the path set in `IVICLI_CAPTURE` | the path set in `IVICLI_CAPTURE` | none |

On macOS, application logs go to `~/Library/Logs/ivi-cli/`, and server
process records go to `~/Library/Application Support/ivi-cli/servers/`. All other
files use the locations in the Linux column.

### Management API tokens

`ivicli api token create` prints the token once. Only its SHA-256 hash is
written to disk; the token itself is not stored.

### Audit log

The audit log is on by default. It appends one JSON line per event:

- authentication success or failure on the Management API, with the token
  label or client certificate name;
- Management API requests: method, path, status, caller, latency;
- changes to configuration and mock scenarios, with the operating-system user
  name of the person who made them (`cli/<user name>`);
- gateway server start, stop, crash and certificate reload.

The audit log is never rotated or trimmed by ivi-cli. Set
`[audit] enabled = false` in `config.toml` to turn it off.

### Application logs

By default, ivi-cli writes application logs as JSON at Information level.
`-v` and `-vv` record more detail. Log lines can contain device names, VISA
resource addresses and, in error messages, SCPI commands. A new file starts
each day or when the current file reaches 100 MB. ivi-cli keeps the newest 30
files and deletes older ones.

### Traffic captures

Off by default. When the environment variable `IVICLI_CAPTURE` names a file,
every instrument operation is appended to it: time, device, operation, the
data written, the response read, success and latency. A relative path is
placed in the log folder.

## What is sent, and where

ivi-cli sends data only to endpoints the operator configures:

- **Instruments.** SCPI commands go to the instruments and gateways named in
  the configuration or on the command line. Discovery commands probe the
  local network for instruments.
- **Management API and gateways.** When the operator starts a server, it
  listens for clients on the address and port the operator chose.
- **OpenTelemetry (opt-in).** Off by default. With `[telemetry] enabled =
  true`, traces and metrics are sent to `[telemetry].otlp_endpoint` when it is set.
  Otherwise they are sent to `OTEL_EXPORTER_OTLP_ENDPOINT` when it is set. If
  neither is set, they are sent to `http://localhost:4317`. The
  operator owns that collector and what it keeps.

Nothing is sent to the author.

## Download sites

ivi-cli can be downloaded from GitHub Releases, NuGet, the Arch User
Repository and the GitHub Container Registry (the mock instrument image), and
from any other package repository that lists it. Each of these sites may keep
download records under its own policies. Those download records do not reach
the author.

## Removing data

- Device aliases: `ivicli visa remove <name>`, or edit `config.toml`.
- Management API tokens: `ivicli api token revoke <id>` deletes the entry.
  A command or listener killed while writing can leave a copy beside the
  token file (`api-tokens.toml.new`, or `api-tokens.toml.tmp` from an
  earlier version) that still holds the hash and label. The next change
  overwrites the `.new` copy. Before deleting the `.tmp` copy, check that
  `api-tokens.toml` exists. An earlier version killed at the wrong moment can
  leave the `.tmp` file as the only copy of the tokens.
- Audit log, application logs and traffic captures: delete the files.
- All data: delete the folders and files listed in the table above.
  Uninstalling ivi-cli does not remove them.

## Operator responsibilities

The operator decides which instruments, networks and collectors ivi-cli
talks to. The operator also decides who can read the folders above, how long
to keep the audit log and traffic captures, and whether site rules apply to
this data. The configuration, application logs, audit log and traffic captures
can contain network
addresses, user names and instrument commands; treat them accordingly.

## Contact

Ask questions or report an error in this policy by opening an issue at
https://github.com/ShortArrow/ivi-cli/issues. Report a security problem
privately as described in
[SECURITY.md](https://github.com/ShortArrow/ivi-cli/blob/main/SECURITY.md).

## Changes

Effective date: 2026-12-19. Last updated: 2027-01-01.

Changes to this policy are made in this file and are visible in its Git
history.
