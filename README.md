**English** | [日本語](docs/README.jp.md)

# ivi-cli

[![Ask DeepWiki](https://deepwiki.com/badge.svg)](https://deepwiki.com/ShortArrow/ivi-cli)
[![NuGet Version](https://img.shields.io/nuget/v/ivi-cli)](https://www.nuget.org/packages/ivi-cli)
[![NuGet Downloads](https://img.shields.io/nuget/dt/ivi-cli)](https://www.nuget.org/stats/packages/ivi-cli?groupby=Version)

`ivi-cli` is an integrated CLI for managing, diagnosing, and operating instruments addressed via VISA/IVI.

> Status: **v0.6.0 (pre-1.0.0).** Landed: CLI core, HiSLIP / VXI-11 / SOCKET gateways, scenario-driven mock-VISA container (ghcr.io/shortarrow/ivi-cli-mock), a USB/IP gateway that exports a mock as a USB instrument or a COM port, serial instruments with or without a VISA runtime, Management HTTP / WebSocket API with PAT + TLS + audit, OpenTelemetry, and LAN + USB discovery (LXI mDNS + VXI-11 broadcast, the installed VISA runtime for USB, plus opt-in `--port` socket sweep). Breaking changes are still possible. See [CHANGELOG.md](docs/CHANGELOG.md).

## Highlights

- **Stateful, VISA-native CLI**
  - **A current device, like a shell's working directory.** `ivicli visa add psu1 <resource>` registers an alias once; `ivicli visa use psu1` makes it *the current device*, so every later `visa query` / `write` / `script` needs no target at all — no VISA resource, not even the alias.
  - **VISA-compatible.** Parses standard `TCPIP::`, `USB::`, `GPIB::` and `ASRL::` resource strings without proprietary syntax. `USB::` needs an installed VISA runtime; a serial port named in the resource (`ASRL/dev/ttyUSB0::INSTR`, `ASRLCOM3::INSTR`) does not, and `visa asrl add` says which port `ASRL1::INSTR` means on this machine.
  - **Automation-friendly.** Stdout carries data (including `--json`); stderr carries logs. Exit codes are POSIX-conventional. Shell completion ships for bash / zsh / PowerShell.
- **Discover & inspect**
  - **Auto-discovery.** `ivicli visa scan` walks the LAN via LXI mDNS / DNS-SD + VXI-11 portmapper broadcast and lists every responder; `--add` registers them all in one shot.
  - **IVI Configuration Store introspection.** `ivicli driver list` / `ivicli logical list` parse `IviConfigurationStore.xml` to enumerate installed IVI drivers and logical names — debugging "instrument talks but driver mismatched" without opening the Configuration Server GUI.
- **Backends & gateways**
  - **Multiple backends.** Local NI-VISA, HiSLIP, VXI-11, raw TCP SOCKET, serial port, Fake (programmable + scenario playback), Replay (strict deterministic playback) — all behind a single `IIviBackend` port.
  - **Gateway servers.** Expose a local instrument over HiSLIP (`TCPIP::host::hislip0::INSTR`) or raw socket so remote PyVISA / NI-VISA clients can drive it without redeploying the test.
- **Test without hardware**
  - **Run a mock instrument.** The `Fake` backend answers SCPI from a *scenario* — a scripted set of `query → response` rules, with a status byte a rule can raise a service request with — so `ivicli` (or your own VISA app) can talk to a stand-in with zero bench time.
  - **Plug the mock in over USB.** A `usbip` gateway exports a scenario-backed device over USB/IP; attach it with usbip-win2 (Windows) or `vhci-hcd` (Linux) and the host's own USB stack and vendor VISA see a USBTMC instrument (`USB0::0x1209::0x0001::<device>::INSTR`), or a plain COM port with the CDC-ACM profile.
  - **Capture, then replay.** Record a live session (`IVICLI_CAPTURE=<path>`) or a SCPI script run (`mock scenario record --from-script foo.scpi`) into a scenario, then answer from it with `mock scenario activate <scenario> --for <device>` — no hardware burned on regression checks.
  - **Run & lint SCPI scripts.** `visa script foo.scpi` runs a `.scpi` file — [SCPI](https://www.ivifoundation.org/downloads/SCPI/scpi-99.pdf) commands plus ivi-cli's inline assertions — against the current device; `visa lint foo.scpi` flags unknown SCPI roots (IEEE 488.2 + SCPI core) before you run it.
  - **Audit-friendly.** Set `IVICLI_CAPTURE=<path>` and every backend operation streams to an NDJSON log for post-hoc inspection — `tail -f path | jq`, or `ivicli mock received <device> --match ':VOLT'` to confirm out-of-band exactly which SCPI writes reached the mock when a test drives it through its own VISA stack.
- **Control plane (HTTP / WebSocket API)**
  - **JSON HTTP API.** `ivicli api start` exposes a JSON HTTP API at `http://127.0.0.1:8080/v1` (with `/openapi/v1.json`) so AI agents, dashboards, and CI scripts can list devices / fire SCPI queries / read status without speaking VISA.
  - **Browser-friendly streaming.** A WebSocket at `ws://127.0.0.1:8080/v1/devices/{name}/visa` carries `{op:'query',scpi:'…'}` frames and replies with `{event:'response',…}` — drop-in for any dashboard or AI agent runtime.
  - **Lock down the API.** `ivicli api token create` mints a PAT (shown once, only the hash is stored); the listener validates `Authorization: Bearer …` for HTTP and `ivi-cli-pat.<token>` for WebSocket so binding beyond loopback is safe.

## Install

```sh
# Self-contained single-file binary — no .NET install required.
# Download the artifact for your OS / arch from the GitHub Releases page.

# .NET tool — requires the ASP.NET Core 10 runtime, not just the base
# runtime (`ivicli api start` embeds an ASP.NET Core listener).
dotnet tool install -g ivi-cli
```

Releases ship for `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-x64`, and `osx-arm64`.

The [install guide](docs/guides/install.md) covers mise, the container, and what to do about `No frameworks were found` on distributions that package the .NET runtimes separately.

## Quick start

```sh
# 1. Register an instrument
ivicli visa add psu1 TCPIP0::192.168.0.10::inst0::INSTR
ivicli visa use psu1

# 2. Talk to it
ivicli visa query "*IDN?"
ivicli visa write "OUTP ON"

# 3. Record a scenario from it, answer from the scenario, then go back to the instrument
echo '*IDN?' > smoke.scpi
ivicli mock scenario record psu1-smoke --from-script smoke.scpi
ivicli mock scenario activate psu1-smoke --for psu1 &&
  ivicli visa query "*IDN?"
ivicli mock scenario deactivate --for psu1

# 4. Watch every registered instrument live (Ctrl+C to exit)
ivicli visa watch --interval 500

# 5. Expose the instrument over HiSLIP for remote clients
ivicli server add hislip-srv --type hislip --port 4880
ivicli server route add hislip-srv hislip0 psu1
ivicli server start hislip-srv
```

Configuration lives at the platform-specific XDG-style path:

| OS | Default path |
| --- | --- |
| Linux | `$XDG_CONFIG_HOME/ivi-cli/config.toml` (default `~/.config/ivi-cli/config.toml`) |
| macOS | `~/.config/ivi-cli/config.toml` |
| Windows | `%LOCALAPPDATA%\ivi-cli\config.toml` |

Override with the `IVICLI_CONFIG` environment variable.

## Try it now — no hardware

### 1. Inside the container

Start a container that plays an instrument. `ivicli` is already in it, so Docker is all you need for this step. Its name here is `bench`.

```sh
docker run -d --name bench -p 4880:4880 -p 5025:5025 ghcr.io/shortarrow/ivi-cli-mock:latest
```

`docker exec` runs a command inside that container. Choose what the instrument answers, then ask for it. `mock1` is the instrument's name in the container.

```sh
docker exec bench ivicli mock rule add default --match "MEAS:VOLT?" --respond 3.271
docker exec bench ivicli visa query mock1 "MEAS:VOLT?"
```

```text
3.271
```

The container also answers `*IDN?`, `*RST`, `*OPC?` and `SYST:ERR?` from the start.

### 2. From your own machine

So far nothing has left the container. To get the answer you chose from your own machine, restart the container. The servers behind its ports read the answers when they start.

```sh
docker restart bench
```

Wait until `docker ps` shows `healthy`.

Your own program can now connect to `TCPIP::localhost::hislip0::INSTR` (HiSLIP) or `TCPIP::localhost::5025::SOCKET` (raw socket). With `ivicli` [installed](#install) on your machine, `my-meter` is the name you give the instrument there:

```sh
ivicli visa add my-meter TCPIP::localhost::hislip0::INSTR
ivicli visa query my-meter "MEAS:VOLT?"
```

```text
3.271
```

Remove the container when you are done, and the name if you added it.

```sh
docker rm -f bench
ivicli visa remove my-meter
```

## Mock a VISA instrument

Building an app that drives a VISA instrument and want to test it without the hardware on the bench? Stand up a mock that answers your app's SCPI:

- **Run a ready-made mock** — the container above, or the bare CLI.
- **Author a scenario for *your* instrument** — map its `*IDN?`, queries, and state transitions.
- **Serve it** — `ivicli mock serve my-dmm --type hislip` listens and prints the resource to connect to; `ivicli mock unserve <name>` removes what it registered.
- **Point your app at it** — `ivicli` or any VISA client; NI-VISA / Keysight-VISA apps register the mock in NI MAX.

→ **[Mock a VISA instrument](docs/guides/mock-a-visa-instrument.md)** is the step-by-step guide; the **[PSU sample](docs/samples/psu/)** is a complete worked example (drop-in scenario + setup scripts).

## Subcommand map

| Group | Verbs | Purpose |
| --- | --- | --- |
| `visa` | `add` `remove` `list` `use` `current` `scan` `query` `write` `read` `status` `script` `monitor` `watch` `lint` + `asrl add` / `asrl list` / `asrl remove` | Manage and talk to instruments |
| `mock scenario` | `list` `create` `remove` `show` `activate` `deactivate` `record` `import` + `scene add` / `scene remove` | Author and capture mock-device scenarios |
| `mock received` | `<device>` | Confirm which SCPI writes a device received, read back from an `IVICLI_CAPTURE` traffic log |
| `mock serve` / `mock unserve` | `<scenario>` / `<name>` | Serve a scenario at one address in one command, and remove what that registered |
| `server` | `add` `remove` `list` `route add` / `route remove` / `route list` `start` `stop` `status` `log` | Gateway-server lifecycle |
| `api` | `start` `stop` `token create` `token list` `token revoke` | Management HTTP JSON API + WebSocket subprotocol + PAT auth |
| top-level | `doctor` `completion <shell>` | Environment health + shell autocomplete |

## Verbosity & format flags

| Flag | Effect |
| --- | --- |
| (none) | Information+ |
| `-v`, `--verbose` | Debug+ |
| `-vv` | Trace+ |
| `-q`, `--quiet` | Suppress console below Warning (file sink unaffected) |
| `--log-file <path>` | Override the rolling log file destination |
| `--log-format human\|json` | Console format (default `human`) |

## Shell completion

```sh
# bash: source from .bashrc
eval "$(ivicli completion bash)"

# zsh: source from .zshrc
eval "$(ivicli completion zsh)"

# PowerShell: source from your profile
ivicli completion powershell | Out-String | Invoke-Expression
```

Once installed, `<Tab>` expands subcommands, options, and runtime identifiers (device aliases, server names, scenario names).

## How it connects

`ivicli` sits between a caller and an instrument. The four ways you use it:

**1 · Drive real hardware**

```mermaid
flowchart LR
    u["you / CI"] -->|"VISA — NI-VISA / HiSLIP / VXI-11 / SOCKET"| c["ivicli"] --> i["instrument (LAN, USB/GPIB, serial)"]
```

**2 · Test without hardware**

```mermaid
flowchart LR
    u["you / CI"] --> c["ivicli"] -->|"Fake / Replay / mock container"| n["no hardware"]
```

**3 · Expose a local instrument**

```mermaid
flowchart LR
    r["remote PyVISA / NI-VISA client"] -->|"HiSLIP / SOCKET gateway"| c["ivicli"] --> i["local instrument"]
```

**4 · Control plane**

```mermaid
flowchart LR
    a["AI agent / dashboard / CI"] -->|"HTTP / WebSocket API"| c["ivicli"] --> i["instrument"]
```

The internal layering — Clean Architecture with a one-way dependency direction, enforced by an architecture-test suite — is a contributor concern, intentionally omitted from this user-facing README.

## Support & quality

**What every release verifies.** A `vX.Y.Z` release is published only after, at the tagged commit:

- each of the six binaries (win / linux / osx × x64 / arm64) is built, passes the unit + architecture test suite, and is smoke-run **on a native runner of the same OS and architecture**;
- the mock container passes a HEALTHCHECK + SCPI round-trip smoke natively on **both** amd64 and arm64 before the multi-arch push;
- the tag, project version, and CHANGELOG entry agree.

The integration suite (real sockets, PyVISA interop) runs nightly on three OSes; it is not a release gate.

**Compatibility promise (pre-1.0).** While the version is 0.x, two surfaces are stable contracts: the **`--json` output schemas** and the **`config.toml` / scenario TOML schema**. Breaking either requires a minor version bump (0.Y → 0.Y+1) with an explicit CHANGELOG entry — patch releases never break them. Everything else (human-readable output, log text, Management API shape, container internals) may change in any release until 1.0.

**Verified instruments.** Real-instrument verification records live in [docs/verified-instruments.md](docs/verified-instruments.md): point-in-time entries, with unlisted instruments under best-effort standards conformance.

**Support.** GitHub issues, best-effort, no SLA. Only the latest release is supported — fixes ship as new releases, no backports. For vulnerabilities see [SECURITY.md](SECURITY.md).

## Documentation

- [PRD](docs/PRD.md) — full product requirements
- [Architecture Decision Records](docs/adr/) — every Accepted decision behind the implementation.
- [Domain glossary](docs/domain-glossary.md) — the ubiquitous-language catalog
- [Standards conformance](docs/conformance.md) — what ivi-cli follows in VISA, VXI-11 and HiSLIP, where it deviates, and what it defines where they are silent
- [Guides](docs/guides/) — task-oriented how-tos, starting with [Mock a VISA instrument](docs/guides/mock-a-visa-instrument.md); [Is this device simulated or real?](docs/guides/simulated-or-real.md) says which commands reach an instrument
- [Samples](docs/samples/) — ready-made **mock instruments** for testing without hardware: drop-in scenarios + setup scripts (e.g. the [PSU mock](docs/samples/psu/))
- [Contributing](docs/CONTRIBUTING.md) — local dev loop, branching, hooks

## Building from source

```sh
dotnet tool restore
dotnet restore --locked-mode
dotnet build
dotnet test --filter "Category!=Integration"
```

A local CSharpier formatter check on commit installs on first contributor run via `dotnet husky install`. Build and tests run in CI, not on push.

## License

Licensed under either of

- MIT license ([LICENSE-MIT](LICENSE-MIT) or <http://opensource.org/licenses/MIT>)
- Apache License, Version 2.0 ([LICENSE-APACHE](LICENSE-APACHE) or <http://www.apache.org/licenses/LICENSE-2.0>)

at your option.

Unless you explicitly state otherwise, any contribution intentionally submitted for inclusion in this project by you, as defined in the Apache-2.0 license, shall be dual licensed as above, without any additional terms or conditions.
