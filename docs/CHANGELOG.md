# Changelog

All notable changes to ivi-cli are documented here. Format roughly follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/); versioning follows
[Semantic Versioning 2.0.0](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- **BREAKING: a device whose simulation cannot be read is no longer connected
  to its instrument.** Until now `ivicli` printed at most a warning and sent
  the command to the real address. Commands for a simulated device now fail
  with exit code 4 when its scenario is missing or damaged, when
  `session.json` is damaged or empty, or when `IVICLI_SCENARIO` names no
  usable scenario for it; `visa status` shows it offline. Devices that are not
  simulated are not affected. The names of the simulated devices are kept in
  `session.simulated.txt` for this; until the session is first saved by this
  version, a damaged `session.json` still lets every device connect. HiSLIP
  devices and devices a plugin takes connect as before, because a scenario
  never answers for them on the client side. The error says what to repair;
  `ivicli mock scenario deactivate --for <device>` clears a binding, so that
  the instrument is used again.
- **BREAKING: `mock scenario remove` refuses a scenario a device is bound
  to.** It lists the devices and the command that frees each one. A script
  that removes a scenario to recreate it must deactivate it first.

### Fixed

- **The failure `visa status` shows is complete.** It printed placeholders
  such as `{Elapsed}` instead of the values.

## [0.6.0] — 2027-01-01

This release closes three weaknesses in the Management API's tokens; read
the upgrade steps under Security first.

### Security

- **Revoked API tokens remain revoked during concurrent requests.** Earlier
  versions could let a revoked token work again, lose other tokens, or leave
  the token file empty or missing. An empty or missing token file makes the
  next `api start` on loopback accept requests without a token. A revived or
  lost token does not.

  Upgrade steps are:

  1. Stop every listener of an earlier version. `api stop` stops at most one
     listener and can say "not running" while another still runs. Check for
     remaining `ivicli` processes and end their listeners by hand.
  2. Do not run `api token` commands of an earlier version beside the new
     one.
  3. If `api-tokens.toml` is missing and `api-tokens.toml.tmp` exists beside
     it, rename the `.tmp` file to `api-tokens.toml`. An earlier version
     killed at the wrong moment leaves the tokens there.
  4. Run `api token list`.
  5. Revoke again what should be gone.
  6. Create the tokens that are missing.
  7. If `api token list` shows no tokens, create one, unless requests without
     a token are wanted.
  8. Run `api start`.

  If `api token list` fails, correct the key or line that the error names and
  run it again. Only if that is not possible, move `api-tokens.toml` out of
  the auth directory and create the tokens again.

- A token that an earlier version brought back remains valid after the
  upgrade. It is an ordinary entry in the token file. Revoke it again
  with the new version, as described in step 5 above.

- `api token revoke <id>` removes every token with that id. Two tokens can
  share an id because it uses the first six hex digits of the hash. When
  tokens share an id, the command prints the label of the first token only.

- **Empty or blank `--scope` or `--expires` values now create no token.**
  Before, `--scope` without a value made an unrestricted token, and an empty
  or blank `--expires` made a token that never expired. An unset shell
  variable often causes an empty value.

  `--scope` now accepts only `read:devices`, `read:servers`,
  `read:scenarios`, and `write:scpi`. Before, `--scope` accepted any word
  that followed it. A misspelt option such as `--expire 1d` after `--scope`
  could become a scope name, and the token never expired. `--expires` values
  such as `1.5` or `12:30` were read as dates and now fail.

  In `api token list`, check older tokens for `(unrestricted)`, `(never)`,
  dates you did not mean, and words under SCOPES that are not scope names.
  The table cuts a long list of scopes; `--json` shows all of it. Replace any
  unintended tokens.

- **SCPI endpoints with trailing slashes now require the `write:scpi`
  scope.** Through 0.5.0, any token could write to or query an
  instrument through `POST /v1/devices/{name}/write/` and
  `POST /v1/devices/{name}/query/`, regardless of its scopes. The trailing
  slash skipped the scope check; paths without it returned 403. These paths
  now require `write:scpi` and return 403 without it.

- **The WebSocket now asks for the `write:scpi` scope.** Through 0.5.0,
  it asked for `read:devices` instead. A token without that scope got 403;
  a token with it, or without any scope restriction, got 500, so no message
  could be sent. A token without `write:scpi` now gets 403, while one with
  it still gets 500.

### Changed (breaking)

- **An unchanged mock scenario can behave differently.** A rule written
  `MEAS:VOLT?` now answers `meas:volt?`, and the built-in identity answers
  `*idn?` and `:*IDN?`; through 0.5.0, these were treated as unknown
  commands and echoed back. Two rules that differ only in case now match
  the same request, and the first one answers. A `fail` rule that matches
  a write or a query sent through HiSLIP now ends the connection after a
  FatalError. Before, a failed query sent the FatalError and left the
  connection open, and a failed write told the client nothing. Quoted
  strings and block data still match only as written, and short and long
  forms remain different commands. A test that relied on any of these
  requests going unanswered has to change.

### Added

- **`mock serve` makes a scenario reachable in one command.**
  `ivicli mock serve my-dmm --type socket` registers a device, a server and
  a route, binds the scenario to the device, prints how a client connects
  (`connect: TCPIP::127.0.0.1::5025::SOCKET`), and runs the server in the
  foreground as `server start` does. `--type` is `socket`, `hislip`,
  `vxi11` or `usbip`; `--port`, `--alias`, `--bind` and `--profile` are
  optional, and the device and server are named `mock-<type>-<port>`
  unless `--alias` names them. Running it again reuses those entries. It
  refuses a name that belongs to a device with an address, a device bound
  to another scenario, a server whose type, address, port or routes
  differ, and a server that is already running, and then changes nothing.

- **`mock unserve` removes what `mock serve` registered.**
  `ivicli mock unserve mock-socket-5025` removes the device with that
  name, its scenario binding, and the server with that name with its
  route, and keeps the scenario. It removes nothing, and names the entry
  at fault, when the device has an address, another server routes to it,
  the server holds other routes, or the server is running.

- **A mock's device has the resource `MOCK::INSTR`.** Such a device
  answers only from the scenario bound to it. With no binding, opening it
  fails with "no scenario is bound to mock device …" and nothing is
  dialled, so removing the binding never sends a request to an
  instrument. `visa add` and `visa scan --add` refuse the resource. A
  `config.toml` holding such a device cannot be read by an earlier
  `ivicli`.

- **`!values` checks a reading in a script.** `!values {temp:20..30},{rh:40..60}`
  checks the last query response element by element: a literal, `*` for any
  element, or a numeric predicate (`>`, `>=`, `<`, `<=`, or an inclusive
  range `lo..hi`), with `;` separating response units. The first slot that
  refuses the response stops the script, and the error names the slot, its
  value and the predicate, then prints the whole response. A response with
  more or fewer elements than the pattern fails.

- **A mock scenario can fail the requests it has no rule for.** With
  `unmatched = "fail"` in the scenario file, or
  `mock scenario create --unmatched fail`, a query or write that no rule
  in the current scene matches fails with an error naming the request and
  the scene, instead of being echoed back or accepted. A test of
  instrument-control code then cannot pass on a request the scenario never
  declared. Scenarios that omit the key behave as before.

### Changed

- **`ivicli` with no command prints help and exits 0.** It printed the help
  with "Required command was not provided." and exited 1. An unknown command
  still fails, and `--help` and `--version` are unchanged.

- **A running gateway follows a scenario binding from the next connection.**
  The SOCKET, HiSLIP, VXI-11 and USB/IP gateways read the session's bindings
  before they choose a connection's backend, as well as on each request. A
  `mock scenario activate` or `deactivate` run while a server is serving now
  takes effect on the next connection, where it took effect one connection
  later before.

- **`api start` refuses to start when the token file cannot be read.** It
  accepts only `[[token]]` tables with the keys `id`, `hash`, `label`,
  `createdAt`, `lastUsedAt`, `scopes`, and `expiresAt`, in the form that
  `api token` writes them, as described in ADR 0036, section 2. Any other
  file, such as one edited by hand with an unknown key, makes `api start`
  and the `api token` commands exit with code 4. A running listener answers
  401. Before, such entries were passed over, so a token could be read as
  absent, unrestricted, or never expiring.

- A lock file named `api-tokens.toml.lock` appears beside the token file and
  stays there.

- **Last-used time is recorded at most once a minute for each token and
  listener.**

### Fixed

- Token labels with U+FFFD or half of a UTF-16 surrogate pair now make
  `api token create` exit with code 4 and leave the file unchanged. Before,
  the command reported success and no command could read the file afterwards.
  Labels cut at 64 characters no longer split a UTF-16 surrogate pair.

- `api token create`, `list`, and `revoke` now print the reason when the
  token file cannot be read or written.

- **Human `visa scan` output now escapes and clips the scanned device's
  `*IDN?` identity.** The `*IDN?` reply, shown with `visa scan --verbose`,
  could print control characters as they were, allowing an unchosen device to write
  escape sequences or forged lines to the terminal. The detail text,
  which `ivicli` composes and which holds no text from a network peer, goes
  through the same escaping and clipping. Control and format characters, line
  and paragraph separators, and lone surrogates become `\uXXXX` or
  `\UXXXXXXXX`. Text longer than 200 UTF-16 code units is cut there and
  followed by `… (N chars)`; shorter text is not cut. `visa scan --json` is
  unchanged.
- **`visa query`, `visa read` and `visa write` append a backend reason that has
  anything left after trailing full stops and whitespace are removed to
  `error: transport failure during <op>.` when the backend reports a
  disconnected transport, including failures before connection such as
  `connect failed: ...`.** A failure the backend reports as a timeout
  (`TransportTimeout`) keeps the plain line. Trailing full stops and
  whitespace are removed before escaping. The reason is escaped and clipped;
  the clip length is the length after that removal. The stderr console log line
  is escaped and clipped the same way in both human-readable and JSON formats,
  and exceptions are not printed there. Console log output is no longer
  coloured. The console log line no longer carries a stack trace; it stays in
  the file log. `visa script`'s assert and values error lines escape and clip
  the response and the reason the same way. Gateway trace lines use the same
  escaping, including format characters. A script matching the exact old error
  line no longer matches when a reason is present.
- **Fixed oversized and fragmented RPC reply handling in the VXI-11 client backend.** Each RPC reply record is limited to 16 MiB plus 4 KiB, and each query or read answer is limited to 16 MiB across its device_read replies. Records split into several fragments are refused. Exceeding either limit or splitting a record into fragments fails an open, query, read, write, or trigger with a transport error and drops that session; during close, a refused reply stops the teardown, and the connection is still released.
- **The HiSLIP gateway escapes an unknown sub-address before showing it.**
  When no route matched the sub-address a client sent in `Initialize`,
  the gateway put it into its log and into the `FatalError` text as sent,
  so a line break in it started a forged line in a plain-text log. It now
  shows the sub-address with control characters escaped and clipped, as
  the SOCKET gateway already shows client input.
- **The USB/IP gateway ends an attach whose OUT transfer passes 16 MiB.**
  A `USBIP_CMD_SUBMIT` sized the gateway's buffer from the length the host
  announced, so a host that could reach the gateway (only local processes
  under the default loopback bind) could make it allocate up to 2 GiB per
  transfer and end every other session with it. A longer OUT transfer now
  ends that attach only, with a warning in the log. A USBTMC message or a
  CDC-ACM line that grows past 16 MiB over several transfers stalls the
  endpoint and is dropped.

- **The SOCKET gateway ends a connection whose line passes 16 MiB.** It
  read each SCPI line with no limit, so a client that could reach the
  gateway (only local processes under the default loopback bind) and sent
  bytes with no line end grew its memory without bound and ended every
  other session with it. A line longer than 16 Mi characters now ends that
  connection only, with a warning in the log. Lines are read a buffer at a
  time, so a long line is taken about as fast as before the limit.

- **The HiSLIP gateway holds a client to the maximum message size it
  advertises.** A message header's 64-bit length sized the gateway's
  buffer, and `Data` messages without a `DataEnd` were joined with no
  limit, so a client that could reach the gateway (only local processes
  under the default loopback bind) could make it allocate up to 2 GiB per
  message or grow without bound, and end every other session with it. A
  message, or a run of `Data` messages, longer than 16 MiB now gets a
  `FatalError` and ends that connection only.

- **The VXI-11 gateway refuses an oversized record before allocating it.**
  A client that could reach the gateway (only local processes under the
  default loopback bind) could send a 4-byte record marker announcing up
  to 2 GiB, and the gateway allocated that much before reading a byte of
  it, so a few such connections exhausted its memory and ended every
  session. A record longer than the 16 MiB the gateway advertises as
  `maxRecvSize`, plus 4 KiB for headers, now ends that connection only.

- **The Management API's WebSocket reads a fragmented message as one.**
  A message split across frames got the "fragmented frames are not
  supported" error, and then each of its remaining frames was read as a
  new request and answered with an error of its own, so the replies no
  longer matched the requests. The whole message is now skipped and gets
  one error.

- **The WebSocket answers a blank `scpi` with `missing_scpi`.** A `query`
  or `write` frame whose `scpi` was absent or whitespace got
  `protocol_error`; it now gets `missing_scpi`, as `POST …/query` and
  `POST …/write` do and as ADR 0035 says.

- **The SOCKET gateway's debug trace escapes what a client sends.** Control
  characters and the Unicode line separators in a request are written as
  `\uXXXX`, so a client cannot start a forged line or send terminal escape
  sequences to the console of `ivicli mock serve -v`.
- **`visa status --json` and `doctor --json` escape what they print.** An
  `*IDN?` answer, a failure message or a check's detail holding a newline or
  another control character made the JSON unreadable. Such characters are
  now written as JSON escapes such as `\n`, as `visa list --json` writes
  them.

- **A mock scenario with a newline in a string can be saved and loaded
  again.** A `respond` text, `fail_detail`, `match` or `idn` holding a
  newline or another control character was written as it was, and the next
  load rejected the file. These characters are now escaped, as `config.toml`
  escapes them.

- **`visa remove` clears the device's mock scenario binding.** The binding
  outlived the device, so a real instrument later registered under the same
  name was answered by the mock, with no sign that it had not been reached.
  A running server treats this as a `mock scenario deactivate`: it keeps the
  device until it restarts, so its clients can reach the device's real
  resource once the idle connection to the mock is dropped.

- **`visa script`, `visa lint` and `mock scenario record` say which
  script line they could not read and why.** A parse
  failure printed the error's template, `script line {Line}: {Reason}`,
  instead of the line number and the reason.

- **A script directive without its argument says what is missing.**
  `!values`, `!assert` or `!sleep` on its own, or with a tab after the
  keyword, was refused as an unknown directive. A tab now separates the
  keyword from its argument as a space does, a bare directive is refused
  with the argument it needs, and a bare `!echo` prints an empty line.

- **The HiSLIP gateway reports a failed write.** When the backend failed
  a write, a HiSLIP client was told nothing and the write looked
  successful; it now gets a FatalError, as for a failed query. The
  gateway closes the connection after every FatalError, including the one
  for a request that is not valid SCPI, since the client has to
  initialize again after it. The HiSLIP and VXI-11 gateways also
  log why a write or query failed, which only the SOCKET and USB/IP
  gateways did.

- **The Windows binaries no longer write a file to `%TEMP%` each time
  they start.** Every start, `--version` included, extracted
  `aspnetcorev2_inprocess.dll`, the module that hosts an app inside IIS,
  to `%TEMP%\.net\ivicli\`. ivicli serves its API from Kestrel and never
  loads it, so the release archives leave it out, and the release checks
  that a Windows start extracts nothing.

## [0.5.0] — 2026-10-22

### Changed (breaking)

- **A device's `timeout_ms` bounds every operation.** It bounded none:
  the VISA backend timed out after 5 seconds whatever it said, the VXI-11
  client sent a fixed 5-second `io_timeout`, and HiSLIP and SOCKET waited
  for a silent instrument until the command was cancelled. Now every
  write, query, read and trigger fails with a timeout once `timeout_ms`
  has passed, and the next operation reconnects so a late reply is never
  taken for a later answer. Opening a session gets at least 5 seconds, or
  `timeout_ms` if that is longer. **A measurement that takes longer than its
  device's `timeout_ms` now fails where it used to wait, with the
  configuration unchanged; `visa add` and `visa scan --add` write 3000 ms
  unless told otherwise. Raise `timeout_ms` for such devices.** The VXI-11 gateway reports
  an instrument's timeout as VXI-11 error 15. `docs/conformance.md` lists
  which of these rules come from VISA, VXI-11 and HiSLIP and which ivi-cli
  defines where they are silent.

### Added

- **Serial instruments, with or without a VISA runtime.** An
  `ASRL/dev/ttyUSB0::INSTR` or `ASRLCOM3::INSTR` device opens its port
  directly with `System.IO.Ports`, using the device's `[devices.serial]`
  settings and terminators. An `ASRL1::INSTR` device opens the port its
  board is registered for in the `[[asrl]]` table, or goes through a VISA
  runtime when the board is not registered; when neither can open it, the
  error shows the `visa asrl add` line that registers it (ADR 0055).
  Through VISA, the serial settings and terminators are set on the VISA
  session and DTR is asserted, as when the port is opened directly. A
  port another program holds is reported as in use, and so is a VISA
  resource another session holds or has locked. Under `IVICLI_MOCK_ONLY`
  a serial device answers from the mock, as every other device does.

- **`visa asrl add`, `list` and `remove` register serial board numbers.**
  `ivicli visa asrl add 1 /dev/ttyUSB0` records which port `ASRL1::INSTR`
  means on this machine. A board or a port can be registered once; a
  `/dev/serial/by-id/` link and the port it points at, or `COM3` and
  `com3`, count as one port. A port that is not plugged in is registered
  with a warning. `visa asrl list --json` emits the table as JSON.

- **`visa add` takes serial settings and terminators.** `--baud`,
  `--data-bits`, `--parity`, `--stop-bits` and `--flow-control` set up an
  ASRL device's line, and `--read-termination` and `--write-termination`
  take `lf`, `cr` or `crlf`. A terminator on a HiSLIP, VXI-11, USBTMC or
  GPIB device, whose transport ends messages itself, is saved with a
  warning, and loading `config.toml` warns about it again.

- **`visa list`, the API and `visa scan` show serial devices.** `visa list`
  adds a serial device's line, such as `9600 8-N-1`, and the terminators a
  device sets. `visa list --json` adds them as `serial`,
  `read_termination` and `write_termination`, with the names and values of
  `config.toml`, and `GET /v1/devices` as `serial`, `readTermination` and
  `writeTermination`, in the API's camelCase. `visa scan` lists the machine's serial ports that the Serial backend can open, with the board that names each,
  or the `visa asrl add` line that would register it, and `visa scan --add`
  registers them by port name.

- **Debian packages for amd64 and arm64 ship with each stable release.**
  `ivicli_<version>-1_<arch>.deb` carries the self-contained build, so it
  needs no .NET runtime, and installs `/usr/bin/ivicli`. Each one is
  installed with `apt` in Debian 12 and Ubuntu 24.04 containers before
  the release is published. `apt install ivicli` installs it from the APT
  repository at `pkg.shortarrow.jp` once the repository has published the
  release; the install guide shows how to add the repository. A package
  depends on the repository's `shortarrow-archive-keyring`, so it does not
  install from the file alone. Pre-releases carry none.

### Fixed

- **`visa scan` says when a local address is a duplicate.** On Windows, an
  address another host on the network also uses could not be probed, and
  the VXI-11 broadcast showed it only as a socket error with a stack trace
  under `--verbose`. The broadcast and the `--port` sweep now skip such an
  address and warn that another host uses it.

- **`visa list --json` and `visa scan --json` escape what they print.** A
  resource, an `*IDN?` answer or a note with a backslash, a quote or a
  control character made the JSON unreadable.

- **Management API errors carry their text.** The `message` of a
  `backend_failure` response, and of the WebSocket error event, had its
  values left as placeholders, such as `transport disconnected: {Reason}`;
  it now reads `transport disconnected: peer closed`. A store failure or an
  internal error now gives a fixed message, without the store's reason.

- **A command that reads `config.toml` while another saves it sees the
  whole file.** Saving deleted the file before moving the new one into
  place, so a read in between found no file and went on with an empty
  configuration, or failed. The new file now replaces the old one in one
  step, and a read lets it do so.

- **Saving `config.toml` keeps Windows paths readable.** ivicli wrote
  strings back without escaping them, so a backslash in a TLS
  certificate path or the audit log path, or a quote in a telemetry
  service name, left a file that the next command could not read. Every
  string is now written as an escaped TOML string.

- **The VXI-11 gateway honours the client's `io_timeout`.** It
  bounded each call by the routed device's `timeout_ms` instead, so a
  client that allowed longer got error 15 early, and one that allowed
  less waited longer than it asked. Each `device_write` and
  `device_trigger` now gets the client's `io_timeout`, held to one hour;
  an `io_timeout` of 0 keeps the device's `timeout_ms`. Behind the Local
  (VISA) backend, only the device's `timeout_ms` still applies.

- **The VXI-11 client sends `device_trigger`'s timeouts in the right
  fields.** It swapped them, so an instrument read the device timeout as
  `lock_timeout` and an `io_timeout` of 0, and could fail a trigger that
  needed any time at once. `io_timeout` now carries `timeout_ms`, as it
  already did for `device_write` and `device_read`.

- **ivicli starts on a Linux machine without ICU.** The self-contained
  Linux binaries aborted at start-up, before printing anything, with
  `Couldn't find a valid ICU package installed on the system`: slim
  container images and minimal servers ship no ICU. ivicli now runs with
  the invariant culture and no longer loads ICU. Two things change with
  it. Parse errors and help headings, which came from System.CommandLine
  in the user's language, now print in English like the rest of
  ivicli. And `server log`, when a day's log had rolled over on size,
  picked the oldest of that day's files; it now picks the newest.

## [0.4.0] — 2026-09-25

### Changed (breaking)

- **A script line without `!` goes to the instrument as written.** Only
  `!sleep`, `!assert`, `!echo` and `!#` comments are read by ivi-cli; the
  unprefixed `sleep`, `assert` and `echo`, and `#` comments, are sent as
  SCPI. A `#` inside a SCPI line now reaches the instrument, so block data
  and `#H`/`#Q`/`#B` numbers survive, and a command spelled like a
  directive (`ECHO ON`) can be sent. 0.3.2 warns on every line this
  changes; `visa lint` on 0.3.2 lists them.
- **A gateway or script no longer treats a `?` that ends a parameter as a
  query.** They read a request as a query only when a header ends in `?`,
  so `VOLT MAX?` sent through a gateway, or written on a script line, is
  now a write: the gateway returns nothing, and a scenario rule matching
  it must `ack` rather than `respond`. `VOLT MAX?` is not valid SCPI; the
  query of that setting is `VOLT? MAX`. `visa query`, `visa monitor` and
  the API still send it as a query, because the caller asked for one.

### Added

- **`-v` shows what a SOCKET gateway received and answered.** At Debug the
  gateway logs each request line, and for a query the response and how
  long the backend took to give it. It also logs when a session has to
  wait for a device another session holds, and how long the wait lasted:
  a SOCKET connection keeps its device leased until it disconnects, so a
  second client on the same gateway waits for the first to leave, up to
  the device's `timeout_ms`. Text longer than 200 characters is cut, with
  its full length noted.

### Changed

- **Pull requests now run the test suite on Windows as well as Linux.** It
  ran on Linux for every PR and on every platform only at release time, so
  a platform-specific failure surfaced as a dead release rather than as a
  red PR — which is exactly how v0.3.0 went, with a TLS test racing a file
  lock on win-arm64 and the tag needing a fix and a re-push. The Windows
  ACL assertion on the session file also gets its first CI coverage; it
  could never run on the Linux job. Formatting, analyzers and coverage
  stay on the Linux job, being properties of the code rather than of the
  operating system.
- **The release archives carry what you run, and nothing else.** They held
  thirty-two files: the binary, two licences, the third-party notices, and
  then fourteen `.pdb` and fourteen XML doc files. Symbols now travel
  embedded in the assemblies instead of as sidecars, and the XML docs are
  left out of the archives — they describe an API surface to a compiler,
  and the NuGet package is where someone consuming the types would look for
  them. A self-contained archive is four files. Embedding costs about
  0.4 MB on the binary and removes about 0.7 MB of sidecars, so the
  download is slightly smaller, and a stack trace from a downloaded build
  keeps its line numbers instead of losing them the moment the `.pdb` beside
  it goes missing.

### Removed

- **The nested `mock scenario scene ...` and `mock scenario rule ...`
  spellings.** They were hidden aliases of `mock scene ...` and
  `mock rule ...` since 0.3.0; use the flat spellings.

### Fixed

- **A process no longer ends some time after a local VISA call on a
  machine without a VISA runtime.** `Ivi.Visa` ships with ivi-cli, but
  its native conflict manager comes only with a VISA runtime. Without
  one, a failed `visa scan` or open of a local resource left behind an
  object whose finalizer threw `DllNotFoundException` for
  `visaConfMgr`, and the process ended whenever the garbage collector
  reached it: a short command rarely lived that long, but `api start`
  and `server start` could. The local backend now reports that no VISA
  runtime is installed without calling `Ivi.Visa`.
- **`-v`, `-vv`, `-q`, `--log-format` and `--log-file` are accepted.** The
  README documents them and the logger read them, but the command-line
  parser did not know them, so any command given one exited with
  `Unrecognized command or argument`.
- **A query with parameters or trailing whitespace gets its response.**
  Every gateway, `visa query` and the script runner treated a request as
  a query when the last character of the line was `?`. IEEE 488.2 defines
  a query by its header, so `MEAS:VOLT? (@1)`, `MEAS:VOLT? CH1` and
  `*IDN? ` went to the instrument as writes. Through a gateway the client
  waited for its timeout and nothing was logged; `visa query` refused
  them. A request is now a query when the header of any unit ends in `?`,
  where `;` separates units and a newline separates messages, and neither
  counts inside a quoted string or block data. A gateway strips the
  whitespace before the terminator. `visa query` sends the text as given,
  so against the mock `*IDN? ` is accepted but matches no rule.
- **The HiSLIP, VXI-11 and USB/IP gateways no longer cut bytes off the end
  of block data.** Stripping the terminator also stripped a trailing CR or
  LF byte that belonged to a `#<n><length>` block. These gateways now trim
  only after the block's declared length, and remove whitespace before the
  terminator elsewhere. The SOCKET gateway frames requests by line, so a
  block holding CR or LF still cannot cross it.
- **A client that resets its connection is logged as a disconnect, not as
  an error.** A killed client, or one that gives up on a slow query and
  reconnects, ends its TCP connection with a reset rather than a close.
  The SOCKET, HiSLIP and VXI-11 gateways logged that as `connection
  terminated with unexpected error` with a sixty-line stack trace, and
  SOCKET never logged `client disconnected`. Each now logs one line,
  `client aborted the connection (ConnectionReset)`; SOCKET follows it
  with the usual `client disconnected`. An alert on the gateway's ERR lines
  no longer fires for a client reset; every other unexpected failure of a
  connection still logs at ERR with its stack trace.
- **An empty message no longer ends a HiSLIP session or fails a VXI-11
  write.** A message holding only a terminator, or only whitespace and a
  terminator, is an empty program message, which an instrument accepts
  and ignores. HiSLIP answered it with a fatal error and closed the
  session, and VXI-11 returned a syntax error. Both gateways now accept it
  without calling the backend, as SOCKET and USB/IP already did.
- **The install guide names the archives releases actually carry.** It
  still pointed at `*-selfcontained.zip`, which releases stopped
  publishing at v0.3.2, so its `curl` line and its mise recipe
  (`matching = "selfcontained"`, which now matches nothing) both failed.
  The guide now uses `ivicli-<version>-<rid>.zip` and mise's `github`
  backend with `bin = "ivicli"` alone, which picks the self-contained
  archive; the `ubi` backend it used before picks `-fxdep` and installs a
  binary that cannot start.

## [0.3.2] — 2026-09-25

### Added

- **Scripts accept the `!` prefix that 0.4.0 requires.** `!sleep`,
  `!assert` and `!echo` are the directives, and `!#` starts a comment. A
  `!` line is read whole, so `#` inside it stays part of the text, as it
  will for every line from 0.4.0.
- **A second AUR package, `ivi-cli`**, built from source against the system
  .NET. It depends on `aspnet-runtime`, installs 6.5 MB rather than 102 MiB,
  and takes .NET security fixes through pacman; `ivi-cli-bin` remains the
  choice for a machine with no .NET, and the two conflict. Verified by
  building and installing it in an Arch container. Note that footprint is
  not the reason to prefer it: from a standing start `aspnet-runtime` pulls
  in ~97 MiB, so on a machine with no .NET the two come out within a couple
  of MiB of each other.
- **An AUR package** (`ivi-cli-bin`, PKGBUILD under `packaging/aur/`). It
  wraps the self-contained binary, so it needs no .NET on the system and
  avoids the ASP.NET Core runtime requirement the `dotnet tool` route
  carries; bash and zsh completions install with it. Verified by building
  and installing it in an Arch container with no .NET present, and each
  `dlopen`-only dependency (`icu`, `openssl`) by removing the package and
  watching the CLI fail.
- **A `SHA256SUMS` asset on every release**, covering the per-RID archives
  and the nupkg, for package maintainers and for installers that verify
  what they download.
- **An install guide** (`docs/guides/install.md`) covering the
  self-contained binary, the .NET tool, mise, and the container, with the
  asset-selection options mise needs and a diagnosis path for
  `No frameworks were found`.

### Changed (breaking)

- **The self-contained archive is now the unsuffixed release asset.** From
  the next release it is `ivicli-<version>-<rid>.zip` rather than
  `ivicli-<version>-<rid>-selfcontained.zip`; the framework-dependent
  archive keeps its `-fxdep` suffix. Tools that pick a release asset by
  matching the platform saw two candidates per platform and took the one
  that needs a .NET runtime installed — mise did exactly that — so the
  build that runs anywhere is now the one with the plain name. A pinned
  download URL for `-selfcontained.zip` needs updating; `-fxdep.zip` URLs
  are unaffected, as is the container, which consumes the publish output
  directly rather than these archives.

### Deprecated

- **Unprefixed script directives and `#` comments.** `sleep`, `assert` and
  `echo` without `!`, and a `#` comment on its own line or after SCPI text,
  still work in 0.3.x. `visa script` and `mock scenario record
  --from-script` print a warning for each such line, and `visa lint`
  reports it. 0.4.0 removes the unprefixed form: it sends every line
  without `!` to the instrument as written, `#` included, since `#` also
  starts block data and `#H`/`#Q`/`#B` numbers.

### Fixed

- **`-v`, `-vv`, `-q`, `--log-format` and `--log-file` are accepted.** The
  README documents them and the logger read them, but the command-line
  parser did not know them, so any command given one exited with
  `Unrecognized command or argument`.
- **A client that resets its connection is logged as a disconnect, not as
  an error.** A killed client, or one that gives up on a slow query and
  reconnects, ends its TCP connection with a reset rather than a close.
  The SOCKET, HiSLIP and VXI-11 gateways logged that as `connection
  terminated with unexpected error` with a sixty-line stack trace, and
  SOCKET never logged `client disconnected`. Each now logs one line,
  `client aborted the connection (ConnectionReset)`; SOCKET follows it
  with the usual `client disconnected`.
- **`ivicli --version` and `--help` no longer emit scenario warnings.**
  Scenario activation ran before the command line was parsed, so an
  unloadable binding in `session.json` put a warning line ahead of the
  version string and broke anything parsing that output. Parsing now
  happens first, and activation is skipped for invocations that only print
  help or a version, or that failed to parse — none of which opens a
  session. Every command that can reach a backend still activates exactly
  as before.
- **The stated prerequisite for `dotnet tool install -g ivi-cli` was
  wrong.** Both READMEs said "the .NET 10 SDK or runtime"; the tool needs
  the **ASP.NET Core** 10 runtime, because the CLI's framework reference
  reaches `Microsoft.AspNetCore.App` whether or not `api start` is used.
  The gap only shows on distributions that package the runtimes
  separately, where the tool installs and then refuses to run.

## [0.3.1] — 2026-08-21

### Added

- **A NativeAOT flavor of the mock-VISA container** (#15).
  `docker build -f docker/Dockerfile.aot .` produces the same mock
  surface (HiSLIP + SOCKET + VXI-11, same config, same smoke) at
  58 MB compressed instead of 143 MB, with SCPI-facing startup 17×
  faster; the publish flavor behind it is
  `dotnet publish -p:MockContainerAot=true`. CI builds and smokes it
  on every container-touching PR. Releases publish it to ghcr.io next
  to the JIT image under `-aot`-suffixed tags — `vX.Y.Z-aot` and
  `sha-<sha7>-aot` on every tag, plus `vX.Y-aot` and the floating
  `aot` on a final release — so the unsuffixed tags stay JIT and
  nobody changes flavor by accident. ILC cannot cross-compile, so each
  architecture is built on a runner of its own arch and the two are
  stitched with `docker buildx imagetools create`; the arm64 half is
  smoke-tested on arm64 hardware in the release run before anything is
  stitched. The issue's <30 MB target is documented as unreachable on
  the debian base (47 MB of it is base layers).

### Fixed

- **Release assemblies are built reproducibly** and NuGet Package
  Explorer's health check stops reporting "Non deterministic".
  `ContinuousIntegrationBuild` now turns on for GitHub Actions builds, so
  the PDBs map every source path to `/_/` through SourceLink instead of
  recording the runner's absolute paths; local builds are unchanged so
  debugger stepping keeps working.

### Changed

- **JSON serialization is source-generated** (#15, first step toward the
  NativeAOT image). The audit NDJSON, session file, capture NDJSON,
  WebSocket frames, and API error/health bodies now serialize through
  `JsonSerializerContext` types instead of reflection; the bytes on disk
  and on the wire are unchanged, and the existing shape-pinning tests
  prove it. TOML follows the same pattern: every Tomlyn surface maps
  `TomlTable` by hand, so one generated `TomlModelContext` covers config,
  scenarios, API tokens, and plugin manifests. Trim diagnostics drop from
  25 to 4 (only the plugin loader remains). The loader itself is now
  behind the `IviCli.Plugins.IsSupported` feature switch — a trimmed/AOT
  publish pins it to false and drops the reflection loader, a JIT build
  is unchanged — and the minimal-API endpoints compile through the
  request-delegate generator with every body type in the JSON context.
  Trim and AOT analyzers now run on every build, so a new reflection
  call fails CI instead of resurfacing at the next NativeAOT publish.

## [0.3.0] — 2026-08-21

### Added

- **Third-party attribution ships with the binaries** (#152). A
  `THIRD-PARTY-NOTICES.md` lists every package in the CLI's dependency
  closure with the copyright line its license asks a redistributor to carry,
  and travels — with `LICENSE-MIT` and `LICENSE-APACHE` — inside the per-RID
  archives, the container image, and the tool package. `Ivi.Visa.dll` is the
  reason it matters most: the IVI Foundation grants redistribution "provided
  that the above copyright notice(s) appear in all copies". Six of the
  packages declare no usable license metadata, so the entries were read from
  the projects themselves; a pull-request check keeps the list complete
  against `src/IviCli.Cli/packages.lock.json`.

- **Local NI-VISA backend SRQ and trigger delivery is now observed, not
  assumed** (#18). A pair of bench-gated integration tests points
  `LocalBackend.ServiceRequestStream` and `TriggerAsync` at the virtual USB
  mock attached through usbip-win2: the IEEE 488.2 sequence delivers the
  rule's status byte, and `*TRG` raises a distinct one. The tests skip
  wherever the mock is not attached, so CI is unaffected; the scenario and
  attach steps ship next to the tests.

- **Gateway servers emit OpenTelemetry spans** (#17). Each HiSLIP /
  VXI-11 / SOCKET connection carries a `gateway.session` span and every
  handled operation a `gateway.message` child, with the backend's spans
  nested inside — so a trace shows gateway → backend → device. A HiSLIP
  client can additionally join the caller's trace across processes: with
  `[telemetry] hislip_propagation = true` it precedes each operation with a
  vendor-specific message (type 128) carrying the W3C trace context, which
  the gateway consumes. Off by default — IVI-6.1 lets a conforming foreign
  server answer an unrecognized vendor message with a non-fatal error, so
  the flag is for peers known to be ivi-cli gateways.

- **The Management API picks up rotated TLS certificates without a
  restart** (#16). The listener re-reads the files under `[api.tls]` when
  their timestamps move (5 s poll) and serves the new certificate from the
  next handshake; a rotation that fails to load or is already expired is
  rejected with a warning while the old certificate stays active — a failed
  load is retried on the next poll until it heals, so a half-written pair
  or a briefly locked file cannot lose the rotation — and each successful
  reload lands in the audit log as `server.lifecycle` / `cert-reloaded`. Operators rotating via ACME or corporate PKI cron jobs
  no longer schedule daemon restarts.

- **The mock-VISA container serves VXI-11, and the gateway answers UDP
  portmapper probes** (#14). The VXI-11 gateway already multiplexed
  portmap and Device Core on one TCP port; what was missing was a UDP
  responder on 111 — the transport `visa scan`'s broadcast probe and
  unicast portmap clients actually use — and a container that exposes it.
  `docker run -p 111:111 -p 111:111/udp` now serves VXI-11 end-to-end
  (the CI smoke drives ivicli's own VXI-11 client through it); broadcast
  discovery of a bridge-networked container is not possible (broadcasts
  are not DNATed) and still needs `--network host`.

- **A mock instrument can be a USB device** (#118, #119, #121, #122, #124,
  #126, #128, #138). A new gateway type, `server add --type usbip`, exports
  each routed device over the USB/IP protocol; a USB/IP client on the host
  (usbip-win2 on Windows, the kernel's `vhci-hcd` on Linux) attaches it as
  if it were plugged in. The default profile is a USBTMC-USB488 instrument
  — VID `0x1209` PID `0x0001`, serial = the device alias — that the
  vendor VISA runtime lists as `USB0::0x1209::0x0001::<device>::INSTR`,
  answers SCPI from the device's scenario, reports its status byte, and
  raises service requests over the interrupt-IN endpoint. `route add
  --profile cdc-acm` exports the same device as a CDC-ACM serial port
  instead (PID `0x0002`; the inbox serial driver binds and a COM port /
  `/dev/ttyACM*` appears, 115200 8-N-1, one SCPI line per newline). One
  attach per device at a time; a second import while one is up is
  refused. Verified on Windows 11 through usbip-win2 and NI-VISA, and on
  Linux (WSL2) through `vhci-hcd`; a Wireshark loopback capture decodes
  the whole exchange with the built-in `usbip` dissector.
- **A scenario rule can raise a service request** (#138). `srq = <status
  byte>` on a rule (`rule add --srq 0x60`) makes the mock raise one SRQ
  with that status byte, verbatim, whenever the rule fires — after any
  transition, on respond, ack, and fail alike — so the IEEE 488.2 pattern
  (`*ESE 1; *SRE 32; *OPC` → SRQ) is a three-rule scenario. Delivered
  through every gateway that carries SRQs: HiSLIP, VXI-11, USB.
- **Quirk profiles** (#129). A scenario's optional `[quirks]` table asks
  the mock to reproduce a firmware fault; the first quirk,
  `srq_notify_wedge_after = <n>`, stops SRQ notifications after *n*
  deliveries while the status byte keeps recording — the shape a Kikusui
  PWR401L showed on the bench. A restart of the serving process is the
  mock's power cycle.
- **USB instruments in `visa scan`** (#112). Discovery enumerates
  `USB?*::INSTR` through the installed VISA runtime (via the IVI
  Foundation's `IviFoundation.Visa` shared components); without a runtime
  the USB entries are simply absent.
- **Service requests from Local-backend devices reach the gateways**
  (#114). Devices routed through the Local (vendor VISA) backend — USB,
  GPIB, local TCPIP — now deliver SRQs to `ServiceRequestStream`, so a
  HiSLIP or VXI-11 gateway forwards them to remote clients.
- **`ivicli server add --type usbip`** and **`server route add --profile`**
  (#122, #126, #137); `mock scenario show` renders a rule's `srq` (#138).
- **Guide: how `mock` and `server` fit together** (#137). A device is an
  alias, an activated scenario makes the mock answer that device, a
  server routes endpoints to devices without inspecting them — and the
  serving recipes now register the device before binding a scenario to it.
- **Verified instruments moved to `docs/verified-instruments.md`** (#120)
  with a per-transport column layout.

### Changed

- **CLI errors are logged through the contract they carry** (#109). The 24
  command sites that hand-assembled a log call from an error's severity,
  template, arguments, and cause now call `LogIviError`, the way the SOCKET
  gateway has since #102. Log output is unchanged; what is gone is the
  chance of a site quietly dropping the cause or the structured arguments.
- **`mock scene` and `mock rule` are siblings of `mock scenario`** (#22).
  Both were two levels down, under `scenario`, which hid them from
  `ivicli mock --help` — and the `scenario` segment bound nothing, since
  every one of their verbs names its scenario as an argument anyway. So
  `ivicli mock scene add my-dmm idle` and `ivicli mock rule add my-dmm --in
  idle …` are the spellings now, and `ivicli mock --help` shows all three
  nouns. The old `mock scenario scene …` / `mock scenario rule …` paths
  keep working, hidden from help, and **are removed at 0.4.0**.
- **Device names may contain hyphens** (#23). `ivicli visa add psu-mock ...`
  works. `DeviceName` was the only name in the domain that banned them —
  scenario, scene, server, and endpoint names all allowed them — and nothing
  depended on the ban. A rejected name is now told why and what to type
  instead: `invalid device name 'PSU.1': use lowercase letters, digits,
  underscores and hyphens, starting with a letter, at most 64 characters.
  Try 'psu_1'.`
- **Serilog.Sinks.File 7.0.0** (#35). The major bump held back since #29;
  it fixes a force-reopen of the log file every 30 minutes. What the sink
  puts on disk is unchanged — one dated file per day of Compact JSON, one
  event per line — and a test now pins that.

- **System.CommandLine 2.0.11** (#146). The CLI moves from the 2.0
  beta to the stable release; help, completion, and exit codes are
  unchanged.
- **Undelivered service requests are capped** (#139). A device keeps its
  newest 256 requests and drops the oldest when nobody reads them, so a
  scenario raising SRQs into a raw-socket or CDC-ACM gateway no longer
  grows the process without bound.
- **USB/IP detaches are logged** (#144): every attach ends with `device
  <busid> detached (device <name>)`.

### Fixed

- **`session.json` is locked to its owner on Windows too** (#19). ADR 0017
  §4 has always required an NTFS ACL granting only the current account;
  only the Unix half (`chmod 0600`) was implemented, and the Windows file
  simply inherited whatever its directory granted. Measured on a
  domain-joined workstation, that inheritance handed a workstation group
  modify rights. The file's DACL is now protected and carries one entry:
  full control for the account that wrote it.

- **A LAN device's port suffix survived nowhere it was written out**
  (#144). `visa add dut 'TCPIP0::…::hislip0,5000::INSTR'` was saved as
  `hislip0` and dialled on 4880 afterwards; the API's device DTO and the
  string handed to the vendor VISA runtime dropped the same suffix — for
  `gpib0,5`, the instrument's address. All three now write the canonical
  resource string.
- **`CLEAR_FEATURE(ENDPOINT_HALT)` on an exported USB device is
  accepted** (#147) instead of stalled; the Windows USBTMC driver sends
  it at close.
- **VXI-11 broadcast discovery survives Windows UDP resets** (#113). An
  ICMP Port Unreachable from any probed host no longer ends the discovery
  window for that interface, and USB/GPIB resources print once in the
  human scan listing.
- **Two routes of one device no longer race** (#128): a second USB/IP
  import of an instrument already attached is refused cleanly instead of
  resetting mid-enumeration.

### Removed

- **`ivicli diagnose`** — the alias deprecated at 0.2.8 is gone; use
  `ivicli doctor`.

## [0.2.10] — 2026-08-05

### Fixed

- **Concurrent session saves can no longer lose `session.json`** (#106). Two
  processes persisting the session at once — as the mock container's two
  gateway processes do when activating the env-named scenario at startup —
  could leave no session file at all, and a missing file reads as an empty
  session, which deactivates every live scenario binding on the next
  request (the container then answers `*IDN?` with the bare FakeBackend
  response). Saves now write a uniquely named temp file and replace the
  destination in one atomic step, retrying briefly on Windows replace
  contention, and a failed persist of an env-activated binding is logged
  instead of discarded. Measured on native arm64 runners: 3/10 container
  boots hit the race before the fix, 0/10 after.

## [0.2.9] — 2026-08-05

> Published to NuGet only: the release pipeline's arm64 container smoke
> caught the session-save race fixed in 0.2.10, so the GitHub Release and
> container image for 0.2.9 never shipped.

### Fixed

- **SOCKET gateway failures are logged through the error's own contract**
  (#102). Every failure call site now logs the severity, message template,
  structured arguments, and cause the error variant declares, instead of a
  per-site fixed string. In gateway logs, a pool-lease wait ("another op is
  in flight", warning) is now distinguishable from a silent instrument
  (error).

## [0.2.8] — 2026-07-22

### Added

- **Live mock-scenario re-binding on a running gateway** (#85). The SOCKET,
  HiSLIP, and VXI-11 gateways re-sync a device's active scenario from the
  session before each SCPI dispatch, so `ivicli mock scenario activate` run in a
  separate process takes effect on the next request without restarting the
  gateway. Re-application is scoped to a changed scenario name, so in-flight
  scene state is preserved across the frequent reconnects real clients perform.
  `IVICLI_SCENARIO` activation now records its binding in the session so an
  env-activated scenario (e.g. the mock container's) survives the reconciliation.
- **`ivicli mock received <device>`** (#85). Reads the `IVICLI_CAPTURE` traffic
  log out of band to confirm which SCPI writes a device received — for an
  integration test that drives a mock through its own VISA stack and never sends
  raw SCPI itself. `--match <substr>` / `--exact <scpi>` filter the writes,
  `--all` lists every match, `--count` reports the count, and `--json` emits a
  JSON array; the command exits non-zero when nothing matched (except `--count`).
- **Dual license: `MIT OR Apache-2.0`** (#72). `LICENSE-MIT` and `LICENSE-APACHE`
  ship in the repository and the NuGet package, with the SPDX expression as the
  canonical declaration. Contributions are dual-licensed under the same terms.

### Changed

- **`ivicli diagnose` renamed to `ivicli doctor`** (#81). `diagnose` remains a
  deprecated alias for backward compatibility and will be removed at 0.3.0.

## [0.2.7] — 2026-07-01

### Added

- **`visa scan --port <n>`: TCP-sweep for raw-SOCKET instruments** (#65).
  Broadcast/mDNS discovery cannot see a device that speaks SCPI only on a
  raw socket (e.g. a Keithley 2701 on its vendor port 1394). `--port`
  (repeatable) opens a bounded-timeout TCP connection to every host of the
  local `/24`-or-smaller subnets and reports each responder as
  `TCPIP0::<host>::<port>::SOCKET`. APIPA and oversized subnets are skipped;
  `--subnet <cidr>` / `--host <ip>` override the target set.
- **`visa scan`: per-host protocol enrichment** (#65). Every discovered host
  is probed on the well-known instrument ports it did not already surface —
  HiSLIP `4880`, SCPI-RAW `5025`, and any `--port` — so a device found via
  VXI-11 now also lists its HiSLIP and SCPI-RAW access paths. Output is
  grouped by host.
- **`visa scan --verbose`** (#65). Sends `*IDN?` to each open SOCKET
  endpoint to report the instrument model, and shows the VXI-11 Core port
  the portmapper resolved. The Core port stays a diagnostic — the registered
  resource remains the port-less `inst0::INSTR`, re-resolved on each connect,
  because the dynamic port changes across reboots.
- **Explicit port in a TCPIP resource via `lan_device,port`** (#64).
  `TCPIP0::host::inst0,20001::INSTR` (VXI-11) and
  `TCPIP0::host::hislip0,5000::INSTR` (HiSLIP) pin a non-standard Core /
  HiSLIP port, matching the VISA convention NI-VISA and pyvisa emit. Without
  the comma the client resolves the port normally (portmapper for VXI-11,
  4880 for HiSLIP).

### Security

- **Pin Microsoft.OpenApi 2.7.5** to clear NU1903 (GHSA-v5pm-xwqc-g5wc).
  `Microsoft.AspNetCore.OpenApi` 10.0.9 pulled the vulnerable transitive
  2.0.0; 2.7.5 is the first patched 2.x release, transitive-pinned via CPM.

## [0.2.6] — 2026-06-29

### Fixed

- **VXI-11 client: real portmapper round-trip** (closes #20). The
  client connected straight to a fixed port (1024) and timed out
  against physical instruments that assign the VXI-11 Core to a
  dynamic port. `OpenAsync` now issues a `PMAPPROC_GETPORT` over
  **UDP/111** to resolve the Core port, falling back to the fixed
  port when no portmapper answers (e.g. ivi-cli's co-located gateway,
  which does not answer GETPORT on 111). Verified against a Kikusui
  PWR801L: its portmapper answers GETPORT only over UDP (TCP/111
  accepts connections but never replies). Note: on that unit the
  advertised Core port is not reachable, so VXI-11 `*IDN?` still
  cannot complete there — a device-side limitation, independent of
  the client; its SOCKET (5025) and HiSLIP (4880) paths are unaffected.
- **`visa scan`: discover instruments on every interface.** On a
  multi-homed host the scanner sent its portmapper probe only to the
  limited broadcast `255.255.255.255`, which egresses a single NIC, so
  instruments on a secondary lab subnet were never found. It now
  enumerates every operational IPv4 interface and sends a
  subnet-directed broadcast (e.g. `192.168.3.255`) bound to each NIC,
  aggregating responders. Verified: discovery of a real instrument on
  a secondary subnet went from 0 to found.
- **`visa scan`: show the real host.** Discovered resources are now
  printed unmasked (real host) in human and `--json` output instead of
  the `***`-masked log form, matching what `--add` writes to config
  (`ToLogString` masking is scoped to logging, ADR 0017).

### Added

- **`visa list` shows the resource string.** Human output is now
  `name<TAB>resource<TAB>timeout`, and `--json` gains a `resource`
  field, so the host/port/protocol behind each alias is visible without
  reading `config.toml`. Backed by a new `VisaResource.ToCanonical()`
  (the unmasked inverse of `Parse`), reused by `visa scan`.

## [0.2.5] — 2026-06-05

### Fixed

- **Mock-VISA container: scenario auto-load** (regression in
  v0.2.4). The v0.2.4 per-device scenario rewrite started ignoring
  `IVICLI_SCENARIO` when no current device was selected, which
  broke the pre-baked container — its `session.json` is empty by
  design and `IVICLI_SCENARIO=default` was previously enough to
  arm the gateway. The Dockerfile now ships
  `IVICLI_SCENARIO_FOR=mock1` so the env-driven activation has an
  explicit target. The release-time smoke test exercises this
  path; v0.2.4's container build failed it (no GitHub Release
  was cut for v0.2.4).

### Added

- **`IVICLI_SCENARIO_FOR=<device>` env var** — pairs with
  `IVICLI_SCENARIO` to bind the named scenario to a specific
  device at startup, without needing `state.json` written first.
  Resolution order is now `IVICLI_SCENARIO_FOR` → session's
  current device → warning + skip. Invalid device names log a
  warning and fall through to the session default.

### Compatibility

- Consumers that relied on v0.2.4's nupkg (NuGet `ivicli 0.2.4`)
  can continue using it locally — the regression only affected
  the container image. Container users should pull
  `ghcr.io/shortarrow/ivi-cli-mock:0.2.5` once the release
  workflow finishes.

## [0.2.4] — 2026-06-05

### Added

- **Per-device scenario bindings** (issue #36). The single global
  active-scenario field is replaced by an explicit per-device
  binding: `ivicli mock scenario activate <name> --for <device>`
  binds the scenario to one device on a gateway, while other
  devices on the same `FakeBackend` may carry distinct scenarios
  active simultaneously. The `--for` flag defaults to the current
  device set by `ivicli visa use <device>`, so the common case
  stays one command. Explicit `--for` still works for ad-hoc
  binding without changing the session pointer.
- **`ivicli mock scenario list-active`** — lists every device that
  currently has a scenario bound, optionally as `--json`. The
  current device is marked with a trailing `*`.
- **`ivicli mock scenario deactivate --for <device>`** —
  symmetric counterpart that clears a single binding (the same
  current-device default applies).

### Changed

- **`SessionState` shape** — `active_scenario` (single global
  field) → `device_scenarios` (map of device → scenario).
  Existing `state.json` files written by v0.1.x — v0.2.3 are
  migrated on first read: an old `active_scenario` is promoted
  to the binding for the then-`current_device` and the legacy
  field is dropped on save. When the legacy state had no current
  device, the binding has nowhere to attach and is dropped — the
  user re-activates explicitly. No further user action required.
- **`IScenarioAwareBackend`** gained `HasActiveScenarioFor(Device)`.
  `DefaultBackendFactory` now short-circuits to the FakeBackend
  only for devices that *actually* have a scenario bound; devices
  without a binding continue to dispatch to their real transport
  backend.
- **`IVICLI_SCENARIO` env var** binds the named scenario to the
  current device on startup, matching the `--for` default
  fallback. Without a current device the variable is ignored
  with a logged warning (there's no device to bind to).

### Why

v0.2.3 unlocked HiSLIP sub-address multiplexing (one gateway,
multiple backend devices), but a single global scenario meant
that activating a state machine for one device unconditionally
gave the same state machine to every other device on the
gateway. Multi-device mocks were only useful as long as every
device wanted the same scenario at once — which is rarely the
case. v0.2.4 lifts that limitation while keeping the single-
device workflow unchanged.

## [0.2.3] — 2026-06-04

### Fixed

- **HiSLIP gateway: sub-address multiplexing** (issue #21). A
  single gateway server can now route incoming HiSLIP sessions to
  distinct backend devices based on the client-supplied sub-address
  in the Initialize payload (IVI-6.1 §10.2.1). Two routes with
  endpoints `hislip0` and `hislip1` on the same `[[servers]]` entry
  serve the corresponding devices on the same TCP port — one
  container or one gateway process can now expose a virtual lab of
  several mock instruments without needing one TCP port per
  device. v0.1.x — v0.2.2 silently ignored the sub-address and
  picked the scenario's first route on the server, which
  prevented this and made the user-facing behaviour incoherent
  with the wire-level protocol.

  When no route matches the supplied sub-address, the gateway now
  returns a HiSLIP Fatal at handshake time (logged at INF) instead
  of silently serving the wrong device. Operators with broken
  route configs (endpoint name mismatching the wire sub-address)
  will see the failure surface immediately.

### Migration

- `server route add <server> <endpoint> <device>` must use an
  endpoint string that matches the LAN-device segment of the VISA
  resource clients dial in with — `hislip0` / `hislip1` / etc. for
  HiSLIP, the TCP port number for SOCKET. The PSU sample
  (`docs/samples/psu/`) and the prior release-day idg setup
  already use `hislip0`, so no change for existing deployments.

## [0.2.2] — 2026-06-03

### Added

- **`mock scenario create --initial <scene>`** — choose the
  starting scene at create time. The scenario opens with that
  single (empty) scene as both its only scene and its
  `InitialScene`. Without the flag, the v0.1.x-compatible
  synthetic `default` scene shape is preserved. Eliminates the
  v0.2.0 footgun where a freshly-created scenario was stuck in
  an empty `default` scene unless the user hand-edited TOML or
  used `scene add` workarounds.

  Example end-to-end FSM setup that previously required scp'ing
  a TOML now stays entirely in the CLI:

  ```sh
  ivicli mock scenario create psu-bench --initial off
  ivicli mock scenario scene add psu-bench on
  ivicli mock scenario rule add psu-bench --in off \
      --match 'OUTP ON' --ack --transition-to on
  ivicli mock scenario rule add psu-bench --in on \
      --match 'OUTP OFF' --ack --transition-to off
  ```

## [0.2.1] — 2026-06-03

### Fixed

- **HiSlip clients now reach the gateway even when a scenario is
  active.** v0.1.3 introduced a scenario-aware short-circuit in
  `DefaultBackendFactory` that collapsed **every** dispatch to the
  FakeBackend when a mock scenario was active. The intent was to
  let the gateway answer from the mock for placeholder INSTR
  resources without timing out trying to TCP-connect to a real
  VXI-11 / SOCKET endpoint. Side-effect: client invocations
  (`ivicli visa query/write`) targeting a HiSlip endpoint
  (`...::hislip0::INSTR`) were ALSO re-routed to the client process's
  local FakeBackend, so they never crossed the wire to the gateway.
  Every new ivicli CLI call re-activated the scenario and reset the
  FSM to the initial scene, so `OUTP ON` followed by `OUTP?` always
  saw the `off` state's response.

  The fix narrows the short-circuit: HiSlip resources are now
  always dispatched to `HiSlipBackend`, regardless of scenario
  activation. The user typed `...::hislip0::INSTR` to explicitly
  reach a network HiSlip endpoint (typically the ivi-cli gateway
  itself); honouring that intent preserves FSM behaviour across
  CLI calls. VXI-11 / SOCKET / placeholder TCPIP-INSTR / USB /
  GPIB short-circuits still apply.

## [0.2.0] — 2026-06-03

This release reshapes the mock-scenario domain so that **scenes are
state nodes and scenarios are state machines**, removing a semantic
mismatch that v0.1.x lived with (see issue
[#26](https://github.com/ShortArrow/ivi-cli/issues/26) and ADR 0026
§15 for the design rationale).

The shape is a deliberate breaking change at the .NET library API
and at the CLI verb surface. Existing **scenario TOML files** are
backwards-compatible — they continue to load as a single
synthetic `default` scene.

### Added

- **State-machine scenarios** — every `RuleAction` carries an
  optional `Transition: SceneName?`. When set, the FakeBackend
  swaps the active scenario's current scene immediately after the
  rule's effect is applied, so the same SCPI query can produce
  different responses across the session
  (e.g. `OUTP?` returns `0` until `OUTP ON` walks the FSM to a
  scene where `OUTP?` returns `1`).
- **New CLI verbs** under `mock scenario`:
  - `scene add <scenario> <scene>` — create an empty state node.
  - `scene remove <scenario> <scene>` — remove a state node by
    alias (refuses to remove the initial scene).
  - `rule add <scenario> --in <scene> --match X --respond Y
     [--transition-to <scene>]` — append a rule to a named
    scene with an optional transition.
  - `rule remove <scenario> <index> [--in <scene>]` — remove a
    rule by 1-based index inside the target scene.
  - `mock scenario show` now prints the multi-scene tree with the
    initial scene marked `*` and per-rule transitions inline.
- **v0.2.0 TOML schema** — `initial_scene` + `[[scenes]]` tables
  with `name` + nested `[[scenes.rules]]`. Existing v0.1.x flat
  scenarios (no `name`, flat `[[scenes]]` with `match`) keep
  loading as a single synthetic `default` scene. Serialisation
  emits the flat shape for single-default-scene scenarios with no
  transitions so pre-v0.2 files round-trip unchanged.
- **PSU sample upgraded to a 2-state FSM** — `docs/samples/psu/`
  now demonstrates `off → on → off` walking via `OUTP ON` /
  `OUTP OFF`, with `OUTP?` and `MEAS:VOLT?` flipping per state.
  `psu-bench.toml`, `setup.sh`, and `setup.ps1` all switched to
  the new shape.

### Changed (breaking)

- `IviCli.Domain.Mock.MockScene` is **renamed**: the v0.1.x type
  (a single `match` → `action` pair) is now
  `IviCli.Domain.Mock.MockRule`; the name `MockScene` is
  re-purposed as the state-node type (`Name SceneName`, `Rules
  ImmutableArray<MockRule>`).
- `IviCli.Domain.Mock.SceneAction` → `IviCli.Domain.Mock.RuleAction`
  with the same variants (`Respond` / `Ack` / `Fail`).
- `IviCli.Domain.Mock.MockScenario`'s shape: now
  `(Name, InitialScene SceneName, IdnDefault, Scenes
  ImmutableArray<MockScene>)`. The v0.1.x convenience factory
  `MockScenario.SingleScene(name, idnDefault, rules)` covers the
  legacy flat-rule path used by traffic-record imports.
- `IScenarioStore.AppendSceneAsync(MockScene)` → `AppendRuleAsync(MockRule)`,
  with the documented contract of appending to the scenario's
  initial scene.
- CLI verbs `mock scenario scene add --match …` and
  `scene remove <index>` are gone — use the new `scene` /
  `rule` verbs above. Scripts that drove the v0.1.x verbs need a
  one-time rewrite.
- Audit log `Operation` codes: `scene.add` / `scene.remove` now
  describe state-node operations (target =
  `<scenario>/<scene>`); rule-level mutations use the new
  `rule.add` / `rule.remove` codes (target =
  `<scenario>/<scene>/<match-or-index>`). Tools that grep the
  NDJSON audit log need to widen their recognised set.

### Internals

- New optional capability interface
  `IviCli.Application.Backends.IScenarioAwareBackend`
  (introduced in v0.1.3); the FakeBackend now also tracks its
  current scene per active scenario and applies transitions
  under a single internal lock.

### Migration

- **Authoring**: drop in the new v0.2.0 TOML manually, or copy the
  PSU sample (`docs/samples/psu/psu-bench.toml`) as a starting
  point.
- **Existing v0.1.x scenarios**: no action required — load as a
  single `default` scene; subsequent `rule add` / `rule remove`
  without `--in` continues to operate on that scene.
- **CLI**: replace `mock scenario scene add … --match …` with
  `mock scenario rule add … --match …` (optionally
  `--in <scene>` and `--transition-to <scene>`).
- **Library consumers**: rename `MockScene` → `MockRule`,
  `SceneAction` → `RuleAction`. Use
  `MockScenario.SingleScene(...)` for v0.1.x-equivalent
  construction.

## [0.1.4] — 2026-06-03

### Fixed

- **Mock scenario scene match now normalises the SCPI leading-colon
  prefix** (real-environment interop). At message start, SCPI 1999
  §6.1.1 / IEEE 488.2 §7.5 treat `:OUTP` and `OUTP` as equivalent —
  the colon is the "absolute path from root" prefix and there is no
  current path to be relative to. Real VISA clients (NI-VISA,
  Keysight, PyVISA, ImageDataGetter via NI-VISA) freely emit the
  colon-prefixed form, so a scene registered as `MEAS:VOLT?` now
  also matches `:MEAS:VOLT?` (and vice versa). Eliminates the need
  to register redundant `:`/non-`:` scene pairs.

## [0.1.3] — 2026-06-03

### Fixed

- **Active mock scenario now outranks resource-shape dispatch**
  (issue #25). When `ivicli mock scenario activate <name>` has
  been called, `DefaultBackendFactory.CreateFor` short-circuits
  to the FakeBackend regardless of the device's `VisaResource`
  shape. Previously a placeholder TCPIP-INSTR resource still
  routed traffic to the VXI-11 / HiSLIP / SOCKET / Local
  backends, so the gateway tried (and timed out at ~2.5 s) to
  open a real transport connection against a port nothing was
  listening on. Net effect for sample users: the `IVICLI_MOCK_ONLY=1`
  workaround is no longer required for the gateway side —
  `setup.sh` and `setup.ps1` drop it. The env var still works
  as a manual override (the container path keeps using it).
- Introduces a new optional capability mixin
  `IScenarioAwareBackend` (in `IviCli.Application/Backends/`)
  that the FakeBackend implements; the factory consults this
  on its fallback backend at dispatch time.

## [0.1.2] — 2026-06-03

### Fixed

- **HiSLIP gateway SCPI termination + MessageId echo** (critical
  interop). Two spec violations surfaced when a real NI-VISA
  client (NI MAX) wrote `*IDN?\n` to the mock gateway and the
  read returned `VI_ERROR_CONN_LOST` (0xBFFF00A6):
  - `HiSlipGatewayServer.DispatchScpiAsync` passed the raw,
    terminator-included SCPI string to `ScpiQuery.From` and to
    the backend. Scenario scenes registered with
    `--match '*IDN?'` (no terminator) did not match
    `*IDN?\n`, so `FakeBackend` echoed the query instead of
    answering with the scene response. Fix: trim
    trailing `\r\n` at the gateway boundary before invoking
    the backend, per IEEE 488.2 §7.5.
  - `HiSlipGatewayServer.SendDataEndAsync` hardcoded
    `messageParameter: 0` on every server-to-client response,
    violating IVI-6.1 §10.6.2 which requires the server to
    echo the MessageId of the client's initiating Data /
    DataEnd. Real clients close the TCP connection when the
    parameter doesn't match. Fix: thread the client's
    MessageId through `DispatchScpiAsync` into
    `SendDataEndAsync`.

### Known

- `IVICLI_MOCK_ONLY=1` is still required on the gateway
  process to opt into FakeBackend dispatch when the device
  resource is a placeholder TCPIP INSTR — tracked as #25.
  `docs/samples/psu/{setup.sh,setup.ps1}` set this env var
  automatically as of 0.1.1.

## [0.1.1] — 2026-06-03

### Fixed

- **HiSLIP wire-format bug** (critical interop) — the message
  header treated the IVI-6.1 §10.1.1 prologue as a single byte
  (`'S'` 0x53) instead of the spec's 2-byte ASCII `"HS"`
  (0x48 0x53). This shifted every subsequent field by one
  octet, so the gateway was effectively speaking a non-HiSLIP
  protocol on the wire. ivi-cli ↔ ivi-cli sessions happened to
  work because both ends shared the same offset error, but any
  spec-compliant client (NI-VISA / Keysight / R&S / PyVISA-py)
  immediately closed the connection with a prologue mismatch
  (surfaced to NI-VISA users as `0xBFFF00A6`). A
  byte-sequence test against an IVI-6.1 example now guards the
  layout.

### Docs

- New `docs/samples/psu/` walks the minimum CLI to stand up a
  PSU mock VISA device over HiSLIP / SOCKET. Ships
  `psu-bench.toml` (drop-in scenario), `setup.sh` (bash
  idempotent walker for Linux / macOS / WSL / Git Bash), and
  `setup.ps1` (PowerShell-native equivalent that also prints
  NI MAX manual-registration steps for apps that go through
  NI-VISA / Keysight VISA, e.g. ImageDataGetter).
- ADR 0020 §12 marks NuGet auth keyless via Trusted Publishing
  (OIDC); the `NUGET_API_KEY` secret row was removed.

### Build / CI

- `release.yml` and `nightly.yml` declare workflow-level
  `defaults.run.shell: bash` so Windows runners stop parsing
  bash `\` line continuations as PowerShell unary operators.
- `release.yml` `pack` job switches to NuGet Trusted Publishing
  (OIDC) via `NuGet/login@v1` — no long-lived `NUGET_API_KEY`
  secret required.
- `release.yml` `docker` job lowercases the ghcr.io owner before
  composing image tags (OCI registries reject uppercase).
- `release.yml` `github release` job bundles per-RID
  self-contained and framework-dependent publishes into
  `ivicli-X.Y.Z-<rid>-{selfcontained,fxdep}.zip` archives
  before attaching, so the Release page shows one download
  per platform/flavor instead of a flat dump of loose .dll /
  .pdb files.
- `IviCli.Cli.csproj` declares `IsPackable`, `PackAsTool`,
  `PackageId=ivi-cli`, `ToolCommandName=ivicli`, plus
  description / tags / repository metadata so `dotnet pack`
  actually produces a nupkg (the parent
  `src/Directory.Build.props` sets `IsPackable=false` for
  library projects).

### Known issues filed

- #14 VXI-11 in mock-VISA container
- #15 NativeAOT mock-VISA image
- #16 Management API TLS certificate hot-reload
- #17 OTel Activity emission from gateway servers
- #18 Local backend SRQ / AssertTrigger parity
- #19 Tighten Windows ACL on session.json
- #20 VXI-11 client backend: real portmapper round-trip
- #21 HiSlip gateway: sub-address multiplexing for multi-device
- #22 CLI tree: surface `mock scene` as a peer of `mock scenario`
- #23 DeviceName: actionable error message for hyphen / uppercase / dot
- #24 PowerShell-native sample scripts (partially resolved here)

## [0.1.0] — 2026-05-29

Initial public release. Covers Phase 1 (CLI core), Phase 2 (gateway servers
+ backend pooling + plugins), and Phase 3 (Management API + WebSocket + PAT
+ TLS + OpenTelemetry + audit log + scenario-driven mock VISA container).

### Added — Phase 1: CLI core

- Stateful `visa` namespace: `add` / `remove` / `list` / `use` / `current` /
  `scan` / `query` / `write` / `read` / `status` / `script` / `monitor` /
  `watch` / `lint`. Aliases persist across invocations
  (`config.toml` at the platform-specific XDG-style path).
- Multiple backends behind a single `IIviBackend` port: Local NI-VISA,
  HiSLIP, VXI-11, raw TCP SOCKET, Fake (programmable + scenario playback),
  Replay (strict deterministic replay).
- `visa lint` for SCPI scripts — IEEE 488.2 + SCPI core vocabulary
  enforcement without touching hardware.
- `IVICLI_CAPTURE=<path>` streams every backend operation to an
  append-only NDJSON log for support / post-hoc inspection.
- Cross-platform binaries for win-x64/arm64, linux-x64/arm64,
  osx-x64/arm64 plus a `dotnet tool` nupkg.

### Added — Phase 2: Gateway + ecosystem

- Gateway servers: HiSlip (4880), VXI-11 (1024), raw SOCKET (5025).
  Expose a local instrument over the wire so PyVISA / NI-VISA clients can
  drive it without a redeploy.
- Backend session pooling (ADR 0038) — `[pool]` config table.
- Plugin / extension loader (ADR 0013) — vendor backends as
  AssemblyLoadContext-isolated NuGet packages.
- HiSlip v3 protocol (`AsyncMaximumMessageSize`, locking sub-protocol),
  VXI-11 abort + Interrupt channel, raw-socket SCPI framing.
- `mock scenario record --from-script` captures real SCPI traffic for
  later deterministic replay via `IVICLI_REPLAY=<scenario>`.

### Added — Phase 3: Management API + security + observability

- HTTP JSON API at `http://127.0.0.1:8080/v1` (ADR 0034) with
  `/openapi/v1.json`. List devices, query/write SCPI, read status —
  designed for AI agent / dashboard / CI integration.
- WebSocket at `/v1/devices/{name}/visa` (ADR 0035) for streamed SCPI.
- PAT authentication (ADR 0036) — `Authorization: Bearer` for HTTP,
  `ivi-cli-pat.<token>` sub-protocol for WebSocket; hash-only at-rest.
- PAT scopes + token expiry (ADR 0044) — `--scope read:devices /
  read:servers / read:scenarios / write:scpi`; `--expires 7d | 12h | 5m
  | ISO-8601`.
- TLS / mTLS for the Management API (ADR 0039) — opt-in via
  `[api.tls] enabled = true`; PFX / PEM cert paths + auto-generated
  loopback self-signed for dev.
- OpenTelemetry exporter (ADR 0040) — Activity + Meter; OTLP endpoint
  via `[telemetry]`.
- NDJSON audit log (ADR 0043) — append-only host-filesystem timeline
  of every auth attempt, API request, config mutation, and gateway
  lifecycle transition.

### Added — IVI ecosystem introspection (Batch Y)

- `ivicli driver list` — enumerates `<SoftwareModule>` entries in
  the local `IviConfigurationStore.xml` (name, description, module
  path, prefix). Pure-managed XML parsing; no vendor SDK / no COM
  interop. Non-Windows hosts get a friendly
  `(no IVI Configuration Store at …)` instead of an error.
- `ivicli logical list` — enumerates `<LogicalName>` entries
  (name, description, bound driver-session). Same parser, same
  graceful-degradation rules. See ADR 0045 for the full
  integration design.

### Added — Phase 3 follow-ups

- **Mock-VISA container** (ADR 0018) — `ghcr.io/<owner>/ivi-cli-mock`
  multi-arch (amd64 + arm64) image bundles the gateway server +
  scenario-backed FakeBackend. `docker run -p 4880:4880 -p 5025:5025
  ghcr.io/...` gives 3rd-party VISA-app developers a scriptable mock
  instrument with zero hardware. `docker exec ivicli mock scene add …`
  is the runtime control plane.
- **`visa scan` discovery** (ADR 0008) — LXI mDNS / DNS-SD via
  Makaretu.Dns + VXI-11 portmapper UDP broadcast. `visa scan --add`
  auto-registers every responder with a deterministic alias.
- **SOCKET resource shape** — `TCPIP::host::port::SOCKET` now parses
  to its own `VisaResource.TcpipSocket` variant and dispatches to
  `SocketBackend` (Batch X).
- **HiSlip healthcheck friendliness** — Docker HEALTHCHECK TCP probes
  no longer generate scary `LogError` stack traces in `docker logs`;
  early-handshake disconnects land at Debug (Batch X).
- **Audit subject + ConfigMutated wiring** (ADR 0043 follow-up) — 11
  config-mutating handlers emit `ConfigMutated` with
  `subject = cli/{Environment.UserName}` on success; gateway
  start/stop/crashed transitions emit `ServerLifecycle`.

### Documentation

- Bilingual lockstep (English primary + Japanese mirror) enforced by
  pr.yml `docs-sync-check`. PRD, README, CONTRIBUTING.
- Architecture Decision Records 0001–0044 cover the design choices.
- Quick start with Docker + Quick start with CLI in README.

### Testing

- 592 unit + architecture tests at the time of v0.1.0 cutting.
- Husky pre-commit (CSharpier) + pre-push
  (`dotnet test --filter Category!=Integration`).
- `pr-docker-smoke.yml` paths-filtered Docker smoke for PRs touching
  the container or CLI entrypoint.
- `release.yml` Docker job runs a pre-push smoke against the freshly
  built image before pushing the multi-arch manifest.

### Known limitations

- VXI-11 in container deferred (RPC dynamic ports break Docker port
  mapping; ADR 0018 §Out-of-scope).
- NativeAOT image deferred — dependency stack (Serilog, OpenTelemetry,
  ASP.NET Core, Tomlyn, plugin reflection) needs AOT-compat audit.
- Cert hot-reload deferred (ADR 0039 §Out-of-scope) — long-running API
  servers must restart to pick up rotated certs.
- Gateway-server OpenTelemetry Activity emission deferred (ADR 0040
  §Out-of-scope) — Activity source reserved but unused.
- Local backend SRQ / AssertTrigger deferred (ADR 0041) — HiSlip /
  VXI-11 backends are at parity; Local needs IVI.NET reflection
  follow-up.

[0.2.3]: https://github.com/ShortArrow/ivi-cli/releases/tag/v0.2.3
[0.2.2]: https://github.com/ShortArrow/ivi-cli/releases/tag/v0.2.2
[0.2.1]: https://github.com/ShortArrow/ivi-cli/releases/tag/v0.2.1
[0.2.0]: https://github.com/ShortArrow/ivi-cli/releases/tag/v0.2.0
[0.1.4]: https://github.com/ShortArrow/ivi-cli/releases/tag/v0.1.4
[0.1.3]: https://github.com/ShortArrow/ivi-cli/releases/tag/v0.1.3
[0.1.2]: https://github.com/ShortArrow/ivi-cli/releases/tag/v0.1.2
[0.1.1]: https://github.com/ShortArrow/ivi-cli/releases/tag/v0.1.1
[0.1.0]: https://github.com/ShortArrow/ivi-cli/releases/tag/v0.1.0
