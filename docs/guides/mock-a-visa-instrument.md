# Mock a VISA instrument

You are building an app that drives a VISA instrument (over HiSLIP, VXI-11,
or a raw SCPI socket) and want to test it without the real hardware on the
bench. This guide stands up a **mock instrument** that answers your app's
SCPI, so your test suite talks to `ivicli` instead of a physical device.

The flow is always three steps:

1. **Author** a *scenario* — the SCPI request/response map for your instrument.
2. **Serve** it over a gateway (HiSLIP `4880`, raw SOCKET `5025`, or a
   USB/IP export the host attaches as a USB instrument).
3. **Point your app** at the gateway's VISA resource string.

If you just want *a* mock to smoke-test against, jump to
[Run a ready-made mock](#run-a-ready-made-mock). To model *your* instrument,
start at [Author a scenario](#author-a-scenario). If the split between
`ivicli mock` and `ivicli server` is unclear, read
[How mock and server fit together](#how-mock-and-server-fit-together) first.

---

## How mock and server fit together

Three nouns carry the whole design, and each has its own command group.

A **device** is an alias for a VISA resource; `ivicli visa add psu1
'TCPIP0::192.168.0.10::inst0::INSTR'` registers one. Every operation in
`ivicli` targets a device, never a resource string directly.

A **scenario** is behaviour: scenes, rules, and the `*IDN?` string. `ivicli
mock` authors scenarios and *activates* one against a device (`mock scenario
activate my-dmm --for dut`). Activation is a binding, device → scenario, and
it changes how that device is reached: while a device has an active scenario,
`ivicli` answers its SCPI from the in-process mock instead of opening its
resource. `mock scenario deactivate --for dut` clears the binding, and the
next connection to the device opens its resource again.

When the scenario a device is bound to is missing or damaged, `ivicli` does
not open the resource either: commands for the device fail, and the error
names the scenario and the `deactivate` that clears the binding. The same
holds when `session.json`, beside `config.toml`, cannot be read, because it
records the bindings; `session.simulated.txt` beside it then tells which
devices have one, and without that file every device connects. Devices without a scenario are not affected. HiSLIP
devices and devices a plugin takes are the exception: `ivicli` always opens
them, since a scenario never answers for them on the client side. `mock scenario remove` refuses a
scenario a device is bound to.

The device `mock serve` registers has the resource `MOCK::INSTR`, which has
no transport: while no scenario is bound to it, opening it fails, so a mock
served that way never reaches an instrument. `visa add` refuses `MOCK::INSTR`.
A mock composed by hand with `visa add` keeps the resource it was given, and
that resource is dialled once its binding is gone.

A **server** is a listener (HiSLIP, raw SOCKET, VXI-11, or USB/IP), and
its **routes** map a public endpoint (a HiSLIP sub-address, a port, a USB
bus id) to a device. `ivicli server` manages servers and routes; a server
does not know whether the device behind a route is a scenario or a bench
instrument. Exposing a real instrument to a remote client and serving a mock
to your test suite are the same three commands with a different device
behind the route.

```mermaid
flowchart LR
    client["your app<br/>(VISA / socket / USB host)"] -->|"endpoint"| server["ivicli server<br/>route: endpoint → device"]
    server --> device["device alias"]
    device -->|"active scenario"| mock["in-process mock<br/>(scenes + rules)"]
    device -->|"no scenario"| real["the device's VISA resource<br/>(MOCK::INSTR: the open fails)"]
```

For one scenario at one address, `mock serve` does it all: it registers the
device, binds the scenario to it, adds a server with one route to the
device, and starts the server. Composed by hand, `visa add` names the
device, `mock scenario activate --for` decides that the device is answered
by a scenario, and `server add` / `server route add` / `server start` decide
how clients reach it. That is the path for what `mock serve` does not do, such as several
devices behind one listener.

One server per process, and the mock lives in the process. `server start`
runs a single server; its routes may point at as many devices as you like,
and each device keeps its own scene, quirk state, and service requests. Two
servers started separately are two processes and therefore two mocks: they
read the same scenario files and the same activation, but a scene change or
a service request on one is invisible to the other. Route every endpoint
that must see one instrument's state through the same server.

---

## Run a ready-made mock

The published container serves a built-in scenario (`*IDN?` / `*RST` /
`*OPC?` / `SYST:ERR?`) with no install and no config:

```sh
docker run --rm -p 4880:4880 -p 5025:5025 \
    ghcr.io/shortarrow/ivi-cli-mock:latest
```

Your app connects to `TCPIP::localhost::hislip0::INSTR` (HiSLIP) or
`TCPIP::localhost::5025::SOCKET` (raw socket). That is enough to prove your
transport wiring; to model your instrument's actual behaviour, author a
scenario.

To choose an answer yourself, follow [Try it now](../../README.md#try-it-now--no-hardware).

---

## Author a scenario

A scenario has an identity (`*IDN?` string), one or more **scenes** (states),
and **rules** that map an incoming SCPI line to a response. Rules can flip the
active scene, which is how you model stateful instruments (output on/off,
range changes, …).

You can author it two ways — from the CLI, or by hand-writing a TOML file.

### From the CLI

```sh
# 1. Create the scenario with its identity and initial scene.
ivicli mock scenario create my-dmm --idn 'ACME,DMM-1000,SN42,2.1' --initial idle
#    Add --unmatched fail to fail requests no rule matches (see below).

# 2. Add rules to a scene. Queries respond; writes acknowledge.
ivicli mock rule add my-dmm --in idle --match '*IDN?'     --respond 'ACME,DMM-1000,SN42,2.1'
ivicli mock rule add my-dmm --in idle --match '*RST'      --ack
ivicli mock rule add my-dmm --in idle --match 'MEAS:VOLT?' --respond '3.271'
ivicli mock rule add my-dmm --in idle --match 'SYST:ERR?' --respond '0,"No error"'

```

Activating the scenario, that is, binding it to a device, is part of serving
it, below.

Add a second scene and a transition to model state:

```sh
ivicli mock scene add my-dmm measuring
ivicli mock rule add my-dmm --in idle      --match 'INIT'  --ack --transition-to measuring
ivicli mock rule add my-dmm --in measuring --match 'FETC?' --respond '3.271'
ivicli mock rule add my-dmm --in measuring --match 'ABOR'  --ack --transition-to idle
```

### By hand-writing TOML

The same scenario is a plain TOML file. Drop it in the scenarios directory
(see [Where scenarios live](#where-scenarios-live)) as `my-dmm.toml`, and
it is the scenario `my-dmm`. (`mock scenario import` is for NDJSON
captures, not TOML files.)

```toml
idn = "ACME,DMM-1000,SN42,2.1"
initial_scene = "idle"

[[scenes]]
name = "idle"

[[scenes.rules]]
match = "*IDN?"
respond = "ACME,DMM-1000,SN42,2.1"

[[scenes.rules]]
match = "INIT"
ack = true
transition_to = "measuring"

[[scenes]]
name = "measuring"

[[scenes.rules]]
match = "FETC?"
respond = "3.271"
```

### Rule vocabulary

| Field (TOML / CLI flag) | Meaning |
| --- | --- |
| `match` / `--match` | The SCPI line this rule answers. A leading `:` and the case of everything outside quoted strings and block data are ignored, as an instrument ignores them: `MEAS:VOLT?` answers `meas:volt?` and `:MEAS:VOLT?`. Short and long forms are different lines: `MEASure:VOLTage?` needs its own rule. |
| `respond` / `--respond` | The response text to return (for a query). |
| `ack` / `--ack` | Accept a write with no response body. |
| `fail` / `--fail` (+ `fail_detail` / `--fail-detail`) | Return a SCPI error instead of a normal response. |
| `transition_to` / `--transition-to` | Switch the active scene after this rule fires. |
| `srq` / `--srq` | Status byte (0..255) to raise a service request with after the rule fires; reported verbatim. |

An instrument that answers `*OPC` with a service request is the usual
reason to reach for `srq`:

```toml
[[scenes.rules]]
match = "*ESE 1"
ack = true

[[scenes.rules]]
match = "*SRE 32"
ack = true

[[scenes.rules]]
match = "*OPC"
ack = true
srq = 0x60   # RQS | ESB — the SRQ a real instrument raises when the operation completes
```

The mock keeps no status registers, so `srq` is the whole model: the rule
that stands for the completing operation carries the status byte a real
instrument would report. Put 0x40 in it if you want the RQS bit a serial
poll expects.

> **Limitations.** A rule matches a request as a whole and captures no
> parameters: after `VOLT 7.5`, `VOLT?` still returns the rule's canned
> value. A request that joins commands with `;`, such as
> `VOLT 1;MEAS:VOLT?`, matches only a rule whose `match` is that whole
> string, spaces included; it is not split into its commands. Rules
> belong to one scene, so a response every scene gives, such as
> `SYST:ERR?`, is written in each of them. `*IDN?` is the exception: the
> scenario's top-level `idn` answers it in a scene with no `*IDN?` rule.
> With no `idn` either, it answers `FAKE,FAKE,0,1.0`, or fails under
> `unmatched = "fail"`.

### Requests no rule matches

By default the mock answers a query that no rule in the current scene
matches with the query's own text, and accepts such a write. That keeps an
exploratory session going, but it also lets a test of your app pass on a
request the scenario never declared. To make those requests fail, put
`unmatched = "fail"` at the top of the TOML file, or create the scenario
with `--unmatched fail`:

```toml
idn = "ACME,DMM-1000,SN42,2.1"
unmatched = "fail"
```

Under `fail`, `*IDN?` without a rule is answered by `idn` only, and fails
when the scenario has none. How the failure reaches your app depends on the
path:

| Path | Unmatched query | Unmatched write |
| --- | --- | --- |
| `visa query`, `visa write` | exits non-zero; the log names the request and the scene | the same |
| SOCKET gateway | the connection closes; the server log names the request and the scene | the same |
| HiSLIP gateway | the client gets a fatal error and the connection closes; the server log names the request and the scene | the same |
| VXI-11 gateway | the client gets I/O error 17; the server log names the request and the scene | the same |
| USB/IP gateway | no response, so the host's read times out; the server log names the request and the scene | logged only |

### Quirk profiles

Real instruments misbehave, and code that talks to them has to survive it.
A scenario can ask the mock to reproduce a specific firmware fault through
an optional `[quirks]` table:

```toml
[quirks]
srq_notify_wedge_after = 1
```

`srq_notify_wedge_after` counts service requests delivered to the SRQ
stream. Past that count the mock keeps recording the status byte — a
serial poll still shows the request standing — but no notification is
ever sent again, so a gateway forwarding SRQs to a remote client goes
quiet. This is a Kikusui PWR401L on the bench: after certain session
histories its USB488 notification machinery wedged, and nothing short of
a power cycle brought it back (recorded on PR
[#114](https://github.com/ShortArrow/ivi-cli/pull/114)). The mock's power
cycle is a restart of the process serving it: behind a gateway the device
stays open across client connections, so a client that disconnects and
reconnects — or detaches and re-attaches a USB export — finds the wedge
where it left it, as it would on the instrument. `0` wedges the stream
before the first notification.

Quirks are hand-written TOML only — there is no CLI flag for them. Add the
table to the scenario's file in the scenarios directory (see
[Where scenarios live](#where-scenarios-live)), for example `wedged.toml`,
and serve the scenario `wedged`.

---

## Serve it

### Option A — the mock container

Mount your scenarios directory and pick the scenario by name:

```sh
docker run --rm \
  -v "$PWD:/etc/ivi-cli/scenarios" \
  -e IVICLI_SCENARIO=my-dmm \
  -p 4880:4880 -p 5025:5025 \
  ghcr.io/shortarrow/ivi-cli-mock:latest
```

It answers at the resources in [Run a ready-made mock](#run-a-ready-made-mock).

### Option B — `mock serve`

One command serves the scenario and runs in the foreground until Ctrl+C:

```sh
ivicli mock serve my-dmm --type hislip --alias dut
# dut serves the scenario my-dmm.
# connect: TCPIP::127.0.0.1::hislip0,4880::INSTR
```

`--type` is `socket`, `hislip`, `vxi11` or `usbip`. `--port` defaults to
5025, 4880, 1024 and 3240 in that order, and `--bind` to `127.0.0.1`. The
device and the server both take the name `--alias`; without it the name is
`mock-<type>-<port>`, such as `mock-hislip-4880`. The sections after
Option D use `dut`, the name in the example.

The second line is the resource a client connects to:

| `--type` | Client connects to |
| --- | --- |
| `socket` | `TCPIP::127.0.0.1::5025::SOCKET` |
| `hislip` | `TCPIP::127.0.0.1::hislip0,4880::INSTR`, or `TCPIP::127.0.0.1::hislip0::INSTR` at the default port |
| `vxi11` | `TCPIP::127.0.0.1::inst0,1024::INSTR` |
| `usbip` | the attach step in [Option C](#option-c--as-a-usb-device) |

Running the same command again after Ctrl+C reuses the entries it
registered. A name that is already taken by something else, such as a
device with a real address or a server on another port, is refused with
what differs, and nothing is changed. So is a name whose server is still
running.

To remove what it registered, stop the server and run `mock unserve`:

```sh
ivicli mock unserve dut
# removed the mock device and server dut.
```

It removes the device, its binding, the server and its route, and keeps the
scenario. It removes nothing if the device has a real address, another
server routes to it, the server has routes `mock serve` did not add, or the
server is running.

### Option C — as a USB device

A `usbip` server exports the device over the USB/IP protocol, and a USB/IP
client on the host attaches it as if it were plugged in: the operating
system enumerates it, the class driver binds, and NI-VISA lists it like any
USB instrument.

```sh
ivicli mock serve my-dmm --type usbip --alias dut
```

The server listens on 3240 and exports the device at bus id `1-1` with the
USBTMC profile; `--profile cdc-acm` exports it as a USB serial port instead.
The client is USB/IP tooling on the host; ivicli installs no driver.

| Host | Client | Attach |
| --- | --- | --- |
| Windows 11 | [usbip-win2](https://github.com/vadimgrn/usbip-win2), a release whose drivers are WHLK-certified | `usbip.exe attach -r 127.0.0.1 -b 1-1` |
| Linux | in-kernel `vhci-hcd` + `usbip` from `linux-tools` | `sudo usbip attach -r <host> -b 1-1` |

`usbip list -r <host>` shows the exports before you attach; `usbip detach -p
<port>` unplugs. A non-default server port goes to the client as `-t <port>`
(usbip-win2 takes it before the subcommand).

The server takes at most 16 MiB in one OUT transfer, in one USBTMC message
and in one CDC-ACM line; the host is not told this beforehand. A larger
transfer ends that attach. A larger message or line is dropped and the
endpoint stalls, and the attach stays. Bytes of the dropped message or line
that arrive in later transfers start a new one.

What the host then sees depends on the route's profile:

| Profile | Enumerates as | Reach it with |
| --- | --- | --- |
| `usbtmc` (default) | USB Test & Measurement device, VID `0x1209` PID `0x0001`, serial = the device alias | `USB0::0x1209::0x0001::dut::INSTR` in NI-VISA and `ivicli visa scan` |
| `cdc-acm` | USB serial device, VID `0x1209` PID `0x0002` | a COM port on Windows, `/dev/ttyACM*` on Linux; 115200 8-N-1, one SCPI line per newline |

Use the USBTMC profile when the code under test goes through a vendor VISA
stack and you want that stack in the loop: its resource enumeration, its USB
class driver, its I/O trace tools. Use the CDC-ACM profile for tools
that only speak COM ports.

### Option D — compose it yourself

`mock serve` gives a server one route to one device. Several devices behind
one listener, a mock beside a real instrument, or one device under both USB
profiles take the commands `mock serve` is made of:

```sh
ivicli visa add dmm 'TCPIP0::192.0.2.1::INSTR'      # see below for the resource
ivicli mock scenario activate my-dmm --for dmm       # dmm now answers from the scenario
ivicli server add dmm-srv --type hislip --port 4880 # or --type socket --port 5025
ivicli server route add dmm-srv hislip0 dmm         # SOCKET: route the port itself
ivicli server start dmm-srv
```

`activate` needs a device: pass `--for`, or select one once with `ivicli visa
use dmm` and omit it afterwards.

The device needs a resource, since `visa add` refuses `MOCK::INSTR`. It is
not opened while the scenario is bound, and is dialled once the binding is
gone, so give it an address where nothing answers. `192.0.2.1` is reserved
for documentation (RFC 5737), so no instrument is assigned it.

The same device can sit behind two USB/IP routes, one per profile:

```sh
ivicli server add usb-srv --type usbip               # listens on 3240
ivicli server route add usb-srv 1-1 dmm              # USBTMC (default profile)
ivicli server route add usb-srv 1-2 dmm --profile cdc-acm   # the same device as a serial port
ivicli server start usb-srv
```

A device is attached through one route at a time; the client refuses a
second attach while the first is up. Detach, then attach the other profile.

### Swap behaviour on a running mock

You can `activate` a different scenario against a gateway that is already
serving — no restart, no reconnect. The change is picked up on the client's
next query:

```sh
ivicli mock scenario activate my-dmm-faulted --for dut   # while the app stays connected
```

The next SCPI operation on the open connection sees the new scenario. An
unchanged binding keeps its in-flight scene, so re-running `activate` with the
same scenario does not reset a state machine the client already advanced. This
works identically over HiSLIP, raw SOCKET, VXI-11, and a USB/IP export.

For the same reason, a running server does not see edits to the scenario it
already serves: a rule added to it, or `unmatched = "fail"` written into its
file, takes effect when the server restarts.

---

## Point your app at it

- **`ivicli` or any SCPI client** — use the resource string above:

  ```sh
  ivicli visa add tester 'TCPIP::localhost::hislip0::INSTR'
  ivicli visa query tester '*IDN?'   # → ACME,DMM-1000,SN42,2.1
  ```

- **Apps that go through NI-VISA / Keysight VISA** (they resolve resources
  through the vendor runtime, not ivicli) — register the mock as a static
  TCP/IP resource in **NI MAX** (or Keysight Connection Expert): add a
  *Network Instrument* / *Manual TCP/IP* entry pointing at `localhost` with
  the HiSLIP sub-address `hislip0` or the raw-socket port `5025`. The
  [PSU sample](../samples/psu/) `setup.ps1` prints the exact NI MAX steps at
  the end of its run.

---

## Verify what your app sent

When your app drives the mock through its own VISA stack, the test never sends
raw SCPI itself — so how do you assert the app wrote `:VOLT 24.000` and not, say,
`:VOLT 24` or nothing at all? Start the gateway with traffic capture on, then
read back the writes out of band:

```sh
# Start the mock with capture enabled. Use a FRESH path per test run so a
# previous run's writes don't leak in (see isolation note below).
IVICLI_CAPTURE=run-$RANDOM.ndjson ivicli mock serve my-dmm --type hislip --alias dut

# ... your app connects and writes :VOLT 24.000 ...

# Last :VOLT write the device received (substring filter):
ivicli mock received dut --match ':VOLT' --capture run-*.ndjson
# → :VOLT 24.000        (exit 0; exit 1 if nothing matched)

# Assert the exact command arrived — ':VOLT' as a substring would also match
# ':VOLT:PROT 30', so use --exact when you mean the whole line:
ivicli mock received dut --exact ':VOLT 24.000' --capture run-*.ndjson

# How many times did the app set the voltage? (--count exits 0 even at 0)
ivicli mock received dut --match ':VOLT' --capture run-*.ndjson --count
# → 1

# Machine-readable — always a JSON array (single element by default, [] if none):
ivicli mock received dut --match ':CURR' --capture run-*.ndjson --json
# → [{"device":"dut","scpi":":CURR 3.300","timestamp":"..."}]
```

`--match` filters by substring and `--exact` by full string (mutually
exclusive); the default reports the most recent matching write (add `--all` to
list every match, oldest first, or `--count` for just the number). Absent
`--count`, a non-zero exit when nothing matched lets a test assert a write did
*not* arrive. The capture is the shared audit log; the reader opens it with
shared access, so you can query it while the gateway is still serving.

**Isolation.** The capture *appends* across runs, so `--all` and the default
"last" can surface writes from an earlier run. Give each test run its own
`IVICLI_CAPTURE` file (or truncate it before the run) — there is deliberately no
time filter.

---

## Record instead of author

If you have the real instrument available once, capture a session and replay
it — no rules to write by hand:

- **Capture → import.** Run any workflow with `IVICLI_CAPTURE=<file>` against
  the real device, then `ivicli mock scenario import <file>` turns the
  captured traffic into a scenario.
- **Record a script.** `ivicli mock scenario record <name> --from-script
  <script>` captures the SCPI of a script run directly into a scenario.

Replay it deterministically anywhere with `IVICLI_REPLAY=<name>`.

---

## Where scenarios live

The CLI looks for scenarios under the platform config directory (a sibling of
`config.toml`):

| OS | Default path |
| --- | --- |
| Linux | `$XDG_CONFIG_HOME/ivi-cli/scenarios/` (default `~/.config/ivi-cli/scenarios/`) |
| macOS | `~/.config/ivi-cli/scenarios/` |
| Windows | `%LOCALAPPDATA%\ivi-cli\scenarios\` |
| Container | `/etc/ivi-cli/scenarios/` |

Override the root with `IVICLI_CONFIG=<path>`.

---

## Next steps

- **[PSU sample](../samples/psu/)** — a complete, runnable two-state FSM
  (output on/off) with `setup.sh` / `setup.ps1` and the NI MAX steps.
