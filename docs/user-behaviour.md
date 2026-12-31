# User behaviour

Every action a user of `ivicli` can take, against the states that change its outcome, written as Given / When / Then as the user expects it.

- **Then** comes from [cli-reference.md](cli-reference.md), [PRD.md](PRD.md) and the ADRs. Where they are silent the row says *(docs silent)* and gives the outcome a user would reasonably expect.
- **Pinned by** names the test (in full, `Class.Method`) or test class that asserts the Then today, or `—`; CI checks that the name exists.
- **Differs** is `yes` where today's behaviour is not the Then, `no` where it is, `unknown` where nobody has checked. A `yes` was found by reading the code and has not been reproduced by running it; each one is a defect until a test pins it or the Then is corrected.
- **Risk** marks `DATA` where the user can lose data and `UNTRUE` where the user is told something untrue.

> This file is a living document: a change to a command's behaviour updates its rows in the same pull request.

## Device management

### ivicli (root)
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-root-01 | any state | `ivicli` with no command | help on stdout, exit 0 | RootCommandTests.No_arguments_print_help_to_stdout_and_exit_zero | no | |
| VD-root-02 | any state | `ivicli --help` | usage, exit 0 | RootCommandTests.Help_prints_usage_and_exits_zero | no | |
| VD-root-03 | any state | `ivicli --version` | version printed, exit 0 | RootCommandTests.Version_exits_zero (exit code only; text not asserted) | no | |
| VD-root-04 | any state | `ivicli frobnicate` | error naming the unknown command, non-zero exit | RootCommandTests.An_unknown_subcommand_still_fails (exit only) | no | |
| VD-root-05 | damaged config.toml | `ivicli`, `--help`, `--version` | still print help/version (config not needed) (docs silent) | — | unknown | |
| VD-root-06 | any state | `ivicli -q visa list` / `--log-format json` | console logs below Warning suppressed / JSON logs; command output unchanged | — | unknown | |

Skipped: repeating, ordering and Ctrl+C cannot change the root's outcome.

### visa
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-visa-01 | any state | `ivicli visa` (no subcommand) | lists visa subcommands; non-zero or zero exit consistent with root (docs silent) | — | unknown | |

### visa add
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-add-01 | first run, no config.toml | `visa add psu1 TCPIP0::h::inst0::INSTR` | config created with psu1, "added device psu1", exit 0 | AddDeviceCommandHandlerTests.Handle_WithValidCommand_AddsDeviceAndReturnsName | no | |
| VD-add-02 | config with other devices | `visa add psu2 …` | psu2 appended, others untouched | — | unknown | DATA |
| VD-add-03 | psu1 exists | `visa add psu1 <other resource>` | psu1 updated to the new resource (domain-glossary.md: "updated by `visa add` re-registering the same name") | AddDeviceCommandHandlerTests.Handle_WithDuplicateName_ReturnsAddDeviceNameTaken (pins the opposite) | unknown | |
| VD-add-04 | psu1 exists | same `visa add psu1 <same resource>` repeated | idempotent success or clear "already exists"; config unchanged | AddDeviceCommandHandlerTests.Handle_WithDuplicateName_ReturnsAddDeviceNameTaken | no | |
| VD-add-05 | a prior `visa scan` listed [1] | `visa add 1 psu1` (PRD §6.2 scan-index form) | registers scan result [1] as psu1 | — | yes | |
| VD-add-06 | any | `visa add` with name missing / resource missing | usage error naming the missing argument, nothing saved | — | unknown | |
| VD-add-07 | any | invalid name (e.g. `bad name!`) | "invalid name" error, exit usage, nothing saved | AddDeviceCommandHandlerTests.Handle_WithInvalidName_ReturnsAddDeviceInvalidName | no | |
| VD-add-08 | any | malformed resource `foo` | "invalid VISA resource 'foo'", nothing saved | AddDeviceCommandHandlerTests.Handle_WithInvalidResource_ReturnsAddDeviceInvalidResource | no | |
| VD-add-09 | any | resource `MOCK::INSTR` | refused, points to `mock serve` (PRD §6.2) | AddDeviceCommandHandlerTests.Handle_WithMockResource_ReturnsAddDeviceMockResourceAndSavesNothing | no | |
| VD-add-10 | any | `--timeout-ms 0` / `-5` / `abc` | error on invalid timeout, nothing saved | AddDeviceCommandHandlerTests.Handle_WithInvalidTimeout_ReturnsAddDeviceInvalidTimeout | no | |
| VD-add-11 | any | ASRL resource + `--baud 19200 --parity even …` | serial settings saved, unspecified ones at 9600 8-N-1 none | AddDeviceSerialOptionsTests (class) | unknown | |
| VD-add-12 | any | `--baud`/`--parity` etc. on a TCPIP resource | refused: serial settings only for ASRL | AddDeviceSerialOptionsTests (class) | unknown | |
| VD-add-13 | any | `--parity weird` / `--data-bits 9` / `--stop-bits 3` | "invalid <field>" error, nothing saved | AddDeviceSerialOptionsTests (class) | unknown | |
| VD-add-14 | any | `--read-termination crlf` on SOCKET | saved, no warning | VisaSerialCommandsTests.A_terminator_on_a_SOCKET_device_is_saved_without_a_warning | no | |
| VD-add-15 | any | terminator on HiSLIP/VXI-11 | saved with a warning that it has no effect | VisaSerialCommandsTests.A_terminator_on_a_HiSLIP_device_is_saved_with_a_warning | no | |
| VD-add-16 | any | `--read-termination xyz` | invalid termination error, nothing saved | — | unknown | |
| VD-add-17 | damaged config.toml (invalid TOML) | `visa add psu1 …` | error that the config is unreadable; damaged file NOT overwritten | AddDeviceCommandHandlerTests.Handle_WhenStoreLoadFails_ReturnsAddDeviceStorageFailure | no | DATA |
| VD-add-18 | config dir not writable | `visa add …` | "configuration storage failed", exit config error, no success message | AddDeviceCommandHandlerTests.Handle_WhenStoreSaveFails_ReturnsAddDeviceStorageFailure | no | UNTRUE |
| VD-add-19 | config written by an older version | `visa add …` | older entries preserved after save (docs silent) | — | unknown | DATA |
| VD-add-20 | two processes at once | `visa add a …` and `visa add b …` concurrently | both a and b present afterwards (docs silent) | TomlConfigStoreConcurrencyTests.A_load_during_saves_always_sees_a_whole_document (whole-file only, not lost update) | unknown | DATA |
| VD-add-21 | device absent / no network | `visa add` | registers without contacting the device | — | unknown | |

### visa remove
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-remove-01 | psu1 exists | `visa remove psu1` | psu1 gone, "removed device psu1", exit 0 | RemoveDeviceCommandHandlerTests.Handle_RemovesExistingDevice | no | |
| VD-remove-02 | no such device | `visa remove nope` | "no device named 'nope'", device-error exit | RemoveDeviceCommandHandlerTests.Handle_WithUnknownDevice_ReturnsRemoveDeviceNotFound | no | |
| VD-remove-03 | any | invalid name | invalid-name error, usage exit | RemoveDeviceCommandHandlerTests.Handle_WithInvalidName_ReturnsRemoveDeviceInvalidName | no | |
| VD-remove-04 | any | `visa remove` (no name) | usage error | — | unknown | |
| VD-remove-05 | psu1 is the `[defaults].device` | `visa remove psu1` | default cleared too | RemoveDeviceCommandHandlerTests.Handle_RemovingDefaultDevice_AlsoClearsDefault | no | |
| VD-remove-06 | psu1 is the session-current device (`visa use psu1`) | `visa remove psu1` then `visa current` | current no longer reports psu1 ("(no current device)" or default) (docs silent) | — | yes | UNTRUE |
| VD-remove-07 | psu1 has a scenario binding | `visa remove psu1` | binding cleared (ADR 0026) | RemoveDeviceCommandHandlerTests.Handle_ClearsTheRemovedDevicesScenarioBindingAndNoOther | no | |
| VD-remove-08 | binding cannot be cleared (state dir not writable) | `visa remove psu1` | told device removed but binding not, with the fix command | RemoveDeviceCommandHandlerTests.Handle_WhenTheBindingCannotBeCleared_ReportsTheRemovedDeviceAndAudits | no | |
| VD-remove-09 | damaged config | `visa remove psu1` | error; file not overwritten | RemoveDeviceCommandHandlerTests.Handle_WhenStoreLoadFails_ReturnsRemoveDeviceStorageFailure | no | DATA |
| VD-remove-10 | damaged state.json | `visa remove psu1` | nothing removed, session error | RemoveDeviceCommandHandlerTests.Handle_WhenTheSessionCannotBeRead_RemovesNothing | no | |
| VD-remove-11 | config not writable | `visa remove psu1` | storage error, binding untouched | RemoveDeviceCommandHandlerTests.Handle_WhenTheConfigSaveFails_LeavesTheBindingAlone | no | |
| VD-remove-12 | psu1 just removed | `visa remove psu1` again | "no device named 'psu1'" | RemoveDeviceCommandHandlerTests.Handle_WithUnknownDevice_ReturnsRemoveDeviceNotFound | no | |
| VD-remove-13 | psu1 used by a server route | `visa remove psu1` | refused or route flagged; never a dangling route silently (glossary: Route invariant "referenced Device exists") | — | unknown | |

### visa list
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-list-01 | first run, no config | `visa list` | says nothing is configured, exit 0 | ListDevicesQueryHandlerTests.Handle_WithEmptyConfig_ReturnsEmptyListing; DeviceListingFormatterTests.FormatHuman_says_so_when_nothing_is_configured | no | |
| VD-list-02 | devices exist | `visa list` | one line per device in insertion order, default marked `*`, serial line and terminators shown | DeviceListingFormatterTests.FormatHuman_marks_the_default_and_writes_one_line_per_device; DeviceListingFormatterTests.FormatHuman_adds_the_serial_line_and_the_terminators_that_are_set | no | |
| VD-list-03 | devices exist | `visa list --json` | valid JSON array + default | DeviceListingFormatterTests.FormatJson_writes_each_device_and_the_default | no | |
| VD-list-04 | empty | `visa list --json` | `[]` and null default | DeviceListingFormatterTests.FormatJson_writes_an_empty_array_and_a_null_default_when_nothing_is_configured | no | |
| VD-list-05 | damaged config | `visa list` | error, non-zero; not "no devices" | ListDevicesQueryHandlerTests.Handle_WhenStoreLoadFails_ReturnsListDevicesStorageFailure | no | UNTRUE |
| VD-list-06 | session-current differs from default | `visa list` | current device distinguishable (docs silent) | — | unknown | |

Skipped: repeating `visa list` cannot change outcome.

### visa use
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-use-01 | psu1 exists | `visa use psu1` | session current = psu1, config untouched, "using device psu1" | SetCurrentDeviceCommandHandlerTests.Handle_WithExistingDevice_UpdatesSessionOnly | no | |
| VD-use-02 | psu1 exists | `visa use psu1 --default` | also `[defaults].device = psu1` in config.toml | SetCurrentDeviceCommandHandlerTests.Handle_WithPersist_AlsoUpdatesConfigDefaults | no | |
| VD-use-03 | scan listed [1] | `visa use 1` (PRD §6.2 index form) | selects the entry with index 1 | — | yes | |
| VD-use-04 | no such device | `visa use nope` | "no device named 'nope'", session unchanged | SetCurrentDeviceCommandHandlerTests.Handle_WithUnknownDevice_ReturnsUnknown | no | |
| VD-use-05 | any | invalid name | invalid-name error | SetCurrentDeviceCommandHandlerTests.Handle_WithInvalidName_ReturnsInvalidNameError | no | |
| VD-use-06 | any | `visa use` (no name) | usage error | — | unknown | |
| VD-use-07 | first run, no config | `visa use psu1` | "no device named" | — | unknown | |
| VD-use-08 | state dir not writable | `visa use psu1 --default` | either both changed or neither; a failure message must not hide that the default was changed | SetCurrentDeviceCommandHandlerTests.Handle_WhenSessionSaveFails_ReturnsSessionFailure (without --default) | yes | UNTRUE |
| VD-use-09 | damaged state.json | `visa use psu1` | session error; does not silently reset bindings | — | unknown | DATA |
| VD-use-10 | damaged config | `visa use psu1` | configuration error | — | unknown | |
| VD-use-11 | two terminals | terminal A `visa use a`, terminal B `visa use b` | last write wins machine-wide (single session, glossary) (docs silent) | — | unknown | |

### visa current
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-current-01 | session current = psu1 | `visa current` | prints psu1 | GetCurrentDeviceQueryHandlerTests.Handle_WhenSessionHasCurrentDevice_ReturnsIt | no | |
| VD-current-02 | no session, default = psu1 | `visa current` | prints psu1 | GetCurrentDeviceQueryHandlerTests.Handle_WhenSessionEmpty_FallsBackToConfigDefault | no | |
| VD-current-03 | first run | `visa current` | "(no current device)", exit 0 | GetCurrentDeviceQueryHandlerTests.Handle_WhenNothingSet_ReturnsNullName | no | |
| VD-current-04 | any | `visa current --json` | `{"current":"psu1"}` or `{"current":null}` | — | unknown | |
| VD-current-05 | damaged state.json | `visa current` | error, config-error exit | GetCurrentDeviceQueryHandlerTests.Handle_WhenSessionLoadFails_ReturnsSessionFailure | no | |
| VD-current-06 | no session pointer, damaged config.toml | `visa current` | error that config is unreadable | — | yes | UNTRUE |
| VD-current-07 | session points at a removed device | `visa current` | does not report the removed device as current | — | yes | UNTRUE |

### visa scan
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-scan-01 | instruments on LAN | `visa scan` | grouped list by host (PRD §6.2 sample) | VisaScanCommandTests.RenderHuman_keeps_the_header_and_children_for_a_multi_path_host | no | |
| VD-scan-02 | nothing found / no network | `visa scan` | says nothing found, exit 0 | VisaScanCommandTests.RenderHuman_reports_an_empty_scan | no | |
| VD-scan-03 | every discovery backend fails | `visa scan` | "scan failed", transport exit | ScanDevicesQueryHandlerTests.Handle_WhenAllScannersFail_PropagatesFailure | no | |
| VD-scan-04 | any | `visa scan --json` | valid JSON on stdout | VisaScanCommandTests.RenderJson_escapes_the_resource_the_idn_and_the_detail | no | |
| VD-scan-05 | found resources | `visa scan --add` | each registered under derived alias; taken aliases skipped; summary | VisaScanCommandTests.DeriveAlias_always_yields_a_registrable_device_name (alias only) | unknown | |
| VD-scan-06 | found resources | `visa scan --add` twice | second run skips all ("Existing names are skipped") | — | unknown | |
| VD-scan-07 | found resources, some adds fail (e.g. config not writable) | `visa scan --add` | non-zero exit, failures reported | — | yes | UNTRUE |
| VD-scan-08 | found resources | `visa scan --json --add` | stdout stays parseable JSON | — | yes | |
| VD-scan-09 | any | `--port 5025 --port 1394` | TCP sweep on those ports | — | unknown | |
| VD-scan-10 | any | `--subnet 192.168.3.0/24` / malformed `--subnet foo` | sweeps that CIDR / usage error | — | unknown | |
| VD-scan-11 | any | `--host 10.0.0.5` | only that host probed | — | unknown | |
| VD-scan-12 | SOCKET instrument | `visa scan --verbose` | IDN shown per endpoint | ScanDevicesQueryHandlerTests.Handle_VerboseAttachesIdnFromSocketProbe | no | |
| VD-scan-13 | serial ports present | `visa scan` | serial ports listed with `asrl add` hint | VisaScanCommandTests.RenderHuman_shows_a_serial_port_with_its_registration_line | no | |
| VD-scan-14 | long sweep running | Ctrl+C | stops promptly, nothing half-registered (docs silent) | — | unknown | DATA |
| VD-scan-15 | any | `--add-timeout-ms -1` | usage error (docs silent) | — | unknown | |

### visa asrl / asrl list / asrl add / asrl remove
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-asrl-01 | any | `visa asrl` (no subcommand) | lists list/add/remove | — | unknown | |
| VD-asrl-02 | none registered | `asrl list` | "(no ASRL boards registered)" | VisaAsrlCommandRenderTests.An_empty_listing_says_so | no | |
| VD-asrl-03 | boards registered, one port unplugged | `asrl list` | each board -> port, absent marked "(not present)" | VisaAsrlCommandRenderTests.Each_board_shows_its_resource_and_port_and_an_absent_port_is_marked | no | |
| VD-asrl-04 | boards registered | `asrl list --json` | `{"boards":[{board,port,present}]}` | VisaAsrlCommandRenderTests.The_json_lists_board_port_and_presence_and_escapes_the_port | no | |
| VD-asrl-05 | port present | `asrl add 1 /dev/ttyUSB0` | saved, "registered ASRL1::INSTR as …" | AsrlBoardCommandsTests.Adding_a_board_for_a_present_port_saves_it | no | |
| VD-asrl-06 | port absent | `asrl add 1 COM9` | saved with warning, exit 0 | VisaSerialCommandsTests.Registering_a_board_for_an_absent_port_warns_and_succeeds | no | |
| VD-asrl-07 | board 1 registered | `asrl add 1 COM4` | refused "remove it first", device exit | VisaSerialCommandsTests.Registering_a_board_that_is_taken_exits_with_the_device_error_code | no | |
| VD-asrl-08 | COM3 is board 1 | `asrl add 2 COM3` | refused, names board 1 | AsrlBoardCommandsTests.Adding_another_name_for_a_registered_port_fails | no | |
| VD-asrl-09 | any | `asrl add -1 COM3` / port `123` | invalid, usage exit | AsrlBoardCommandsTests.Adding_an_invalid_board_fails | no | |
| VD-asrl-10 | any | `asrl add abc COM3` / missing port | parse/usage error | — | unknown | |
| VD-asrl-11 | board registered | `asrl remove 1` | removed | AsrlBoardCommandsTests.Removing_a_registered_board_saves_the_table_without_it | no | |
| VD-asrl-12 | board not registered | `asrl remove 7` | "not registered", device exit | AsrlBoardCommandsTests.Removing_an_unregistered_board_fails | no | |
| VD-asrl-13 | damaged config | `asrl add/remove/list` | error; file not overwritten | — | unknown | DATA |
| VD-asrl-14 | device `ASRL1::INSTR` registered | `asrl remove 1` | warns the device now falls back to VISA runtime (docs silent) | — | unknown | |

### visa status
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-status-01 | psu1 online | `visa status psu1` | online yes, response time, IDN | DefaultDeviceStatusProbeTests.ProbeAsync_returns_online_when_idn_query_succeeds | no | |
| VD-status-02 | psu1 offline / no network | `visa status psu1` | online no, failure reason (not "yes") | DefaultDeviceStatusProbeTests.ProbeAsync_returns_offline_with_message_when_backend_rejects_resolution | no | UNTRUE |
| VD-status-03 | current = psu1 | `visa status` | probes psu1 | — | unknown | |
| VD-status-04 | no current device | `visa status` | "no current device", usage exit | — | unknown | |
| VD-status-05 | any | `visa status nope` | "no device named 'nope'" | — | unknown | |
| VD-status-06 | any | `visa status --json` | valid JSON with online/idn/failure | DeviceStatusFormatterTests.FormatJson_writes_an_online_device_with_its_idn_and_no_failure; DeviceStatusFormatterTests.FormatJson_writes_an_offline_device_with_its_failure_and_no_idn | no | |
| VD-status-07 | slow device | Ctrl+C during probe | stops, non-zero exit (docs silent) | — | unknown | |
| VD-status-08 | damaged config | `visa status psu1` | configuration error | — | unknown | |

### doctor
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-doctor-01 | healthy install | `doctor` | all OK, exit 0 | DoctorQueryHandlerTests.Handle_AllPresent_ReportsAllOk | no | |
| VD-doctor-02 | first run, no config | `doctor` | warning for missing config, exit 0 | DoctorQueryHandlerTests.Handle_MissingConfig_ReportsWarning | no | |
| VD-doctor-03 | no backends registered | `doctor` | ERR line, non-zero exit | DoctorQueryHandlerTests.Handle_NoBackends_ReportsError (handler only) | no | |
| VD-doctor-04 | damaged config | `doctor` | ERR naming the config parse problem, non-zero | — | unknown | UNTRUE |
| VD-doctor-05 | any | `doctor --json` | valid JSON of the checks | — | unknown | |
| VD-doctor-06 | any | `diagnose` | unknown command | DoctorCommandTests.Diagnose_is_no_longer_a_spelling_of_doctor | no | |

### driver list
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-driver-01 | IVI store with drivers | `driver list` | NAME/MODULE PATH table | — | unknown | |
| VD-driver-02 | empty store | `driver list` | "(no IVI drivers found in the store)" | — | unknown | |
| VD-driver-03 | no IVI store (Linux/macOS) | `driver list` | says no store at path, exit 0 | — | unknown | |
| VD-driver-04 | store damaged XML | `driver list` | error, config exit | — | unknown | |
| VD-driver-05 | any | `driver list --json` | JSON array (also when no store: `[]`, docs silent) | — | unknown | |

### logical list
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-logical-01 | store with logical names | `logical list` / `--json` | table / JSON array | — | unknown | |
| VD-logical-02 | no store / empty / damaged | `logical list` | same as VD-driver-02..04 | — | unknown | |

### completion
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-completion-01 | any | `completion bash` / `zsh` / `powershell` (also `pwsh`, any case) | script on stdout, exit 0 | — | unknown | |
| VD-completion-02 | any | `completion fish` | "unknown shell", usage exit | — | unknown | |
| VD-completion-03 | any | `completion` (no shell) | usage error | — | unknown | |
| VD-completion-04 | devices registered, script sourced | TAB after `visa use ` | device names offered | Completion tests (DeviceNameCompleter) | unknown | |

Skipped for completion, driver, logical: repeating and ordering cannot change the outcome.

## Instrument I/O

### visa query
Skipped: JSON vs table (no output option); config dir not writable (query writes no config).

| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VI-query-01 | device psu1 registered and answering | `visa query psu1 "*IDN?"` | response printed on stdout, exit 0 | VisaQueryUserActions.An_explicit_alias_prints_the_response_and_exits_zero; QueryDeviceCommandHandlerTests.Handle_ExplicitDevice_ReturnsResponse (handler only) | no | |
| VI-query-02 | current device set by `visa use` | `visa query "*IDN?"` | query goes to the current device, response printed, exit 0 | VisaQueryUserActions.The_current_device_answers_a_query_with_no_alias; QueryDeviceCommandHandlerTests.Handle_ImplicitCurrentDevice_ReturnsResponse | no | |
| VI-query-03 | no current device (first run, no config) | `visa query "*IDN?"` | error telling the user to run `visa use` or pass an alias; usage exit | QueryDeviceCommandHandlerTests.Handle_NoTarget_ReturnsNoTarget (error kind only, not message) | no | |
| VI-query-04 | any | `visa query` (no args) | usage error naming the missing argument (docs silent) | — | no | |
| VI-query-05 | current device set | `visa query "VOLT 5"` (no `?`) | rejected as not a query; nothing sent (docs silent) | QueryDeviceCommandHandlerTests.Handle_InvalidScpi_ReturnsInvalidScpi | no | |
| VI-query-06 | no device named nope | `visa query nope "*IDN?"` | "no device named 'nope'", device-error exit | QueryDeviceCommandHandlerTests.Handle_UnknownDevice_ReturnsUnknown | no | |
| VI-query-07 | alias with illegal characters | `visa query "bad name!" "*IDN?"` | invalid-name error, usage exit | — | unknown | |
| VI-query-08 | device registered, host unreachable / no network | `visa query psu1 "*IDN?"` | transport error within the device timeout, transport exit code | — | unknown | |
| VI-query-09 | device accepts the connection but never answers | `visa query psu1 "*IDN?"` | returns after the device timeout and says it timed out (docs silent) | QueryDeviceCommandHandlerTests.Handle_BackendTimeout_ReturnsTransportFailure (kind only; message says "transport failure", not timeout) | unknown | UNTRUE |
| VI-query-10 | config file invalid TOML | `visa query psu1 "*IDN?"` | error naming the config problem; config untouched | — | unknown | DATA |
| VI-query-11 | two processes query the same device at once | both run `visa query` | each gets its own response, or the second is told the device is busy (docs silent) | — | unknown | UNTRUE |
| VI-query-12 | query in flight | Ctrl+C | stops, prints "cancelled", cancelled exit code | — | unknown | |

### visa write
Skipped: JSON vs table (no output); config dir not writable.

| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VI-write-01 | psu1 registered and answering | `visa write psu1 "VOLT 5"` | command sent, exit 0, no output | — | no | |
| VI-write-02 | current device set | `visa write "VOLT 5"` | sent to current device, exit 0 | — | no | |
| VI-write-03 | no current device | `visa write "VOLT 5"` | error telling the user how to choose a device; usage exit | — | no | |
| VI-write-04 | any | `visa write` (no args) | usage error | — | no | |
| VI-write-05 | current device set; user meant to address psu1 but forgot the SCPI | `visa write psu1` | error "missing SCPI" (docs silent); nothing sent | — | no | UNTRUE |
| VI-write-06 | unknown alias | `visa write nope "VOLT 5"` | "no device named 'nope'", nothing sent | — | no | |
| VI-write-07 | device unreachable / never answers | `visa write psu1 "VOLT 5"` | transport error, non-zero exit; never reports success | — | unknown | UNTRUE |
| VI-write-08 | damaged config | `visa write psu1 "VOLT 5"` | config error, config untouched | — | unknown | DATA |
| VI-write-09 | write in flight | Ctrl+C | stops, "cancelled", cancelled exit | — | unknown | |

### visa read
Skipped: JSON vs table (no output); config dir not writable.

| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VI-read-01 | a response pending on current device | `visa read` | response printed, exit 0 | — | no | |
| VI-read-02 | response pending on psu1 | `visa read psu1` | response printed, exit 0 | — | no | |
| VI-read-03 | no current device | `visa read` | error saying no current device and how to pick one | — | no | |
| VI-read-04 | nothing pending (device never answers) | `visa read psu1` | returns after the device timeout saying nothing was read / timed out (docs silent) | — | unknown | UNTRUE |
| VI-read-05 | unknown alias | `visa read nope` | "no device named 'nope'" | — | no | |
| VI-read-06 | read repeated after the response was consumed | `visa read` twice | second read times out rather than repeating the old response | — | unknown | UNTRUE |
| VI-read-07 | damaged config | `visa read` | config error | — | unknown | |
| VI-read-08 | read in flight | Ctrl+C | stops, "cancelled" | — | unknown | |

### visa script
Skipped: JSON vs table (no output option).

| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VI-script-01 | valid script, current device set | `visa script run.scpi` | lines executed in order, `!echo` and query output printed, exit 0 | — | no | |
| VI-script-02 | valid script, psu1 registered | `visa script run.scpi --device psu1` | runs against psu1 | — | no | |
| VI-script-03 | file absent | `visa script missing.scpi` | "script file not found", usage exit, nothing sent | — | no | |
| VI-script-04 | path is a directory | `visa script somedir` | error saying the path is not a readable file (docs silent) | — | yes | UNTRUE |
| VI-script-05 | file exists but unreadable (permission denied / locked) | `visa script locked.scpi` | "cannot read" error, usage exit like `visa lint` (docs silent) | — | unknown | |
| VI-script-06 | empty file | `visa script empty.scpi` | nothing sent, exit 0 | — | unknown | |
| VI-script-07 | script with an invalid `!` directive | `visa script bad.scpi` | parse error naming the line; nothing sent | ScpiScriptTests.Parse_rejects_invalid_bang_directive_at_its_line (parser only) | no | |
| VI-script-08 | `!assert` fails mid-script | `visa script` | stops at that line, names pattern, line and actual, non-zero exit | — | no | |
| VI-script-09 | `!values` fails | `visa script` | names slot and response, non-zero exit | ScriptValuesTests.A_response_outside_the_pattern_fails_naming_the_slot_and_the_response | no | |
| VI-script-10 | device stops answering at line N | `visa script` | stops and names line N, transport exit; earlier lines were sent | — | no | |
| VI-script-11 | no current device, no --device | `visa script run.scpi` | error suggesting `visa use` or `--device` | — | no | |
| VI-script-12 | script running (e.g. in `!sleep`) | Ctrl+C | stops at once, prints "cancelled", cancelled exit, device session closed | — | unknown | |
| VI-script-13 | no args | `visa script` | usage error | — | no | |
| VI-script-14 | damaged config | `visa script run.scpi` | config error, nothing sent | — | unknown | |

### visa monitor
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VI-monitor-01 | current device answering | `visa monitor "MEAS:VOLT?"` | one timestamped line per second until Ctrl+C | — | no | |
| VI-monitor-02 | as above | `--count 3` | exactly 3 samples, exit 0 | — | no | |
| VI-monitor-03 | as above | `--count 0` | no samples, or usage error (docs silent) | — | yes | UNTRUE |
| VI-monitor-04 | as above | `--count -1` | usage error (docs silent) | — | yes | |
| VI-monitor-05 | as above | `--interval 0` / negative | "--interval must be positive", usage exit | — | no | |
| VI-monitor-06 | as above | `--interval abc` | parse error | — | no | |
| VI-monitor-07 | as above | `--json` | one JSON object per sample on stdout | — | no | |
| VI-monitor-08 | as above | `visa monitor "VOLT 5"` (no `?`) | invalid query error; nothing sent | — | no | |
| VI-monitor-09 | running, waiting between samples | Ctrl+C | stops, samples already printed remain, exit 0 or cancelled code (docs silent) | — | no | |
| VI-monitor-10 | running, query in flight | Ctrl+C | stops as cancelled, not reported as a transport failure | — | unknown | UNTRUE |
| VI-monitor-11 | device stops answering mid-run | — | error names the timeout, transport exit, prior samples kept | — | unknown | |
| VI-monitor-12 | no current device | `visa monitor "*IDN?"` | error suggesting `visa use` or `--device` | — | no | |
| VI-monitor-13 | unknown --device | `--device nope` | "no device named 'nope'" | — | no | |
| VI-monitor-14 | damaged config | `visa monitor` | config error | — | unknown | |
| VI-monitor-15 | no args | `visa monitor` | usage error | — | no | |

### visa watch
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VI-watch-01 | devices registered | `visa watch` | live table of every device, refreshed each second until Ctrl+C | — | no | |
| VI-watch-02 | no devices registered (first run) | `visa watch` | "no devices registered to watch" | WatchDevicesCommandHandlerTests.HandleAsync_returns_WatchNoDevices_when_config_has_no_devices | no | |
| VI-watch-03 | one alias unknown | `visa watch psu1 nope` | "no device named 'nope'" | WatchDevicesCommandHandlerTests.HandleAsync_returns_WatchUnknownDevice_for_missing_alias | no | |
| VI-watch-04 | named subset | `visa watch psu1` | only psu1 probed | WatchDevicesCommandHandlerTests.HandleAsync_explicit_names_only_probe_subset | no | |
| VI-watch-05 | any | `-i 0` | interval must be positive | WatchDevicesCommandHandlerTests.HandleAsync_invalid_interval_is_rejected | no | |
| VI-watch-06 | any | `-n 3` | exactly 3 ticks | WatchDevicesCommandHandlerTests.HandleAsync_emits_one_tick_per_iteration_up_to_MaxIterations | no | |
| VI-watch-07 | any | `-n 0` / negative | no ticks or usage error (docs silent) | — | unknown | |
| VI-watch-08 | any | `--json --plain` | mutually exclusive usage error | — | no | |
| VI-watch-09 | any | `--json` | one NDJSON object per tick | — | no | |
| VI-watch-10 | any | `--plain` | ANSI-free snapshots | — | no | |
| VI-watch-11 | one device unreachable / never answers | `visa watch` | that row shows down/timeout; others keep updating | — | unknown | UNTRUE |
| VI-watch-12 | running | Ctrl+C | stops, terminal restored, exit 0 | WatchDevicesCommandHandlerTests.HandleAsync_returns_success_on_cancellation_without_throwing (handler only) | no | |
| VI-watch-13 | damaged config | `visa watch` | config error | — | unknown | |

### visa lint
Skipped: device/network/config states (lint touches no device and no config).

| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VI-lint-01 | clean script | `visa lint ok.scpi` | "<path>: no findings", exit 0 | VisaLintCommandRenderTests.RenderPlain_emits_no_findings_line_for_empty_input (render only) | no | |
| VI-lint-02 | script with unknown root | `visa lint x.scpi` | warning with path:line, exit 0 | DefaultScriptLinterTests.LintAsync_flags_unknown_root_with_warning; VisaLintCommandRenderTests.RenderPlain_includes_path_line_severity_message_and_snippet | no | |
| VI-lint-03 | as above | `--json` | JSON array on stdout | VisaLintCommandRenderTests.RenderJson_emits_a_parseable_array_with_normalised_keys | no | |
| VI-lint-04 | clean script | `--json` | `[]` | — | unknown | |
| VI-lint-05 | file absent | `visa lint missing.scpi` | "cannot read" error, usage exit | — | no | |
| VI-lint-06 | file unreadable | `visa lint locked.scpi` | "cannot read" error, usage exit | — | no | |
| VI-lint-07 | empty file | `visa lint empty.scpi` | no findings, exit 0 | DefaultScriptLinterTests.LintAsync_returns_no_findings_for_empty_script | no | |
| VI-lint-08 | invalid directive | `visa lint bad.scpi` | parse error naming the line, usage exit | — | no | |
| VI-lint-09 | no args | `visa lint` | usage error | — | no | |

## Mock

### mock scenario list
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-slist-01 | first run, no scenarios dir | `mock scenario list` | prints `(no scenarios)`, exit 0 (docs silent on text) | — | no | |
| MK-slist-02 | two scenarios exist | `mock scenario list` | one name per line, sorted, exit 0 | — | no | |
| MK-slist-03 | two scenarios exist | `mock scenario list --json` | `{"scenarios":[...]}` parseable JSON, exit 0 | — | no | |
| MK-slist-04 | no scenarios | `mock scenario list --json` | `{"scenarios":[]}` not null, exit 0 | — | no | |
| MK-slist-05 | a scenario file is damaged TOML | `mock scenario list` | the scenario still listed by name (list reads names only); damage shown at `show` (docs silent) | — | no | |
| MK-slist-06 | a file in the dir has a stem that is not a valid name | `mock scenario list` | that file is not listed and nothing fails (docs silent) | — | no | |
| MK-slist-07 | scenarios dir not readable | `mock scenario list` | error naming storage failure, non-zero exit | — | no | |
Skipped: table vs JSON on error paths cannot differ (error goes to stderr in both).

### mock scenario create
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-screate-01 | first run, no dir | `create demo` | dir created lazily (ADR 0026 §2), `created scenario demo`, exit 0; `show demo` has scene `default`, no rules | CreateScenarioCommandHandlerTests.Create_without_initial_uses_synthetic_default_scene | no | |
| MK-screate-02 | none | `create demo --initial idle` | only scene `idle`, initial = idle | CreateScenarioCommandHandlerTests.Create_with_initial_uses_named_scene_as_only_scene | no | |
| MK-screate-03 | none | `create demo --idn "A,B,C,D" --initial idle` | both stored | CreateScenarioCommandHandlerTests.Create_with_initial_and_idn_preserves_both | no | |
| MK-screate-04 | none | `create demo --unmatched fail` | policy stored; `show` prints `unmatched: fail` | CreateScenarioCommandHandlerTests.Create_stores_the_unmatched_policy | no | |
| MK-screate-05 | none | `create demo --unmatched maybe` | parse error listing `echo`/`fail`, nothing written | — | no | |
| MK-screate-06 | none | `create "bad name!"` | `error: invalid scenario name`, usage exit, nothing written | — | no | |
| MK-screate-07 | none | `create demo --initial "bad!"` | invalid initial scene error, nothing written | CreateScenarioCommandHandlerTests.Create_with_invalid_initial_scene_name_fails_specifically | no | |
| MK-screate-08 | `demo` exists with rules | `create demo` (repeat) | refused `already exists`; existing rules untouched | — | no | DATA |
| MK-screate-09 | none | `create` (no args) | usage error: name required | — | no | |
| MK-screate-10 | scenarios dir not writable | `create demo` | `scenario storage failed`, non-zero exit | — | no | |

### mock scenario remove
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-sremove-01 | `demo` exists, unbound | `remove demo` | file gone, `removed scenario demo`, exit 0 | — (ConfigMutatedWiringTests asserts audit only) | no | |
| MK-sremove-02 | `demo` absent | `remove demo` | `scenario 'demo' not found`, non-zero | — | no | |
| MK-sremove-03 | `demo` removed once | `remove demo` again | not found, non-zero | — | no | |
| MK-sremove-04 | invalid name | `remove "bad!"` | invalid name, usage exit | — | no | |
| MK-sremove-05 | `demo` bound to device `psu1` via `activate` | `remove demo` | refused while active (ADR 0026 §9 `ActiveScenarioRefuses`); file and binding kept | — | yes | DATA, UNTRUE |
| MK-sremove-06 | `demo` served by `mock serve` (device `MOCK::INSTR` bound to it) | `remove demo` | refused, naming the binding / the `mock unserve` to run first (ADR 0026 §9) | — | yes | DATA, UNTRUE |
| MK-sremove-07 | `demo` file damaged TOML | `remove demo` | removed (user can delete a broken scenario) (docs silent) | — | no | |
| MK-sremove-08 | dir not writable | `remove demo` | storage failure, file kept, non-zero | — | no | |
| MK-sremove-09 | none | `remove` (no args) | usage error | — | no | |

### mock scenario show
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-sshow-01 | multi-scene scenario with transitions and srq | `show demo` | name, initial, idn, each scene with numbered rules, `-> [scene]`, `(srq 0xNN)` | MockRuleCommandSrqTests.Show_renders_the_status_byte_a_rule_raises (srq only) | no | |
| MK-sshow-02 | scenario with no rules | `show demo` | `(no rules)` under the scene | — | no | |
| MK-sshow-03 | `demo` absent | `show demo` | not found, non-zero | — | no | |
| MK-sshow-04 | `demo` file is invalid TOML | `show demo` | error that says the file is damaged and where (docs silent); prints only `scenario storage failed` | — | unknown | |
| MK-sshow-05 | v0.1.x flat-format file | `show demo` | loads as single `default` scene (ADR 0026 §15) | TomlScenarioParserTests.V0_1_flat_TOML_loads_as_single_default_scene | no | |
| MK-sshow-06 | file names an initial scene it lacks | `show demo` | parse failure, non-zero | TomlScenarioParserTests.Invalid_initial_scene_reference_surfaces_a_parse_failure | no | |
| MK-sshow-07 | none | `show` (no args) | usage error | — | no | |
Skipped: no `--json` on show, so table/JSON does not apply.

### mock scenario activate
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-sact-01 | `demo` exists, current device `psu1` (`visa use`) | `activate demo` | binds psu1→demo, `activated scenario demo`, exit 0 | — | no | |
| MK-sact-02 | `demo` exists, device `dmm0` registered | `activate demo --for dmm0` | binds dmm0→demo | — | no | |
| MK-sact-03 | no current device | `activate demo` | `no device selected. pass --for ...`, usage exit (ADR 0026 §16) | — | no | |
| MK-sact-04 | `demo` absent | `activate demo --for psu1` | not found, binding unchanged | — | no | |
| MK-sact-05 | `--for` names no registered device | `activate demo --for ghost` | refused: no device named `ghost` (docs silent); binding not written | — | unknown | UNTRUE |
| MK-sact-06 | `--for "bad!"` | activate | invalid device name, usage exit | — | no | |
| MK-sact-07 | psu1 already bound to `other` | `activate demo --for psu1` | binding replaced by demo | — | no | |
| MK-sact-08 | gateway serving psu1 | `activate demo --for psu1` | next request on open connection answers from demo (ADR 0026 §17) | SessionScenarioBindingRefresherTests.ChangedBinding_ReActivatesToNewScenario | no | |
| MK-sact-09 | session file damaged JSON | `activate demo --for psu1` | `scenario / session storage failed`, non-zero, session file not overwritten | — | unknown | DATA |
| MK-sact-10 | older session with legacy `active_scenario` | `activate demo` | legacy promoted, new binding added (ADR 0026 §16) | — | unknown | |
| MK-sact-11 | `demo` file damaged | `activate demo --for psu1` | refused because scenario cannot load (docs silent); activate only checks existence | — | unknown | UNTRUE |

### mock scenario deactivate
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-sdeact-01 | psu1 bound, current device psu1 | `deactivate` | binding cleared, `scenario deactivated` | FakeBackendScenarioTests.DeactivateScenario_RestoresDefaultBehavior (backend side only) | no | |
| MK-sdeact-02 | dmm0 bound | `deactivate --for dmm0` | only dmm0 cleared | — | no | |
| MK-sdeact-03 | nothing bound | `deactivate --for psu1` (repeat) | success no-op | — | no | |
| MK-sdeact-04 | no current device | `deactivate` | no device selected, usage exit | — | no | |
| MK-sdeact-05 | gateway serving psu1 | `deactivate --for psu1` | gateway stops using mock on next request | SessionScenarioBindingRefresherTests.NoBindingInSession_DeactivatesExistingBinding | no | |
| MK-sdeact-06 | session damaged | `deactivate` | storage failure, non-zero | — | no | |

### mock scenario list-active
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-slact-01 | no bindings | `list-active` | `(no active scenarios)`, exit 0 | — | no | |
| MK-slact-02 | two bindings, one is current device | `list-active` | `dev -> scn`, current marked `*` | — | no | |
| MK-slact-03 | two bindings | `list-active --json` | `{"bindings":[{device,scenario}...]}` | — | no | |
| MK-slact-04 | binding names a scenario since removed | `list-active` | binding shown and flagged as missing scenario (docs silent) | — | unknown | UNTRUE |
| MK-slact-05 | session damaged | `list-active` | storage failure, non-zero | — | no | |

### mock scenario record
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-srec-01 | device psu1 current, script with 2 queries 1 write | `record demo --from-script s.scpi` | 3 rules appended (queries as respond, write as ack) (ADR 0027 §4); count printed | — | no | |
| MK-srec-02 | script path missing | `record demo --from-script nope` | `script file not found`, usage exit, scenario untouched | — | no | |
| MK-srec-03 | no `--from-script` | `record demo` | parse error: option required | — | no | |
| MK-srec-04 | script syntax error | record | parse error with location, nothing recorded | — | no | |
| MK-srec-05 | no current device, no default | `record demo --from-script s` | `no current device. Use visa use ...`, usage exit | — | no | |
| MK-srec-06 | `--device ghost` | record | `no device named 'ghost'` | — | no | |
| MK-srec-07 | psu1 has an active scenario binding (playback) | record into demo on psu1 | refused: recording and playback are mutually exclusive (ADR 0027 §4) | — | yes | UNTRUE |
| MK-srec-08 | `demo` does not exist | record | scenario created and filled | — | no | |
| MK-srec-09 | `demo` already has rules | record again | (docs silent) user told rules are appended, not replaced | — | unknown | DATA |
| MK-srec-10 | long script | Ctrl+C mid-run | (docs silent) scenario left as before, or the partial count reported | — | unknown | DATA, UNTRUE |
| MK-srec-11 | transport fails on 3rd directive | record | transport error; rules already recorded are reported or rolled back (docs silent) | — | unknown | UNTRUE |
| MK-srec-12 | success | record | message counts rules (ADR 0026 §15 terms), not "scene(s)" | — | yes | UNTRUE |
| MK-srec-13 | `demo` file damaged | record | storage failure, damaged file not overwritten | — | no | DATA |
| MK-srec-14 | two `record` into same scenario at once | record ×2 | unsupported (ADR 0027 §4); user expects refusal, not lost rules (docs silent) | — | unknown | DATA |

### mock scenario import
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-simp-01 | capture of one device | `import cap.ndjson --name demo` | `imported 'demo' with N scene(s) for device 'x'` | ImportScenarioFromTrafficCommandHandlerTests.HandleAsync_happy_path_persists_scenario_with_supplied_name | no | |
| MK-simp-02 | capture spans two devices | import without `--device` | refused naming the devices, rerun with --device | TrafficScenarioConverterTests.Convert_returns_MultipleDevices_when_unfiltered_capture_spans_two_devices | no | |
| MK-simp-03 | two devices | `--device a` | only device a's events | TrafficScenarioConverterTests.Convert_with_deviceFilter_only_includes_matching_events | no | |
| MK-simp-04 | `--device` matches nothing | import | `no Write/Query events for device` | TrafficScenarioConverterTests.Convert_returns_NoScenes_when_filter_excludes_everything | no | |
| MK-simp-05 | path missing/unreadable | import | `cannot read capture`, usage exit, nothing stored | ImportScenarioFromTrafficCommandHandlerTests.HandleAsync_reader_io_failure_collapses_to_ImportTrafficIoFailure | no | |
| MK-simp-06 | invalid `--name` | import | invalid scenario name | ImportScenarioFromTrafficCommandHandlerTests.HandleAsync_invalid_scenario_name_surfaces_specifically | no | |
| MK-simp-07 | `demo` exists | import without `--force` | refused, existing scenario untouched, message says use --force (docs silent on text) | — | no | DATA |
| MK-simp-08 | `demo` exists | import `--force` | existing replaced | — | no | |
| MK-simp-09 | `demo` exists and is bound/served | import `--force` | replaced; serving gateway answers from new content on next connection (docs silent) | — | unknown | |
| MK-simp-10 | capture with malformed lines | import | malformed lines reported or refused (docs silent) | — | unknown | UNTRUE |
| MK-simp-11 | capture only failed events / Open/Close | import | `no replayable Write/Query events` | TrafficScenarioConverterTests.Convert_skips_failed_events | no | |
| MK-simp-12 | no `--name` | import | parse error: option required | — | no | |

### mock scene add
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-scadd-01 | `demo` exists | `scene add demo armed` | scene added empty | — (audit only) | no | |
| MK-scadd-02 | scene exists | `scene add demo armed` again | refused already exists, rules kept | — | no | DATA |
| MK-scadd-03 | scenario absent | `scene add ghost armed` | scenario not found | — | no | |
| MK-scadd-04 | invalid scene name | `scene add demo "bad!"` | invalid scene name | — | no | |
| MK-scadd-05 | scenario file damaged | scene add | storage failure, file not overwritten | — | no | DATA |
| MK-scadd-06 | none | `scene add demo` (one arg) | usage error | — | no | |

### mock scene remove
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-scrm-01 | non-initial scene `armed` | `scene remove demo armed` | removed | — (audit only) | no | |
| MK-scrm-02 | initial scene | `scene remove demo idle` | refused (initial) | — | no | |
| MK-scrm-03 | scene absent | `scene remove demo ghost` | not found | — | no | |
| MK-scrm-04 | another rule has `--transition-to armed` | `scene remove demo armed` | refused or warned: a rule still transitions there (rule add docs: target must exist) | — | yes | UNTRUE |
| MK-scrm-05 | scenario absent | scene remove | scenario not found | — | no | |

### mock rule add
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-radd-01 | `demo` exists | `rule add demo --match "MEAS?" --respond 1.0` | appended to initial scene | — | no | |
| MK-radd-02 | | `--in armed` existing | appended to armed | — | no | |
| MK-radd-03 | `--in ghost` | rule add | `scene 'ghost' not found (use scene add first)` | — | no | |
| MK-radd-04 | | none of / two of --respond --ack --fail | `specify exactly one of` | — | no | |
| MK-radd-05 | | no `--match` | parse error required | — | no | |
| MK-radd-06 | | `--srq 0x60` / `96` | stored | MockRuleCommandSrqTests.Srq_option_accepts_decimal_and_hex | no | |
| MK-radd-07 | | `--srq 300` | refused, nothing written | MockRuleCommandSrqTests.Srq_out_of_range_is_refused_and_nothing_is_written | no | |
| MK-radd-08 | scene `ghost` absent | `--transition-to ghost` | refused: target scene must exist (cli-reference) | — | yes | UNTRUE |
| MK-radd-09 | | `--fail bogus` | refused: only transport_timeout / transport_disconnected (cli-reference) | — | unknown | UNTRUE |
| MK-radd-10 | scenario absent | rule add | scenario not found | — | no | |
| MK-radd-11 | same --match added twice | rule add ×2 | (docs silent) warned that the second shadows/duplicates | — | unknown | |
| MK-radd-12 | file damaged | rule add | storage failure, file not overwritten | — | no | DATA |

### mock rule remove
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-rrm-01 | 2 rules in initial scene | `rule remove demo 1` | first removed, second becomes 1 | — (audit only) | no | |
| MK-rrm-02 | | index 0 / 3 / -1 | `out of range (1..2)` | — | no | |
| MK-rrm-03 | | index `abc` | parse error | — | no | |
| MK-rrm-04 | `--in ghost` | rule remove | scene not found | — | no | |
| MK-rrm-05 | scenario absent | rule remove | not found | — | no | |

### mock received
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-recv-01 | capture with writes for psu1 | `received psu1` | last write, exit 0 | MockReceivedWritesCommandRenderTests.Default_prints_only_the_last_write_and_succeeds | no | |
| MK-recv-02 | | `--all` | every write oldest first | MockReceivedWritesCommandRenderTests.All_prints_every_write_in_order | no | |
| MK-recv-03 | no matching write | `received psu1` | nothing, non-zero | MockReceivedWritesCommandRenderTests.Empty_writes_nothing_and_returns_nonzero | no | |
| MK-recv-04 | | `--count` at 0 | prints 0, exit 0 | MockReceivedWritesCommandRenderTests.Count_prints_the_number_and_succeeds_even_at_zero | no | |
| MK-recv-05 | | `--match :VOLT` / `--exact ":VOLT 24.000"` | substring / exact filter | MockReceivedWritesQueryHandlerTests.Exact_filter_matches_only_the_full_scpi | no | |
| MK-recv-06 | | `--match` and `--exact` together | refused | — | unknown | |
| MK-recv-07 | | `--json` (default/all/empty/count) | parseable array / count object | MockReceivedWritesCommandRenderTests.Json_all_emits_a_parseable_array | no | |
| MK-recv-08 | no IVICLI_CAPTURE, no `--capture` | received | error saying no capture configured | — | unknown | |
| MK-recv-09 | capture unreadable | received | io failure | MockReceivedWritesQueryHandlerTests.Unreadable_capture_surfaces_an_io_failure | no | |
| MK-recv-10 | invalid alias | received | refused | MockReceivedWritesQueryHandlerTests.Invalid_device_alias_is_rejected | no | |
| MK-recv-11 | writes for other devices | received psu1 | not reported | MockReceivedWritesCaptureRoundTripTests.Writes_for_other_devices_are_not_reported | no | |

### mock serve
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-serve-01 | `demo` exists, fresh config | `serve demo --type socket` | registers device/binding/server/route, prints resource, runs foreground | ServeMockCommandHandlerTests.A_first_run_registers_a_bound_mock_device_a_server_and_its_route | no | |
| MK-serve-02 | | each type without --port | default ports 5025/4880/1024/3240 | ServeMockCommandHandlerTests.Each_type_takes_its_default_port_and_endpoint | no | |
| MK-serve-03 | | no `--type` | parse error | MockServeCommandTests.Serve_requires_a_type | no | |
| MK-serve-04 | | `--type foo` / `--profile foo` | refused | ServeMockCommandHandlerTests.A_type_other_than_the_four_is_refused | no | |
| MK-serve-05 | scenario absent | serve | refused, nothing registered (ADR 0056 §1) | ServeMockCommandHandlerTests.A_scenario_that_does_not_exist_is_refused | no | |
| MK-serve-06 | `--alias` names a real device | serve | refused by name, nothing changed (§3) | ServeMockCommandHandlerTests.A_device_with_a_transport_is_refused_by_name | no | DATA |
| MK-serve-07 | same alias bound to other scenario | serve | refused | ServeMockCommandHandlerTests.A_mock_device_bound_to_another_scenario_is_refused | no | |
| MK-serve-08 | server with that name differs in port | serve | refused | ServeMockCommandHandlerTests.A_server_that_differs_in_type_bind_or_port_is_refused | no | |
| MK-serve-09 | server already running | serve again | refused, record kept (§6) | ServeMockCommandHandlerTests.A_server_whose_recorded_process_runs_is_refused_and_its_record_kept | no | UNTRUE |
| MK-serve-10 | stopped earlier | serve again | reuses all entries, changes nothing | ServeMockCommandHandlerTests.A_second_run_reuses_every_entry_and_changes_nothing | no | |
| MK-serve-11 | after `deactivate` | serve again | binds again (ADR 0056 Consequences) | ServeMockCommandHandlerTests.An_unbound_mock_device_is_bound_again | no | |
| MK-serve-12 | running | Ctrl+C | server stops, entries kept for `unserve`/rerun, exit 0 | StartServerLifecycleAuditTests.Cancelled_run_emits_start_then_stop (audit only) | unknown | |
| MK-serve-13 | port already in use | serve | bind error, no stale "running" record | — | unknown | UNTRUE |
| MK-serve-14 | `--alias ivi-management-api` | serve | refused | ServeMockCommandHandlerTests.The_management_api_name_is_refused | no | |
| MK-serve-15 | session save fails | serve | error; entries remain registered (as pinned) | ServeMockCommandHandlerTests.A_failed_session_save_leaves_the_entries_registered | no | |

### mock unserve
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-unserve-01 | served then stopped | `unserve mock-socket-5025` | device, binding, server, route removed; scenario kept | UnserveMockCommandHandlerTests.It_removes_the_device_its_binding_the_server_and_its_route | no | |
| MK-unserve-02 | name unknown | unserve | refused | UnserveMockCommandHandlerTests.A_name_with_no_device_is_refused | no | |
| MK-unserve-03 | device has a real transport | unserve | refused | UnserveMockCommandHandlerTests.A_device_with_a_transport_is_refused | no | DATA |
| MK-unserve-04 | server running | unserve | refused, record kept | UnserveMockCommandHandlerTests.A_running_server_is_refused_and_its_record_kept | no | |
| MK-unserve-05 | server has extra route | unserve | refused, left to `server` | UnserveMockCommandHandlerTests.A_server_with_two_routes_is_refused | no | DATA |
| MK-unserve-06 | already unserved | unserve again | refused: no device | UnserveMockCommandHandlerTests.A_name_with_no_device_is_refused | no | |
| MK-unserve-07 | default device was the mock | unserve | default cleared | UnserveMockCommandHandlerTests.The_default_device_is_cleared_when_it_named_the_device | no | |
| MK-unserve-08 | none | `unserve` (no args) | usage error | MockUnserveCommandTests.Unserve_takes_one_name | no | |

## Gateway servers

### server list
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-list-01 | no config file (first run) | `server list` | says no servers are configured, exit 0 (docs silent) | — | unknown | |
| SV-list-02 | two servers configured | `server list` | one line per server with name, type, bind:port | — | unknown | |
| SV-list-03 | config.toml is invalid TOML | `server list` | error naming the config as unreadable, non-zero exit; file untouched | — | unknown | DATA |
| SV-list-04 | config from an older version (no servers table) | `server list` | treated as no servers, exit 0 (docs silent) | — | unknown | |

Skipped: extra args/flags (parser rejects); JSON output (no --json on this command).

### server add
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-add-01 | no config | `server add gw --type socket` | server saved with bind 127.0.0.1, port 5025; "added server gw" | ServerCommandAddTests.Omitting_the_port_uses_the_type_default (port only) | no | |
| SV-add-02 | no config | `server add gw --type hislip` / `--type usbip` | port 4880 / 3240 | ServerCommandAddTests.Omitting_the_port_uses_the_type_default | no | |
| SV-add-03 | no config | `server add gw --type vxi11` (no --port) | saved with the type's usual port (portmapper 111) or a clear "--port required" (docs silent: defaults list omits vxi11) | — | yes | |
| SV-add-04 | no config | `server add gw --type local` (no --port) | saved; port irrelevant for local (docs silent) | — | yes | |
| SV-add-05 | any | `server add gw` (no --type) | usage error: --type required | — | unknown | |
| SV-add-06 | any | `server add gw --type ftp` | error "unknown server type", nothing written | — | unknown | |
| SV-add-07 | any | `server add gw --type socket --port 70000` / `--port 0` / `--port abc` | error invalid port, nothing written | — | unknown | |
| SV-add-08 | any | `server add gw --type socket --bind not-an-ip` | error invalid bind, nothing written | — | unknown | |
| SV-add-09 | any | `server add "bad name!" --type socket` | error invalid server name | — | unknown | |
| SV-add-10 | gw exists | `server add gw --type socket` again | error "already exists", existing entry unchanged | — | unknown | DATA |
| SV-add-11 | gw1 on 127.0.0.1:5025 exists | `server add gw2 --type socket` (same port) | warning or refusal that the port collides (docs silent) | — | unknown | |
| SV-add-12 | config dir not writable | `server add gw --type socket` | error config storage failed, non-zero; no "added" message | — | unknown | UNTRUE |
| SV-add-13 | config is invalid TOML | `server add ...` | error; damaged file not overwritten | — | unknown | DATA |
| SV-add-14 | any | `server add` (no args) | usage error naming missing name/--type | — | unknown | |

### server remove
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-remove-01 | gw exists, no routes | `server remove gw` | removed; "removed server gw" | ConfigMutatedWiringTests (audit only) | unknown | |
| SV-remove-02 | gw has routes | `server remove gw` | server and its routes removed (docs: cascades routes) | — | unknown | DATA |
| SV-remove-03 | gw is running (`server start gw` in another terminal) | `server remove gw` | refused or warned "server is running; stop it first" (docs silent) | — | yes | UNTRUE |
| SV-remove-04 | no gw | `server remove gw` | error "no such server", non-zero | — | unknown | |
| SV-remove-05 | gw removed already | `server remove gw` again | error "no such server" | — | unknown | |
| SV-remove-06 | config not writable / invalid | `server remove gw` | error; no "removed" message; file untouched | — | unknown | UNTRUE |
| SV-remove-07 | any | `server remove` (no args) | usage error | — | unknown | |

### server route list
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-rlist-01 | no routes | `server route list` | says none | ServerRouteCommandRenderTests.An_empty_listing_says_so | no | |
| SV-rlist-02 | routes exist (usbtmc and cdc-acm) | `server route list` | server, endpoint, device, and profile where not default | ServerRouteCommandRenderTests.A_mixed_listing_marks_only_the_route_that_chose | no | |
| SV-rlist-03 | config invalid | `server route list` | error, non-zero | — | unknown | |

### server route add
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-radd-01 | server gw, device dmm | `server route add gw hislip0 dmm` | route saved with profile usbtmc | ServerRouteCommandProfileTests.Adding_a_route_without_the_option_exports_the_instrument_profile | no | |
| SV-radd-02 | usbip server | `... --profile cdc-acm` | route saved with cdc-acm | ServerRouteCommandProfileTests.Adding_a_route_with_the_serial_profile_records_it | no | |
| SV-radd-03 | any | `--profile foo` | refused, nothing written | ServerRouteCommandProfileTests.An_unknown_profile_is_refused_and_nothing_is_written | no | |
| SV-radd-04 | no server gw | `server route add gw hislip0 dmm` | error server missing, nothing written | — | unknown | |
| SV-radd-05 | no device dmm | `server route add gw hislip0 dmm` | error device missing, nothing written | — | unknown | |
| SV-radd-06 | route gw/hislip0 exists | add same endpoint again | error duplicate; existing route unchanged | — | unknown | DATA |
| SV-radd-07 | any | malformed endpoint / device name | error naming the bad argument | — | unknown | |
| SV-radd-08 | gw is running | `server route add ...` | told the running server does not pick it up until restart (docs silent) | — | unknown | UNTRUE |
| SV-radd-09 | any | fewer than 3 args | usage error | — | unknown | |

### server route remove
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-rrm-01 | route gw/hislip0 | `server route remove gw hislip0` | removed | ConfigMutatedWiringTests (audit only) | unknown | |
| SV-rrm-02 | no such route | same | error not found, non-zero | — | unknown | |
| SV-rrm-03 | malformed endpoint | same | error invalid endpoint | — | unknown | |
| SV-rrm-04 | config not writable | same | error; no success message | — | unknown | UNTRUE |

### server start
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-start-01 | gw configured on 127.0.0.1, port free | `server start gw` | listens in foreground; `status` shows running pid | — | unknown | |
| SV-start-02 | gw running | Ctrl+C | stops, PID file removed, exit 0; audit start→stop | StartServerLifecycleAuditTests.Cancelled_run_emits_start_then_stop (audit only) | unknown | |
| SV-start-03 | port already in use by another program | `server start gw` | error "port in use" naming the port, non-zero, no PID file left | StartServerLifecycleAuditTests.Failed_run_emits_start_then_crashed (audit only) | unknown | |
| SV-start-04 | gw already running in another terminal | `server start gw` again | refused "already running (pid N)"; first instance and its PID file kept | — | yes | UNTRUE |
| SV-start-05 | no gw | `server start gw` | error "no such server" | — | unknown | |
| SV-start-06 | any | `server start "bad!"` | error invalid name | — | unknown | |
| SV-start-07 | stale PID file from crash | `server start gw` | starts, replaces stale PID file | — | unknown | |
| SV-start-08 | config invalid | `server start gw` | config error, non-zero | — | unknown | |
| SV-start-09 | gw has no routes | `server start gw` | starts, or warns nothing is routed (docs silent) | — | unknown | |
| SV-start-10 | any | `server start` (no args) | usage error | — | unknown | |

### server stop
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-stop-01 | gw running | `server stop gw` | process ends, "stopped server gw (pid N)", status then stopped | StopServerCommandHandlerTests.HandleAsync_returns_entry_when_server_running (handler only) | unknown | |
| SV-stop-02 | gw not running, no PID file | `server stop gw` | error "not running", non-zero | StopServerCommandHandlerTests.HandleAsync_fails_with_NotRunning_when_no_pid_file | no | |
| SV-stop-03 | no gw in config | `server stop gw` | error "no such server" | StopServerCommandHandlerTests.HandleAsync_fails_with_Unknown_when_server_absent_from_config | no | |
| SV-stop-04 | stale PID file after crash, PID dead | `server stop gw` | stale file cleared; told it was not running | — | unknown | |
| SV-stop-05 | stale PID file after crash, PID reused by an unrelated process | `server stop gw` | unrelated process left alone; stale file cleared; told it was not running | — | yes | DATA, UNTRUE |
| SV-stop-06 | gw running, then `server remove gw` | `server stop gw` | stops the still-running process | — | yes | UNTRUE |
| SV-stop-07 | invalid name | `server stop "bad!"` | error invalid name | StopServerCommandHandlerTests.HandleAsync_fails_with_InvalidName_when_name_is_garbage | no | |
| SV-stop-08 | gw started twice (SV-start-04) | `server stop gw` | stops the running instance | — | yes | UNTRUE |

### server status
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-status-01 | no config | `server status` | servers (none), routes (none) | — | unknown | |
| SV-status-02 | gw running | `server status` | gw [running pid N] | — | unknown | |
| SV-status-03 | gw stopped | `server status` | gw [stopped] | — | unknown | |
| SV-status-04 | stale PID, process dead | `server status` | gw marked stale / not running | — | unknown | |
| SV-status-05 | stale PID reused by unrelated process | `server status` | gw not running | — | yes | UNTRUE |
| SV-status-06 | first instance running, second `start` failed on port | `server status` | gw [running pid of first] | — | yes | UNTRUE |
| SV-status-07 | config invalid | `server status` | config error, non-zero | — | unknown | |

### server log
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-log-01 | gw has a log file | `server log gw` | last 50 lines, exit 0 | — | unknown | |
| SV-log-02 | gw running | `server log gw -f`, then Ctrl+C | follows new lines; Ctrl+C exits cleanly | — | unknown | |
| SV-log-03 | gw never started, log dir exists | `server log gw` | error "no log file for server gw" | — | unknown | |
| SV-log-04 | first run: log directory does not exist | `server log gw` | same clear "no log" error | — | yes | |
| SV-log-05 | servers `a` and `a-b` both have logs | `server log a` | shows a's log only | — | yes | UNTRUE |
| SV-log-06 | no server gw in config | `server log gw` | error "no such server" (docs silent) | — | unknown | |
| SV-log-07 | any | `--tail -1` / `--tail abc` | usage error (option undocumented in cli-reference) | — | unknown | |

## Management API

### api start
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| AP-start-01 | first run, no config, no tokens | `api start` | HTTP listener on 127.0.0.1:8080; requests pass without a token (loopback, ADR 0036) | ApiTokenAuthenticationTests.Empty_store_with_AllowAnonymous_lets_request_through (middleware only) | no | |
| AP-start-02 | tokens exist | `api start`, request without token | 401 "missing API token" | ApiTokenAuthenticationTests.Missing_token_with_tokens_configured_returns_401 | no | |
| AP-start-03 | any | `api start --port 9000` | listens on 9000 | — | unknown | |
| AP-start-04 | any | `--port 0`, `--port 70000`, `--port abc` | clear usage error, non-zero exit, no listener (docs silent) | — | unknown | |
| AP-start-05 | any | `--bind not-an-ip` | "invalid --bind value", usage exit | — | no | |
| AP-start-06 | no tokens | `--bind` non-loopback without `--allow-anonymous` | refused before binding with remediation message (ADR 0036 §4) | — | no | |
| AP-start-07 | no tokens | `--bind` non-loopback `--allow-anonymous` | listener starts, anonymous allowed | — | no | |
| AP-start-08 | port already used by another program | `api start` | error naming the port, non-zero exit (docs silent) | — | unknown | |
| AP-start-09 | one `api start` already running | second `api start` (same port) | second fails; first keeps running and `api stop` still stops it (docs silent) | — | yes | UNTRUE |
| AP-start-10 | running | Ctrl+C | listener stops, exit 0, PID record removed | — | no | |
| AP-start-11 | any | `--tls` alone (no cert, no self-signed) | error: needs cert or self-signed | TlsConfigTests.From_enabled_with_neither_cert_nor_selfSigned_fails | no | |
| AP-start-12 | any | `--tls --tls-self-signed` | HTTPS on 8443, warning "dev only" | TlsCertificateLoaderTests.Load_self_signed_returns_a_valid_24h_cert (loader only) | no | |
| AP-start-13 | any | `--tls-cert` with both cert and `--tls-self-signed` | error: choose one | TlsConfigTests.From_enabled_with_both_cert_and_selfSigned_fails | no | |
| AP-start-14 | cert file missing | `--tls-cert missing.pfx` | error naming file, non-zero exit, no listener | TlsCertificateLoaderTests.Load_cert_path_missing_returns_TlsCertFileMissing | no | |
| AP-start-15 | PFX with password | `--tls-password-env VAR` with VAR unset or wrong | error saying password missing/wrong (docs silent) | — | unknown | |
| AP-start-16 | PEM cert | `--tls-cert x.pem` without `--tls-key` | error asking for the key (docs silent) | — | unknown | |
| AP-start-17 | any | `--tls-client-required` without `--tls-client-ca` | error: CA required | TlsConfigTests.From_client_required_without_ca_path_fails | no | |
| AP-start-18 | mTLS on | client without certificate | handshake refused | — | unknown | |
| AP-start-19 | TLS on with file cert, running | cert/key files replaced on disk | next handshake uses new cert, no restart (ADR 0039) | — | unknown | |
| AP-start-20 | TLS on, running | rotated file is invalid/half-written | old cert keeps serving, error logged (docs silent) | — | unknown | |
| AP-start-21 | config file has [api.tls] | `api start` with no --tls flags | config TLS used; any --tls* flag fully overrides it | — | no | |
| AP-start-22 | damaged config file | `api start` | error about config, or start with defaults and a warning (docs silent) | — | unknown | |
| AP-start-23 | damaged token file | `api start`, request | request rejected (401 token_store_unavailable), not silently anonymous | — | no | |
| AP-start-24 | loopback start with tokens; all tokens then revoked | request without token | (docs silent) loopback behaves as "no tokens" i.e. open, or stays locked with message | ApiTokenAuthenticationTests.Empty_store_without_AllowAnonymous_blocks_request (middleware only) | unknown | |

Skipped: JSON vs table and two-devices do not apply to `api start`.

### api stop
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| AP-stop-01 | listener running | `api stop` | listener ends, "Management API stopped.", exit 0 | — | no | |
| AP-stop-02 | nothing running, no PID record | `api stop` | "not running", non-zero exit | — | no | |
| AP-stop-03 | stale PID record, process gone | `api stop` | stale record cleaned, says it was not running | — | no | |
| AP-stop-04 | stale PID record whose PID now belongs to an unrelated program | `api stop` | unrelated program untouched; reports not running (docs silent) | — | yes | DATA |
| AP-stop-05 | stopped | `api stop` again | "not running" | — | no | |

Skipped: no flags; output format has one form.

### api token create
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| AP-create-01 | first run, no token file | `api token create` | token printed once, file created with hash only | ApiTokenHandlersTests.Create_mints_token_with_ivicli_pat_prefix_and_persists_hash; TomlApiTokenStoreTests.SaveAsync_creates_parent_directory_if_missing | no | |
| AP-create-02 | tokens exist | `create` again | new token added, existing kept | — | no | DATA |
| AP-create-03 | any | `--label` > 64 chars | refused or visibly truncated (docs: max 64) | ApiTokenHandlersTests.Create_truncates_label_to_64_chars | no | |
| AP-create-04 | any | `--scope read:devices --scope write:scpi` | token restricted to those scopes, listed in output | TomlApiTokenStoreTests.Round_trip_preserves_scopes_and_expires_at (store only) | no | |
| AP-create-05 | any | `--scope write:scip` (typo / unknown) | error listing allowed scopes, nothing stored (docs list allowed values) | — | yes | UNTRUE |
| AP-create-06 | any | `--expires 30d` / `12h` / `5m` | expiry printed and stored | ApiTokenCommandParseExpiresTests.Duration_shortcuts_add_to_now | no | |
| AP-create-07 | any | `--expires bogus` / `0d` | usage error, nothing stored | ApiTokenCommandParseExpiresTests.Malformed_input_returns_null | no | |
| AP-create-08 | any | `--expires 2020-01-01T00:00:00Z` (past) | error: already expired (docs silent) | — | yes | UNTRUE |
| AP-create-09 | damaged token file | `create` | error, damaged file left untouched | — | no | DATA |
| AP-create-10 | token dir not writable | `create` | error, no token printed | ApiTokenHandlersTests.Create_surfaces_store_save_failure | no | |
| AP-create-11 | server running and serving authenticated requests | `create` | new token persists and works | — | unknown | DATA |

### api token list
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| AP-list-01 | no token file | `list` | "(no API tokens)" | — | no | |
| AP-list-02 | no token file | `list --json` | `[]` | — | no | |
| AP-list-03 | tokens exist | `list` | table with id, label, created, expires, scopes, last used; no raw token | ApiTokenHandlersTests.List_returns_all_tokens_from_store (handler only) | no | |
| AP-list-04 | tokens exist | `list --json` | JSON array with same fields, no hash of raw token required | — | no | |
| AP-list-05 | damaged token file | `list` | error, non-zero exit | — | no | |
| AP-list-06 | older token file (no scopes/expiry) | `list` | shown as unrestricted / never | TomlApiTokenStoreTests.Load_legacy_token_without_scopes_or_expiry_defaults_to_unrestricted | no | |

### api token revoke
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| AP-revoke-01 | token exists | `revoke <id>` | removed, "revoked ...", exit 0 | ApiTokenHandlersTests.Revoke_removes_token_by_id | no | |
| AP-revoke-02 | any | `revoke unknown` | "no API token with id", non-zero | ApiTokenHandlersTests.Revoke_unknown_id_returns_RevokeApiTokenUnknown | no | |
| AP-revoke-03 | any | `revoke` (no id) | usage error | — | no | |
| AP-revoke-04 | already revoked | `revoke <id>` again | "no API token with id" | — | no | |
| AP-revoke-05 | server running, client using that token | `revoke <id>` | next request with it gets 401; token stays revoked | — | unknown | UNTRUE |
| AP-revoke-06 | damaged token file | `revoke <id>` | error, file untouched | — | no | DATA |

### Management API (HTTP / WebSocket)
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| AP-http-01 | tokens exist | no Authorization header | 401 missing token | ApiTokenAuthenticationTests.Missing_token_with_tokens_configured_returns_401 | no | |
| AP-http-02 | tokens exist | wrong token | 401 invalid | ApiTokenAuthenticationTests.Invalid_token_returns_401 | no | |
| AP-http-03 | expired token | request | 401 "API token has expired." | ScopeExpiryTests.Expired_token_is_rejected_with_401_and_expired_token_audit | no | |
| AP-http-04 | scoped token without write:scpi | SCPI query (HTTP, any path spelling, WebSocket) | 403 insufficient_scope | ScopeExpiryTests.Scoped_token_lacking_write_scope_is_403_on_query; ScopeExpiryTests.Scoped_token_lacking_write_scope_is_403_whatever_the_path_spelling; ScopeExpiryTests.Scoped_token_lacking_write_scope_is_403_on_the_visa_websocket | no | |
| AP-http-05 | legacy unrestricted token | any route | allowed | ScopeExpiryTests.Legacy_unrestricted_token_passes_every_scope_gate | no | |
| AP-http-06 | any | GET /healthz without token | 200 | ApiTokenAuthenticationTests.Healthz_is_accessible_without_token_even_when_anonymous_disabled | no | |
| AP-http-07 | tokens exist | WebSocket with `ivi-cli-pat.<token>` sub-protocol | accepted | — | unknown | |
| AP-http-08 | damaged token file | request | 401 token_store_unavailable | — | no | |
| AP-http-09 | TLS on | plain http:// request to the HTTPS port | refused (docs silent) | — | unknown | |
