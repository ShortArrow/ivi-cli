# User behaviour

Every action available to an `ivicli` user, across the states that affect its result, is written as Given / When / Then in terms of the expected user outcome.

- **Then** comes from [PRD.md](PRD.md), the [README](../README.md), [cli-reference.md](cli-reference.md) and the ADRs. *(docs silent)* means that no document states the Then; *(docs silent on ...)* names the part that none states. There the row gives what a user would reasonably expect.
- **Pinned by** names the test that currently asserts the Then, or `—`.
- **Differs** is `yes` when today's behaviour differs from the Then, `no` when it matches, and `unknown` when nobody has checked. A `yes` comes from reading the code and has not been reproduced by running it; it remains a defect until a test pins it or the Then is corrected.
- **Risk** marks `DATA` when the user can lose data and `UNTRUE` when the user is told something untrue.

> This file is a living document: changing a command's behaviour updates its rows in the same pull request.

## Device management

### ivicli (root)
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-root-01 | any state | `ivicli` with no command | help on stdout, exit 0 | RootCommandTests.No_arguments_print_help_to_stdout_and_exit_zero | no | |
| VD-root-02 | any state | `ivicli --help` | usage, exit 0 *(docs silent on the `--help` output)* | RootCommandTests.Help_prints_usage_and_exits_zero | no | |
| VD-root-03 | any state | `ivicli --version` | version printed, exit 0 *(docs silent)* | RootCommandTests.Version_exits_zero (exit code only; text not asserted) | no | |
| VD-root-04 | any state | `ivicli frobnicate` | error naming the unknown command, non-zero exit *(docs silent on the error naming the unknown command)* | RootCommandTests.An_unknown_subcommand_still_fails (exit only) | no | |
| VD-root-05 | damaged config.toml | `ivicli`, `--help`, `--version` | still print help/version (config not needed) *(docs silent on behavior with damaged `config.toml` and `--version`)* | — | unknown | |
| VD-root-06 | any state | `ivicli -q visa list` / `--log-format json` | console logs below Warning suppressed / JSON logs; command output unchanged *(docs silent on command output unchanged)* | — | unknown | |

Skipped: repeating, ordering, and Ctrl+C cannot change the root's outcome.

### visa
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-visa-01 | any state | `ivicli visa` (no subcommand) | lists visa subcommands; non-zero or zero exit consistent with root *(docs silent on the listed subcommands and exit status)* | — | unknown | |

### visa add
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-add-01 | first run, no config.toml | `visa add psu1 TCPIP0::h::inst0::INSTR` | config created with psu1, "added device psu1", exit 0 *(docs silent on config creation, the success message and exit code)* | AddDeviceCommandHandlerTests.Handle_WithValidCommand_AddsDeviceAndReturnsName | no | |
| VD-add-02 | config with other devices | `visa add psu2 …` | psu2 appended, others untouched *(docs silent)* | — | unknown | DATA |
| VD-add-03 | psu1 exists | `visa add psu1 <other resource>` | psu1 updated to the new resource | AddDeviceCommandHandlerTests.Handle_WithDuplicateName_ReturnsAddDeviceNameTaken (pins the opposite) | yes | |
| VD-add-04 | psu1 exists | same `visa add psu1 <same resource>` repeated | idempotent success or clear "already exists"; config unchanged *(docs silent on repeat behavior, the message and config preservation)* | AddDeviceCommandHandlerTests.Handle_WithDuplicateName_ReturnsAddDeviceNameTaken | no | |
| VD-add-05 | a prior `visa scan` listed [1] | `visa add 1 psu1` | registers scan result [1] as psu1 | — | yes | |
| VD-add-06 | any | `visa add` with name missing / resource missing | usage error naming the missing argument, nothing saved *(docs silent on the usage error, its message and nothing saved)* | — | unknown | |
| VD-add-07 | any | invalid name (e.g. `bad name!`) | "invalid name" error, exit usage, nothing saved *(docs silent on the invalid-name error, exit code and nothing saved)* | AddDeviceCommandHandlerTests.Handle_WithInvalidName_ReturnsAddDeviceInvalidName | no | |
| VD-add-08 | any | malformed resource `foo` | "invalid VISA resource 'foo'", nothing saved *(docs silent on the exact error and nothing saved)* | AddDeviceCommandHandlerTests.Handle_WithInvalidResource_ReturnsAddDeviceInvalidResource | no | |
| VD-add-09 | any | resource `MOCK::INSTR` | refused, points to `mock serve` | AddDeviceCommandHandlerTests.Handle_WithMockResource_ReturnsAddDeviceMockResourceAndSavesNothing | no | |
| VD-add-10 | any | `--timeout-ms 0` / `-5` / `abc` | error on invalid timeout, nothing saved *(docs silent on invalid-value handling and nothing saved)* | AddDeviceCommandHandlerTests.Handle_WithInvalidTimeout_ReturnsAddDeviceInvalidTimeout | no | |
| VD-add-11 | ASRL resource + `--baud 19200 --parity even …` | ASRL resource + `--baud 19200 --parity even …` | serial settings saved, unspecified ones at 9600 8-N-1 none *(docs silent on the settings being saved)* | AddDeviceSerialOptionsTests (class) | unknown | |
| VD-add-12 | any | `--baud`/`--parity` etc. on a TCPIP resource | refused: serial settings only for ASRL *(docs silent on refusal)* | AddDeviceSerialOptionsTests (class) | unknown | |
| VD-add-13 | any | `--parity weird` / `--data-bits 9` / `--stop-bits 3` | "invalid <field>" error, nothing saved *(docs silent on the error text and nothing saved)* | AddDeviceSerialOptionsTests (class) | unknown | |
| VD-add-14 | any | `--read-termination crlf` on SOCKET | saved, no warning *(docs silent on saving and the absence of a warning)* | VisaSerialCommandsTests.A_terminator_on_a_SOCKET_device_is_saved_without_a_warning | no | |
| VD-add-15 | any | terminator on HiSLIP/VXI-11 | saved with a warning that it has no effect *(docs silent)* | VisaSerialCommandsTests.A_terminator_on_a_HiSLIP_device_is_saved_with_a_warning | no | |
| VD-add-16 | any | `--read-termination xyz` | invalid termination error, nothing saved *(docs silent on the error and nothing saved)* | — | unknown | |
| VD-add-17 | damaged config.toml (invalid TOML) | `visa add psu1 …` | error that the config is unreadable; damaged file NOT overwritten *(docs silent)* | AddDeviceCommandHandlerTests.Handle_WhenStoreLoadFails_ReturnsAddDeviceStorageFailure | no | DATA |
| VD-add-18 | config dir not writable | `visa add …` | "configuration storage failed", exit config error, no success message *(docs silent)* | AddDeviceCommandHandlerTests.Handle_WhenStoreSaveFails_ReturnsAddDeviceStorageFailure | no | UNTRUE |
| VD-add-19 | config written by an older version | `visa add …` | older entries preserved after save *(docs silent on preservation of older entries after save)* | — | unknown | DATA |
| VD-add-20 | two processes at once | `visa add a …` and `visa add b …` concurrently | both a and b present afterwards *(docs silent)* | TomlConfigStoreConcurrencyTests.A_load_during_saves_always_sees_a_whole_document (whole-file only, not lost update) | unknown | DATA |
| VD-add-21 | device absent / no network | `visa add` | registers without contacting the device *(docs silent on whether registration contacts the device)* | — | unknown | |

### visa remove
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-remove-01 | psu1 exists | `visa remove psu1` | psu1 gone, "removed device psu1", exit 0 *(docs silent on the success message and exit code)* | RemoveDeviceCommandHandlerTests.Handle_RemovesExistingDevice | no | |
| VD-remove-02 | no such device | `visa remove nope` | "no device named 'nope'", device-error exit *(docs silent on the not-found message and device-error exit)* | RemoveDeviceCommandHandlerTests.Handle_WithUnknownDevice_ReturnsRemoveDeviceNotFound | no | |
| VD-remove-03 | any | invalid name | invalid-name error, usage exit *(docs silent on invalid-name handling and the usage exit)* | RemoveDeviceCommandHandlerTests.Handle_WithInvalidName_ReturnsRemoveDeviceInvalidName | no | |
| VD-remove-04 | any | `visa remove` (no name) | usage error *(docs silent on the usage error)* | — | unknown | |
| VD-remove-05 | psu1 is the `[defaults].device` | `visa remove psu1` | default cleared too *(docs silent on clearing the default when its device is removed)* | RemoveDeviceCommandHandlerTests.Handle_RemovingDefaultDevice_AlsoClearsDefault | no | |
| VD-remove-06 | psu1 is the session-current device (`visa use psu1`) | `visa remove psu1` then `visa current` | current no longer reports psu1 ("(no current device)" or default) *(docs silent on what `visa current` reports after removing the current device)* | — | yes | UNTRUE |
| VD-remove-07 | psu1 has a scenario binding | `visa remove psu1` | binding cleared | RemoveDeviceCommandHandlerTests.Handle_ClearsTheRemovedDevicesScenarioBindingAndNoOther | no | |
| VD-remove-08 | binding cannot be cleared (state dir not writable) | `visa remove psu1` | told device removed but binding not, with the fix command *(docs silent on the device-removed message)* | RemoveDeviceCommandHandlerTests.Handle_WhenTheBindingCannotBeCleared_ReportsTheRemovedDeviceAndAudits | no | |
| VD-remove-09 | damaged config | `visa remove psu1` | error; file not overwritten *(docs silent)* | RemoveDeviceCommandHandlerTests.Handle_WhenStoreLoadFails_ReturnsRemoveDeviceStorageFailure | no | DATA |
| VD-remove-10 | damaged state.json | `visa remove psu1` | nothing removed, session error *(docs silent on the session error)* | RemoveDeviceCommandHandlerTests.Handle_WhenTheSessionCannotBeRead_RemovesNothing | no | |
| VD-remove-11 | config not writable | `visa remove psu1` | storage error, binding untouched *(docs silent)* | RemoveDeviceCommandHandlerTests.Handle_WhenTheConfigSaveFails_LeavesTheBindingAlone | no | |
| VD-remove-12 | psu1 just removed | `visa remove psu1` again | "no device named 'psu1'" *(docs silent)* | RemoveDeviceCommandHandlerTests.Handle_WithUnknownDevice_ReturnsRemoveDeviceNotFound | no | |
| VD-remove-13 | psu1 used by a server route | `visa remove psu1` | refused or route flagged; never a dangling route silently *(docs silent on behavior when the device is used by a server route)* | — | unknown | |

### visa list
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-list-01 | first run, no config | `visa list` | says nothing is configured, exit 0 *(docs silent on the empty message and exit code)* | ListDevicesQueryHandlerTests.Handle_WithEmptyConfig_ReturnsEmptyListing; DeviceListingFormatterTests.FormatHuman_says_so_when_nothing_is_configured | no | |
| VD-list-02 | devices exist | `visa list` | one line per device in insertion order, default marked `*`, serial line and terminators shown *(docs silent on one-line ordering and default marking)* | DeviceListingFormatterTests.FormatHuman_marks_the_default_and_writes_one_line_per_device; DeviceListingFormatterTests.FormatHuman_adds_the_serial_line_and_the_terminators_that_are_set | no | |
| VD-list-03 | devices exist | `visa list --json` | valid JSON array + default *(docs silent on the array and default fields)* | DeviceListingFormatterTests.FormatJson_writes_each_device_and_the_default | no | |
| VD-list-04 | empty | `visa list --json` | `[]` and null default *(docs silent on the `[]` output and null default)* | DeviceListingFormatterTests.FormatJson_writes_an_empty_array_and_a_null_default_when_nothing_is_configured | no | |
| VD-list-05 | damaged config | `visa list` | error, non-zero; not "no devices" *(docs silent on the damaged-config handling and message)* | ListDevicesQueryHandlerTests.Handle_WhenStoreLoadFails_ReturnsListDevicesStorageFailure | no | UNTRUE |
| VD-list-06 | session-current differs from default | `visa list` | current device distinguishable *(docs silent on how the current device is distinguished)* | — | unknown | |

Skipped: repeating `visa list` cannot change the outcome.

### visa use
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-use-01 | psu1 exists | `visa use psu1` | session current = psu1, config untouched, "using device psu1" *(docs silent on the success message and explicit config preservation)* | SetCurrentDeviceCommandHandlerTests.Handle_WithExistingDevice_UpdatesSessionOnly | no | |
| VD-use-02 | psu1 exists | `visa use psu1 --default` | also `[defaults].device = psu1` in config.toml | SetCurrentDeviceCommandHandlerTests.Handle_WithPersist_AlsoUpdatesConfigDefaults | no | |
| VD-use-03 | scan listed [1] | `visa use 1` (PRD §6.2 index form) | selects the entry with index 1 *(docs silent on index selection semantics)* | — | yes | |
| VD-use-04 | no such device | `visa use nope` | "no device named 'nope'", session unchanged *(docs silent on the error message and session preservation)* | SetCurrentDeviceCommandHandlerTests.Handle_WithUnknownDevice_ReturnsUnknown | no | |
| VD-use-05 | any | invalid name | invalid-name error *(docs silent on the invalid-name error text)* | SetCurrentDeviceCommandHandlerTests.Handle_WithInvalidName_ReturnsInvalidNameError | no | |
| VD-use-06 | any | `visa use` (no name) | usage error | — | unknown | |
| VD-use-07 | first run, no config | `visa use psu1` | "no device named" *(docs silent on the no-device message)* | — | unknown | |
| VD-use-08 | state dir not writable | `visa use psu1 --default` | either both changed or neither; a failure message must not hide that the default was changed *(docs silent on atomicity and failure-message behavior)* | SetCurrentDeviceCommandHandlerTests.Handle_WhenSessionSaveFails_ReturnsSessionFailure (without --default) | yes | UNTRUE |
| VD-use-09 | damaged state.json | `visa use psu1` | session error; does not silently reset bindings *(docs silent on damaged-session handling and binding preservation)* | — | unknown | DATA |
| VD-use-10 | damaged config | `visa use psu1` | configuration error *(docs silent on the damaged-config behavior)* | — | unknown | |
| VD-use-11 | two terminals | terminal A `visa use a`, terminal B `visa use b` | last write wins machine-wide (single session, glossary) *(docs silent on last-write-wins concurrency semantics)* | — | unknown | |

### visa current
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-current-01 | session current = psu1 | `visa current` | prints psu1 *(docs silent on the exact printed value)* | GetCurrentDeviceQueryHandlerTests.Handle_WhenSessionHasCurrentDevice_ReturnsIt | no | |
| VD-current-02 | no session, default = psu1 | `visa current` | prints psu1 *(docs silent on fallback to the configured default and exact output)* | GetCurrentDeviceQueryHandlerTests.Handle_WhenSessionEmpty_FallsBackToConfigDefault | no | |
| VD-current-03 | first run | `visa current` | "(no current device)", exit 0 *(docs silent on the empty output and exit code)* | GetCurrentDeviceQueryHandlerTests.Handle_WhenNothingSet_ReturnsNullName | no | |
| VD-current-04 | any | `visa current --json` | `{"current":"psu1"}` or `{"current":null}` *(docs silent on the JSON schema and null behavior)* | — | unknown | |
| VD-current-05 | damaged state.json | `visa current` | error, config-error exit *(docs silent on damaged-session handling and error classification)* | GetCurrentDeviceQueryHandlerTests.Handle_WhenSessionLoadFails_ReturnsSessionFailure | no | |
| VD-current-06 | no session pointer, damaged config.toml | `visa current` | error that config is unreadable *(docs silent on the unreadable-config message)* | — | yes | UNTRUE |
| VD-current-07 | session points at a removed device | `visa current` | does not report the removed device as current *(docs silent on handling a removed session-current device)* | — | yes | UNTRUE |

### visa scan
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-scan-01 | instruments on LAN | `visa scan` | grouped list by host (PRD §6.2 sample) | VisaScanCommandTests.RenderHuman_keeps_the_header_and_children_for_a_multi_path_host | no | |
| VD-scan-02 | nothing found / no network | `visa scan` | says nothing found, exit 0 *(docs silent on the empty message and exit code)* | VisaScanCommandTests.RenderHuman_reports_an_empty_scan | no | |
| VD-scan-03 | every discovery backend fails | `visa scan` | "scan failed", transport exit *(docs silent on the all-backends-failed message and exit code)* | ScanDevicesQueryHandlerTests.Handle_WhenAllScannersFail_PropagatesFailure | no | |
| VD-scan-04 | any | `visa scan --json` | valid JSON on stdout *(docs silent on JSON validity and stdout parseability)* | VisaScanCommandTests.RenderJson_escapes_the_resource_the_idn_and_the_detail | no | |
| VD-scan-05 | found resources | `visa scan --add` | each registered under derived alias; taken aliases skipped; summary *(docs silent on the summary)* | VisaScanCommandTests.DeriveAlias_always_yields_a_registrable_device_name (alias only) | unknown | |
| VD-scan-06 | found resources | `visa scan --add` twice | second run skips all ("Existing names are skipped") | — | unknown | |
| VD-scan-07 | found resources, some adds fail (e.g. config not writable) | `visa scan --add` | non-zero exit, failures reported *(docs silent on failure reporting and exit code)* | — | yes | UNTRUE |
| VD-scan-08 | found resources | `visa scan --json --add` | stdout stays parseable JSON *(docs silent on JSON output while using `--add`)* | — | yes | |
| VD-scan-09 | any | `--port 5025 --port 1394` | TCP sweep on those ports | — | unknown | |
| VD-scan-10 | any | `--subnet 192.168.3.0/24` / malformed `--subnet foo` | sweeps that CIDR / usage error *(docs silent on malformed CIDR validation)* | — | unknown | |
| VD-scan-11 | any | `--host 10.0.0.5` | only that host probed | — | unknown | |
| VD-scan-12 | SOCKET instrument | `visa scan --verbose` | IDN shown per endpoint | ScanDevicesQueryHandlerTests.Handle_VerboseAttachesIdnFromSocketProbe | no | |
| VD-scan-13 | serial ports present | `visa scan` | serial ports listed with `asrl add` hint | VisaScanCommandTests.RenderHuman_shows_a_serial_port_with_its_registration_line | no | |
| VD-scan-14 | long sweep running | Ctrl+C | stops promptly, nothing half-registered *(docs silent on promptness and registration atomicity)* | — | unknown | DATA |
| VD-scan-15 | any | `--add-timeout-ms -1` | usage error *(docs silent on negative-value validation)* | — | unknown | |

### visa asrl / asrl list / asrl add / asrl remove
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-asrl-01 | any | `visa asrl` (no subcommand) | lists list/add/remove *(docs silent on bare-command listing)* | — | unknown | |
| VD-asrl-02 | none registered | `asrl list` | prints "(no ASRL boards registered)" *(docs silent)* | VisaAsrlCommandRenderTests.An_empty_listing_says_so | no | |
| VD-asrl-03 | boards registered, one port unplugged | `asrl list` | shows each board and port, marking an absent port "(not present)" *(docs silent)* | VisaAsrlCommandRenderTests.Each_board_shows_its_resource_and_port_and_an_absent_port_is_marked | no | |
| VD-asrl-04 | boards registered | `asrl list --json` | outputs `{"boards":[{board,port,present}]}` *(docs silent on JSON fields and port escaping)* | VisaAsrlCommandRenderTests.The_json_lists_board_port_and_presence_and_escapes_the_port | no | |
| VD-asrl-05 | port present | `asrl add 1 /dev/ttyUSB0` | saves it and prints "registered ASRL1::INSTR as …" *(docs silent on the confirmation message)* | AsrlBoardCommandsTests.Adding_a_board_for_a_present_port_saves_it | no | |
| VD-asrl-06 | port absent | `asrl add 1 COM9` | saves it with a warning and exits 0 *(docs silent on the exit code)* | VisaSerialCommandsTests.Registering_a_board_for_an_absent_port_warns_and_succeeds | no | |
| VD-asrl-07 | board 1 registered | `asrl add 1 COM4` | refuses it with "remove it first" and exits with the device code *(docs silent on the exact message and device exit code)* | VisaSerialCommandsTests.Registering_a_board_that_is_taken_exits_with_the_device_error_code | no | |
| VD-asrl-08 | COM3 is board 1 | `asrl add 2 COM3` | refuses it and names board 1 *(docs silent on the board name in the error)* | AsrlBoardCommandsTests.Adding_another_name_for_a_registered_port_fails | no | |
| VD-asrl-09 | any | `asrl add -1 COM3` / port `123` | rejects the input with a usage exit *(docs silent on which board and port values are invalid)* | AsrlBoardCommandsTests.Adding_an_invalid_board_fails | no | |
| VD-asrl-10 | any | `asrl add abc COM3` / missing port | reports a parse or usage error *(docs silent on the parse or usage behavior)* | — | unknown | |
| VD-asrl-11 | board registered | `asrl remove 1` | removes the board *(docs silent on the removal outcome)* | AsrlBoardCommandsTests.Removing_a_registered_board_saves_the_table_without_it | no | |
| VD-asrl-12 | board not registered | `asrl remove 7` | reports "not registered" and exits with the device code *(docs silent on the not-registered message and error classification)* | AsrlBoardCommandsTests.Removing_an_unregistered_board_fails | no | |
| VD-asrl-13 | damaged config | `asrl add/remove/list` | reports an error and does not overwrite the file *(docs silent on the error and file-preservation behavior)* | — | unknown | DATA |
| VD-asrl-14 | device `ASRL1::INSTR` registered | `asrl remove 1` | warns that the device now falls back to the VISA runtime *(docs silent on the warning message)* | — | unknown | |

### visa status
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-status-01 | psu1 online | `visa status psu1` | shows online yes, response time, and IDN *(docs silent on the online yes value)* | DefaultDeviceStatusProbeTests.ProbeAsync_returns_online_when_idn_query_succeeds | no | |
| VD-status-02 | psu1 offline / no network | `visa status psu1` | shows online no and a failure reason, not "yes" *(docs silent on the offline value and failure reason)* | DefaultDeviceStatusProbeTests.ProbeAsync_returns_offline_with_message_when_backend_rejects_resolution | no | UNTRUE |
| VD-status-03 | current = psu1 | `visa status` | probes psu1 | — | unknown | |
| VD-status-04 | no current device | `visa status` | reports "no current device" and exits with a usage code *(docs silent)* | — | unknown | |
| VD-status-05 | any | `visa status nope` | reports "no device named 'nope'" *(docs silent)* | — | unknown | |
| VD-status-06 | any | `visa status --json` | outputs valid JSON containing online, IDN, and failure *(docs silent on the JSON fields and validity)* | DeviceStatusFormatterTests.FormatJson_writes_an_online_device_with_its_idn_and_no_failure; DeviceStatusFormatterTests.FormatJson_writes_an_offline_device_with_its_failure_and_no_idn | no | |
| VD-status-07 | slow device | Ctrl+C during probe | stops and exits non-zero | — | unknown | |
| VD-status-08 | damaged config | `visa status psu1` | reports a configuration error *(docs silent on the status command's configuration-error behavior)* | — | unknown | |

### doctor
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-doctor-01 | healthy install | `doctor` | reports all OK and exits 0 *(docs silent on the all-OK output and exit code)* | DoctorQueryHandlerTests.Handle_AllPresent_ReportsAllOk | no | |
| VD-doctor-02 | first run, no config | `doctor` | warns about missing config and exits 0 *(docs silent on the missing-config warning and exit code)* | DoctorQueryHandlerTests.Handle_MissingConfig_ReportsWarning | no | |
| VD-doctor-03 | no backends registered | `doctor` | prints an ERR line and exits non-zero *(docs silent on the ERR line and exit code)* | DoctorQueryHandlerTests.Handle_NoBackends_ReportsError (handler only) | no | |
| VD-doctor-04 | damaged config | `doctor` | ERR naming the config parse problem, non-zero *(docs silent)* | — | unknown | UNTRUE |
| VD-doctor-05 | any | `doctor --json` | outputs valid JSON containing the checks *(docs silent on JSON validity and check contents)* | — | unknown | |
| VD-doctor-06 | any | `diagnose` | is an unknown command | DoctorCommandTests.Diagnose_is_no_longer_a_spelling_of_doctor | no | |

### driver list
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-driver-01 | IVI store with drivers | `driver list` | shows a NAME/MODULE PATH table *(docs silent on the table rendering)* | — | unknown | |
| VD-driver-02 | empty store | `driver list` | prints "(no IVI drivers found in the store)" *(docs silent)* | — | unknown | |
| VD-driver-03 | no IVI store (Linux/macOS) | `driver list` | reports no store at the path and exits 0 | — | unknown | |
| VD-driver-04 | store damaged XML | `driver list` | error on malformed XML, config exit *(docs silent on the exit code)* | — | unknown | |
| VD-driver-05 | any | `driver list --json` | emits machine-readable driver data; with no store, reports `(no IVI Configuration Store at <path>)` and exits 0 | — | unknown | |

### logical list
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-logical-01 | store with logical names | `logical list` / `--json` | shows a table or JSON array of logical-name data *(docs silent on table and JSON-array rendering)* | — | unknown | |
| VD-logical-02 | no store / empty / damaged | `logical list` | reports no store at the path with exit 0; for malformed XML, reports a warning *(docs silent on the empty-store behavior)* | — | unknown | |

### completion
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VD-completion-01 | any | `completion bash` / `zsh` / `powershell` (also `pwsh`, any case) | prints a script on stdout and exits 0 *(docs silent on `pwsh` and case-insensitive shell names)* | — | unknown | |
| VD-completion-02 | any | `completion fish` | reports "unknown shell" and exits with a usage code *(docs silent on the unknown-shell message)* | — | unknown | |
| VD-completion-03 | any | `completion` (no shell) | reports a usage error | — | unknown | |
| VD-completion-04 | devices registered, script sourced | TAB after `visa use ` | offers device names | Completion tests (DeviceNameCompleter) | unknown | |

Skipped for completion, driver, and logical: repeating and ordering cannot change the outcome.

## Instrument I/O

### visa query
Skipped: JSON vs table (there is no output option); config dir not writable (query writes no config).

| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VI-query-01 | device psu1 registered and answering | `visa query psu1 "*IDN?"` | response printed on stdout, exit 0 | QueryDeviceCommandHandlerTests.Handle_ExplicitDevice_ReturnsResponse (handler only) | no | |
| VI-query-02 | current device set by `visa use` | `visa query "*IDN?"` | query goes to the current device, response printed, exit 0 | QueryDeviceCommandHandlerTests.Handle_ImplicitCurrentDevice_ReturnsResponse | no | |
| VI-query-03 | no current device (first run, no config) | `visa query "*IDN?"` | error telling the user to run `visa use` or pass an alias; usage exit *(docs silent on the no-target error instructions)* | QueryDeviceCommandHandlerTests.Handle_NoTarget_ReturnsNoTarget (error kind only, not message) | no | |
| VI-query-04 | any | `visa query` (no args) | usage error naming the missing argument *(docs silent on the missing-argument message)* | — | no | |
| VI-query-05 | current device set; user supplies a non-query SCPI command | `visa query "VOLT 5"` (no `?`) | rejected as not a query; nothing sent *(docs silent on whether nothing is sent)* | QueryDeviceCommandHandlerTests.Handle_InvalidScpi_ReturnsInvalidScpi | no | |
| VI-query-06 | no device named nope | `visa query nope "*IDN?"` | device-not-found error with exit 5 *(docs silent on the exact error message)* | QueryDeviceCommandHandlerTests.Handle_UnknownDevice_ReturnsUnknown | no | |
| VI-query-07 | alias with illegal characters | `visa query "bad name!" "*IDN?"` | invalid-name error, usage exit *(docs silent on the invalid-name message)* | — | unknown | |
| VI-query-08 | device registered, host unreachable / no network | `visa query psu1 "*IDN?"` | transport error within the device timeout, transport exit code | — | unknown | |
| VI-query-09 | device accepts the connection but never answers | `visa query psu1 "*IDN?"` | returns after the device timeout and says it timed out *(docs silent on the timeout message text)* | QueryDeviceCommandHandlerTests.Handle_BackendTimeout_ReturnsTransportFailure (kind only; message says "transport failure", not timeout) | unknown | UNTRUE |
| VI-query-10 | config file invalid TOML | `visa query psu1 "*IDN?"` | error naming the config problem; config untouched *(docs silent on whether config remains untouched)* | — | unknown | DATA |
| VI-query-11 | two processes query the same device at once | both run `visa query` | each gets its own response, or the second is told the device is busy *(docs silent)* | — | unknown | UNTRUE |
| VI-query-12 | query in flight | Ctrl+C | stops, prints "cancelled", exit 130 | — | unknown | |

### visa write
Skipped: JSON vs table (there is no output option); config dir not writable.

| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VI-write-01 | psu1 registered and answering | `visa write psu1 "VOLT 5"` | command sent, exit 0, no output *(docs silent on no output)* | — | no | |
| VI-write-02 | current device set | `visa write "VOLT 5"` | sent to current device, exit 0 | — | no | |
| VI-write-03 | no current device | `visa write "VOLT 5"` | error telling the user how to choose a device; usage exit *(docs silent on the no-target error instructions)* | — | no | |
| VI-write-04 | any | `visa write` (no args) | usage error | — | no | |
| VI-write-05 | current device set; user meant to address psu1 but forgot the SCPI | `visa write psu1` | `psu1` is sent as a SCPI command to the current device | — | no | |
| VI-write-06 | unknown alias | `visa write nope "VOLT 5"` | device-not-found error; nothing sent *(docs silent on the exact message and whether anything is sent)* | — | no | |
| VI-write-07 | device unreachable / never answers | `visa write psu1 "VOLT 5"` | transport error, non-zero exit; never reports success | — | unknown | UNTRUE |
| VI-write-08 | damaged config | `visa write psu1 "VOLT 5"` | config error, config untouched *(docs silent on whether config remains untouched)* | — | unknown | DATA |
| VI-write-09 | write in flight | Ctrl+C | stops, "cancelled", exit 130 | — | unknown | |

### visa read
Skipped: JSON vs table (there is no output option); config dir not writable.

| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VI-read-01 | a response pending on current device | `visa read` | response printed, exit 0 | — | no | |
| VI-read-02 | response pending on psu1 | `visa read psu1` | response printed, exit 0 | — | no | |
| VI-read-03 | no current device | `visa read` | error saying no current device and how to pick one *(docs silent on the no-current-device error and selection instructions)* | — | no | |
| VI-read-04 | nothing pending (device never answers) | `visa read psu1` | returns after the device timeout saying nothing was read / timed out *(docs silent on the no-response message text)* | — | unknown | UNTRUE |
| VI-read-05 | unknown alias | `visa read nope` | device-not-found error *(docs silent on the exact error message)* | — | no | |
| VI-read-06 | read repeated after the response was consumed | `visa read` twice | second read times out rather than repeating the old response *(docs silent)* | — | unknown | UNTRUE |
| VI-read-07 | damaged config | `visa read` | config error *(docs silent on that damaged config produces a config error)* | — | unknown | |
| VI-read-08 | read in flight | Ctrl+C | stops, "cancelled" | — | unknown | |

### visa script
Skipped: JSON vs table (there is no output option).

| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VI-script-01 | valid script with a current device selected | `visa script run.scpi` | executes lines in order, prints `!echo` and query output, and exits 0 *(docs silent on execution order, output and exit code)* | — | no | |
| VI-script-02 | valid script with psu1 registered | `visa script run.scpi --device psu1` | runs against psu1 | — | no | |
| VI-script-03 | script file is absent | `visa script missing.scpi` | prints `script file not found`, exits with a usage error, and sends nothing *(docs silent)* | — | no | |
| VI-script-04 | the path is a directory | `visa script somedir` | reports that the path is not a readable file *(docs silent)* | — | yes | UNTRUE |
| VI-script-05 | the file exists but cannot be read because of permissions or locking | `visa script locked.scpi` | prints a `cannot read` error and exits with a usage error like `visa lint` *(docs silent)* | — | unknown | |
| VI-script-06 | the script file is empty | `visa script empty.scpi` | sends nothing and exits 0 *(docs silent)* | — | unknown | |
| VI-script-07 | the script contains an invalid `!` directive | `visa script bad.scpi` | reports a parse error naming the line and sends nothing *(docs silent on the invalid-directive error, line naming and side effect)* | ScpiScriptTests.Parse_rejects_invalid_bang_directive_at_its_line (parser only) | no | |
| VI-script-08 | `!assert` fails partway through the script | `visa script` | stops at that line, names the pattern, line and actual value, and exits non-zero *(docs silent on the failure details and exit code)* | — | no | |
| VI-script-09 | `!values` fails | `visa script` | names the slot and response and exits non-zero *(docs silent on the failure details and exit code)* | ScriptValuesTests.A_response_outside_the_pattern_fails_naming_the_slot_and_the_response | no | |
| VI-script-10 | the device stops answering at line N | `visa script` | stops at line N with a transport exit after sending earlier lines *(docs silent)* | — | no | |
| VI-script-11 | there is no current device and no `--device` option | `visa script run.scpi` | reports an error suggesting `visa use` or `--device` *(docs silent on the missing-device error and suggested alternatives)* | — | no | |
| VI-script-12 | the script is running, for example in `!sleep` | Ctrl+C | stops immediately, prints `cancelled`, exits with the cancelled code, and closes the device session *(docs silent on cancellation behavior, message, exit code and session closure)* | — | unknown | |
| VI-script-13 | no arguments are supplied | `visa script` | reports a usage error *(docs silent)* | — | no | |
| VI-script-14 | the configuration is damaged | `visa script run.scpi` | reports a configuration error and sends nothing *(docs silent on the error and whether anything is sent)* | — | unknown | |

### visa monitor
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VI-monitor-01 | the current device answers | `visa monitor "MEAS:VOLT?"` | prints one timestamped line per second until Ctrl+C | — | no | |
| VI-monitor-02 | the current device answers | `--count 3` | takes exactly 3 samples and exits 0 *(docs silent on the exit code)* | — | no | |
| VI-monitor-03 | the current device answers | `--count 0` | takes no samples, or reports a usage error *(docs silent on whether `--count 0` is accepted or rejected)* | — | yes | UNTRUE |
| VI-monitor-04 | the current device answers | `--count -1` | reports a usage error *(docs silent)* | — | yes | |
| VI-monitor-05 | the current device answers | `--interval 0` / negative | prints `--interval must be positive` and exits with a usage error *(docs silent on the validation message and usage exit)* | — | no | |
| VI-monitor-06 | the current device answers | `--interval abc` | reports a parse error *(docs silent on the parse error)* | — | no | |
| VI-monitor-07 | the current device answers | `--json` | prints one JSON object per sample on stdout | — | no | |
| VI-monitor-08 | the current device answers | `visa monitor "VOLT 5"` with no `?` | reports an invalid-query error and sends nothing *(docs silent on the error message and whether anything is sent)* | — | no | |
| VI-monitor-09 | monitoring is running between samples | Ctrl+C | stops with already printed samples retained and exits 0 or with the cancelled code *(docs silent on sample retention and the cancellation exit code)* | — | no | |
| VI-monitor-10 | monitoring is running with a query in flight | Ctrl+C | stops as cancelled rather than reporting a transport failure *(docs silent)* | — | unknown | UNTRUE |
| VI-monitor-11 | the device stops answering during the run | the monitor is running | reports the timeout, exits with a transport error, and keeps prior samples *(docs silent on the timeout text, exit code and prior samples)* | — | unknown | |
| VI-monitor-12 | there is no current device | `visa monitor "*IDN?"` | reports an error suggesting `visa use` or `--device` *(docs silent on the missing-device error and suggested alternatives)* | — | no | |
| VI-monitor-13 | the named device is unknown | `--device nope` | prints `no device named 'nope'` *(docs silent on the unknown-device message)* | — | no | |
| VI-monitor-14 | the configuration is damaged | `visa monitor` | reports a configuration error *(docs silent on the configuration-error behavior)* | — | unknown | |
| VI-monitor-15 | no arguments are supplied | `visa monitor` | reports a usage error *(docs silent)* | — | no | |

### visa watch
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VI-watch-01 | devices are registered | `visa watch` | shows a live table for every device, refreshed each second until Ctrl+C | — | no | |
| VI-watch-02 | no devices are registered on the first run | `visa watch` | prints `no devices registered to watch` *(docs silent on the no-devices message)* | WatchDevicesCommandHandlerTests.HandleAsync_returns_WatchNoDevices_when_config_has_no_devices | no | |
| VI-watch-03 | one alias is unknown | `visa watch psu1 nope` | prints `no device named 'nope'` *(docs silent on the unknown-device message)* | WatchDevicesCommandHandlerTests.HandleAsync_returns_WatchUnknownDevice_for_missing_alias | no | |
| VI-watch-04 | a named subset of devices is requested | `visa watch psu1` | watches only psu1 | WatchDevicesCommandHandlerTests.HandleAsync_explicit_names_only_probe_subset | no | |
| VI-watch-05 | any device set | `-i 0` | reports that the interval must be positive *(docs silent on the positive-interval validation)* | WatchDevicesCommandHandlerTests.HandleAsync_invalid_interval_is_rejected | no | |
| VI-watch-06 | any device set | `-n 3` | emits exactly 3 ticks | WatchDevicesCommandHandlerTests.HandleAsync_emits_one_tick_per_iteration_up_to_MaxIterations | no | |
| VI-watch-07 | any device set | `-n 0` / negative | emits no ticks or reports a usage error *(docs silent on whether non-positive `-n` values are accepted or rejected)* | — | unknown | |
| VI-watch-08 | any device set | `--json --plain` | reports a mutually exclusive usage error *(docs silent on the mutual-exclusion validation and usage error)* | — | no | |
| VI-watch-09 | any device set | `--json` | prints one NDJSON object per tick | — | no | |
| VI-watch-10 | any device set | `--plain` | prints ANSI-free snapshots | — | no | |
| VI-watch-11 | one device is unreachable or never answers | `visa watch` | shows that row as down or timed out while the other rows keep updating *(docs silent on the down/timeout display and continued updates)* | — | unknown | UNTRUE |
| VI-watch-12 | watching is running | Ctrl+C | stops, restores the terminal, and exits 0 *(docs silent on terminal restoration and exit code)* | WatchDevicesCommandHandlerTests.HandleAsync_returns_success_on_cancellation_without_throwing (handler only) | no | |
| VI-watch-13 | the configuration is damaged | `visa watch` | reports a configuration error *(docs silent on the configuration-error behavior)* | — | unknown | |

### visa lint
Skipped: device, network, and config states (lint touches no device and no config).

| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| VI-lint-01 | clean script | `visa lint ok.scpi` | "<path>: no findings", exit 0 *(docs silent on the no-findings message)* | VisaLintCommandRenderTests.RenderPlain_emits_no_findings_line_for_empty_input (render only) | no | |
| VI-lint-02 | script with unknown root | `visa lint x.scpi` | warning with path:line, exit 0 *(docs silent on the warning format)* | DefaultScriptLinterTests.LintAsync_flags_unknown_root_with_warning; VisaLintCommandRenderTests.RenderPlain_includes_path_line_severity_message_and_snippet | no | |
| VI-lint-03 | as above | `--json` | JSON array on stdout | VisaLintCommandRenderTests.RenderJson_emits_a_parseable_array_with_normalised_keys | no | |
| VI-lint-04 | clean script | `--json` | `[]` *(docs silent on the exact empty JSON value)* | — | unknown | |
| VI-lint-05 | file absent | `visa lint missing.scpi` | "cannot read" error, usage exit *(docs silent on the cannot-read message)* | — | no | |
| VI-lint-06 | file unreadable | `visa lint locked.scpi` | "cannot read" error, usage exit *(docs silent on the cannot-read message)* | — | no | |
| VI-lint-07 | empty file | `visa lint empty.scpi` | no findings, exit 0 *(docs silent on the no-findings result)* | DefaultScriptLinterTests.LintAsync_returns_no_findings_for_empty_script | no | |
| VI-lint-08 | invalid directive | `visa lint bad.scpi` | parse error naming the line, usage exit *(docs silent on the line identification)* | — | no | |
| VI-lint-09 | no args | `visa lint` | usage error *(docs silent)* | — | no | |

## Mock

### mock scenario list
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-slist-01 | first run, no scenarios dir | `mock scenario list` | prints `(no scenarios)`, exit 0 *(docs silent)* | — | no | |
| MK-slist-02 | two scenarios exist | `mock scenario list` | one name per line, sorted, exit 0 *(docs silent on the ordering, line format and exit code)* | — | no | |
| MK-slist-03 | two scenarios exist | `mock scenario list --json` | `{"scenarios":[...]}` parseable JSON, exit 0 *(docs silent on the JSON shape and exit code)* | — | no | |
| MK-slist-04 | no scenarios | `mock scenario list --json` | `{"scenarios":[]}` not null, exit 0 *(docs silent on the empty JSON shape and exit code)* | — | no | |
| MK-slist-05 | a scenario file is damaged TOML | `mock scenario list` | the scenario still listed by name (list reads names only); damage shown at `show` *(docs silent on damaged-file handling and show behavior)* | — | no | |
| MK-slist-06 | a file in the dir has a stem that is not a valid name | `mock scenario list` | that file is not listed and nothing fails *(docs silent on invalid-file handling)* | — | no | |
| MK-slist-07 | scenarios dir not readable | `mock scenario list` | error naming storage failure, non-zero exit *(docs silent)* | — | no | |

Skipped: table vs JSON cannot differ on error paths (the error goes to stderr in both).

### mock scenario create
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-screate-01 | first run, no dir | `create demo` | dir created lazily, `created scenario demo`, exit 0; `show demo` has scene `default`, no rules *(docs silent on the created message and exit code)* | CreateScenarioCommandHandlerTests.Create_without_initial_uses_synthetic_default_scene | no | |
| MK-screate-02 | none | `create demo --initial idle` | only scene `idle`, initial = idle *(docs silent on the persisted initial value)* | CreateScenarioCommandHandlerTests.Create_with_initial_uses_named_scene_as_only_scene | no | |
| MK-screate-03 | none | `create demo --idn "A,B,C,D" --initial idle` | both stored | CreateScenarioCommandHandlerTests.Create_with_initial_and_idn_preserves_both | no | |
| MK-screate-04 | none | `create demo --unmatched fail` | policy stored; `show` prints `unmatched: fail` *(docs silent on the show output)* | CreateScenarioCommandHandlerTests.Create_stores_the_unmatched_policy | no | |
| MK-screate-05 | none | `create demo --unmatched maybe` | parse error listing `echo`/`fail`, nothing written *(docs silent on the parse error and write behavior)* | — | no | |
| MK-screate-06 | none | `create "bad name!"` | `error: invalid scenario name`, usage exit, nothing written *(docs silent on the message, exit code and write behavior)* | — | no | |
| MK-screate-07 | none | `create demo --initial "bad!"` | invalid initial scene error, nothing written *(docs silent on the error and write behavior)* | CreateScenarioCommandHandlerTests.Create_with_invalid_initial_scene_name_fails_specifically | no | |
| MK-screate-08 | `demo` exists with rules | `create demo` (repeat) | refused `already exists`; existing rules untouched *(docs silent on the message and preservation of existing rules)* | — | no | DATA |
| MK-screate-09 | none | `create` (no args) | usage error: name required *(docs silent)* | — | no | |
| MK-screate-10 | scenarios dir not writable | `create demo` | `scenario storage failed`, non-zero exit *(docs silent on the message and exit code)* | — | no | |

### mock scenario remove
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-sremove-01 | `demo` exists, unbound | `remove demo` | file gone, `removed scenario demo`, exit 0 *(docs silent on the message and exit code)* | — (ConfigMutatedWiringTests asserts audit only) | no | |
| MK-sremove-02 | `demo` absent | `remove demo` | `scenario 'demo' not found`, non-zero *(docs silent on the message and exit code)* | — | no | |
| MK-sremove-03 | `demo` removed once | `remove demo` again | not found, non-zero *(docs silent on the exit code)* | — | no | |
| MK-sremove-04 | invalid name | `remove "bad!"` | invalid name, usage exit *(docs silent on the usage exit)* | — | no | |
| MK-sremove-05 | `demo` bound to device `psu1` via `activate` | `remove demo` | refused while active; file and binding kept *(docs silent on the preserved file and binding)* | — | yes | DATA, UNTRUE |
| MK-sremove-06 | `demo` served by `mock serve` (device `MOCK::INSTR` bound to it) | `remove demo` | refused, naming the binding / the `mock unserve` to run first *(docs silent on the refusal and required command)* | — | yes | DATA, UNTRUE |
| MK-sremove-07 | `demo` file damaged TOML | `remove demo` | removed (user can delete a broken scenario) *(docs silent on damaged-file handling)* | — | no | |
| MK-sremove-08 | dir not writable | `remove demo` | storage failure, file kept, non-zero *(docs silent on file preservation and exit code)* | — | no | |
| MK-sremove-09 | none | `remove` (no args) | usage error *(docs silent)* | — | no | |

### mock scenario show
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-sshow-01 | multi-scene scenario with transitions and srq | `show demo` | name, initial, idn, each scene with numbered rules, `-> [scene]`, `(srq 0xNN)` *(docs silent on the show formatting)* | MockRuleCommandSrqTests.Show_renders_the_status_byte_a_rule_raises (srq only) | no | |
| MK-sshow-02 | scenario with no rules | `show demo` | `(no rules)` under the scene *(docs silent on the show message)* | — | no | |
| MK-sshow-03 | `demo` absent | `show demo` | not found, non-zero *(docs silent)* | — | no | |
| MK-sshow-04 | `demo` file is invalid TOML | `show demo` | error that says the file is damaged and where; prints only `scenario storage failed` *(docs silent)* | — | unknown | |
| MK-sshow-05 | v0.1.x flat-format file | `show demo` | loads as single `default` scene | TomlScenarioParserTests.V0_1_flat_TOML_loads_as_single_default_scene | no | |
| MK-sshow-06 | file names an initial scene it lacks | `show demo` | parse failure, non-zero *(docs silent)* | TomlScenarioParserTests.Invalid_initial_scene_reference_surfaces_a_parse_failure | no | |
| MK-sshow-07 | none | `show` (no args) | usage error *(docs silent)* | — | no | |

Skipped: there is no `--json` on show, so table/JSON does not apply.

### mock scenario activate
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-sact-01 | `demo` exists, current device `psu1` (`visa use`) | `activate demo` | binds psu1→demo, `activated scenario demo`, exit 0 *(docs silent on the success message and exit code)* | — | no | |
| MK-sact-02 | `demo` exists, device `dmm0` registered | `activate demo --for dmm0` | binds dmm0→demo | — | no | |
| MK-sact-03 | no current device | `activate demo` | `no device selected. pass --for ...`, usage exit *(docs silent on the exact message and usage exit)* | — | no | |
| MK-sact-04 | `demo` absent | `activate demo --for psu1` | not found, binding unchanged *(docs silent on the unchanged binding)* | — | no | |
| MK-sact-05 | `--for` names no registered device | `activate demo --for ghost` | refused: no device named `ghost`, binding not written *(docs silent on the exact message and binding persistence)* | — | unknown | UNTRUE |
| MK-sact-06 | `--for "bad!"` | `activate` | invalid device name, usage exit *(docs silent on the usage exit)* | — | no | |
| MK-sact-07 | psu1 already bound to `other` | `activate demo --for psu1` | binding replaced by demo *(docs silent on replacement behavior)* | — | no | |
| MK-sact-08 | gateway serving psu1 | `activate demo --for psu1` | next request on open connection answers from demo | SessionScenarioBindingRefresherTests.ChangedBinding_ReActivatesToNewScenario | no | |
| MK-sact-09 | session file damaged JSON | `activate demo --for psu1` | `scenario / session storage failed`, non-zero, session file not overwritten *(docs silent on the exact message, non-zero exit, and file preservation)* | — | unknown | DATA |
| MK-sact-10 | older session with legacy `active_scenario` | `activate demo` | legacy promoted, new binding added | — | unknown | |
| MK-sact-11 | `demo` file damaged | `activate demo --for psu1` | refused because scenario cannot load; activate only checks existence *(docs silent on the damaged-file behavior and existence-only check)* | — | unknown | UNTRUE |

### mock scenario deactivate
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-sdeact-01 | psu1 bound, current device psu1 | `deactivate` | binding cleared, `scenario deactivated` *(docs silent on the success message)* | FakeBackendScenarioTests.DeactivateScenario_RestoresDefaultBehavior (backend side only) | no | |
| MK-sdeact-02 | dmm0 bound | `deactivate --for dmm0` | only dmm0 cleared | — | no | |
| MK-sdeact-03 | nothing bound | `deactivate --for psu1` (repeat) | success no-op *(docs silent)* | — | no | |
| MK-sdeact-04 | no current device | `deactivate` | no device selected, usage exit *(docs silent on the no-device message and usage exit)* | — | no | |
| MK-sdeact-05 | gateway serving psu1 | `deactivate --for psu1` | gateway stops using mock on next request | SessionScenarioBindingRefresherTests.NoBindingInSession_DeactivatesExistingBinding | no | |
| MK-sdeact-06 | session damaged | `deactivate` | storage failure, non-zero *(docs silent)* | — | no | |

### mock scenario list-active
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-slact-01 | no bindings | `list-active` | `(no active scenarios)`, exit 0 *(docs silent on the empty output and exit code)* | — | no | |
| MK-slact-02 | two bindings, one is current device | `list-active` | `dev -> scn`, current marked `*` *(docs silent on the output format and current marker)* | — | no | |
| MK-slact-03 | two bindings | `list-active --json` | `{"bindings":[{device,scenario}...]}` *(docs silent on the JSON schema)* | — | no | |
| MK-slact-04 | binding names a scenario since removed | `list-active` | binding shown and flagged as missing scenario *(docs silent on the missing-scenario flag)* | — | unknown | UNTRUE |
| MK-slact-05 | session damaged | `list-active` | storage failure, non-zero *(docs silent)* | — | no | |

### mock scenario record
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-srec-01 | device psu1 current, script with 2 queries 1 write | `record demo --from-script s.scpi` | 3 rules appended (queries as respond, write as ack); count printed *(docs silent on the rule actions and printed count)* | — | no | |
| MK-srec-02 | script path missing | `record demo --from-script nope` | `script file not found`, usage exit, scenario untouched *(docs silent on the message, exit code, and scenario preservation)* | — | no | |
| MK-srec-03 | no `--from-script` | `record demo` | parse error: option required *(docs silent on the parse-error wording)* | — | no | |
| MK-srec-04 | script syntax error | `record` | parse error with location, nothing recorded *(docs silent on the error location)* | — | no | |
| MK-srec-05 | no current device, no default | `record demo --from-script s` | `no current device. Use visa use ...`, usage exit *(docs silent on the message and usage exit)* | — | no | |
| MK-srec-06 | `--device ghost` | `record` | `no device named 'ghost'` *(docs silent on the error message)* | — | no | |
| MK-srec-07 | psu1 has an active scenario binding (playback) | record into demo on psu1 | refused: recording and playback are mutually exclusive | — | yes | UNTRUE |
| MK-srec-08 | `demo` does not exist | `record` | scenario created and filled *(docs silent on scenario creation and filling)* | — | no | |
| MK-srec-09 | `demo` already has rules | `record` again | rules are appended, not replaced | — | unknown | DATA |
| MK-srec-10 | long script | Ctrl+C mid-run | scenario left as before, or the partial count reported *(docs silent on rollback versus partial-count behavior)* | — | unknown | DATA, UNTRUE |
| MK-srec-11 | transport fails on 3rd directive | `record` | transport error; rules already recorded are reported or rolled back *(docs silent on failure handling and rollback/reporting)* | — | unknown | UNTRUE |
| MK-srec-12 | success | `record` | message counts rules, not `scene(s)` *(docs silent on the success message and whether it counts rules or scenes)* | — | yes | UNTRUE |
| MK-srec-13 | `demo` file damaged | `record` | storage failure, damaged file not overwritten *(docs silent on the storage error and file preservation)* | — | no | DATA |
| MK-srec-14 | two `record` into same scenario at once | `record` ×2 | unsupported; user expects refusal, not lost rules *(docs silent on concurrency refusal and lost-rule behavior)* | — | unknown | DATA |

### mock scenario import
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-simp-01 | one device appears in the capture | `import cap.ndjson --name demo` | `imported 'demo' with N scene(s) for device 'x'` *(docs silent on the success message text)* | ImportScenarioFromTrafficCommandHandlerTests.HandleAsync_happy_path_persists_scenario_with_supplied_name | no | |
| MK-simp-02 | the capture spans two devices | import without `--device` | refused while naming the devices and asking to rerun with `--device` *(docs silent on the refusal message and device names)* | TrafficScenarioConverterTests.Convert_returns_MultipleDevices_when_unfiltered_capture_spans_two_devices | no | |
| MK-simp-03 | two devices appear in the capture | import with `--device a` | only device a's events are imported | TrafficScenarioConverterTests.Convert_with_deviceFilter_only_includes_matching_events | no | |
| MK-simp-04 | `--device` matches nothing | import | `no Write/Query events for device` *(docs silent)* | TrafficScenarioConverterTests.Convert_returns_NoScenes_when_filter_excludes_everything | no | |
| MK-simp-05 | the capture path is missing or unreadable | import | `cannot read capture`, usage exit, and nothing is stored *(docs silent)* | ImportScenarioFromTrafficCommandHandlerTests.HandleAsync_reader_io_failure_collapses_to_ImportTrafficIoFailure | no | |
| MK-simp-06 | `--name` is invalid | import | invalid scenario name *(docs silent)* | ImportScenarioFromTrafficCommandHandlerTests.HandleAsync_invalid_scenario_name_surfaces_specifically | no | |
| MK-simp-07 | `demo` already exists | import without `--force` | the import is refused, the existing scenario is untouched, and the message says to use `--force` *(docs silent on the refusal, unchanged data, and message)* | — | no | DATA |
| MK-simp-08 | `demo` already exists | import with `--force` | the existing scenario is replaced | — | no | |
| MK-simp-09 | `demo` exists and is bound and served | import with `--force` | the scenario is replaced and the serving gateway answers from the new content on its next connection *(docs silent)* | — | unknown | |
| MK-simp-10 | the capture contains malformed lines | import | malformed lines are reported or the import is refused *(docs silent)* | — | unknown | UNTRUE |
| MK-simp-11 | the capture contains only failed events or `Open`/`Close` events | import | `no replayable Write/Query events` *(docs silent)* | TrafficScenarioConverterTests.Convert_skips_failed_events | no | |
| MK-simp-12 | no `--name` is supplied | import | a parse error says the option is required *(docs silent on the parse-error behavior)* | — | no | |

### mock scene add
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-scadd-01 | `demo` exists | `scene add demo armed` | an empty scene is added | — (audit only) | no | |
| MK-scadd-02 | the scene already exists | `scene add demo armed` again | the add is refused and the existing rules are kept *(docs silent)* | — | no | DATA |
| MK-scadd-03 | the scenario is absent | `scene add ghost armed` | scenario not found *(docs silent)* | — | no | |
| MK-scadd-04 | the scene name is invalid | `scene add demo "bad!"` | invalid scene name *(docs silent)* | — | no | |
| MK-scadd-05 | the scenario file is damaged | scene add | a storage failure occurs and the file is not overwritten *(docs silent)* | — | no | DATA |
| MK-scadd-06 | no scenario and scene arguments are supplied | `scene add demo` with one argument | a usage error occurs *(docs silent on the usage-error behavior)* | — | no | |

### mock scene remove
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-scrm-01 | `armed` is not the initial scene | `scene remove demo armed` | the scene is removed | — (audit only) | no | |
| MK-scrm-02 | `idle` is the initial scene | `scene remove demo idle` | the removal is refused because it is the initial scene *(docs silent on the refusal of initial-scene removal)* | — | no | |
| MK-scrm-03 | the scene is absent | `scene remove demo ghost` | not found *(docs silent)* | — | no | |
| MK-scrm-04 | another rule has `--transition-to armed` | `scene remove demo armed` | the removal is refused or warns that a rule still transitions there *(docs silent on the refusal or warning when removing a transition target)* | — | yes | UNTRUE |
| MK-scrm-05 | the scenario is absent | scene remove | scenario not found *(docs silent)* | — | no | |

### mock rule add
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-radd-01 | `demo` exists | `rule add demo --match "MEAS?" --respond 1.0` | the rule is appended to the initial scene | — | no | |
| MK-radd-02 | the `armed` scene exists | `rule add demo --in armed` | the rule is appended to `armed` | — | no | |
| MK-radd-03 | `--in ghost` names an absent scene | rule add | `scene 'ghost' not found (use scene add first)` *(docs silent on the not-found message)* | — | no | |
| MK-radd-04 | none or two of `--respond`, `--ack`, and `--fail` are supplied | rule add | `specify exactly one of` | — | no | |
| MK-radd-05 | no `--match` is supplied | rule add | a parse error says the option is required *(docs silent on the parse-error behavior)* | — | no | |
| MK-radd-06 | the `--srq` value is `0x60` or `96` | rule add with `--srq 0x60` or `96` | the value is stored | MockRuleCommandSrqTests.Srq_option_accepts_decimal_and_hex | no | |
| MK-radd-07 | the `--srq` value is `300` | rule add with `--srq 300` | the value is refused and nothing is written *(docs silent on nothing being written)* | MockRuleCommandSrqTests.Srq_out_of_range_is_refused_and_nothing_is_written | no | |
| MK-radd-08 | scene `ghost` is absent | rule add with `--transition-to ghost` | the add is refused because the target scene must exist | — | yes | UNTRUE |
| MK-radd-09 | `--fail bogus` is supplied | rule add with `--fail bogus` | the value is refused because only `transport_timeout` and `transport_disconnected` are allowed | — | unknown | UNTRUE |
| MK-radd-10 | the scenario is absent | rule add | scenario not found *(docs silent)* | — | no | |
| MK-radd-11 | the same `--match` is added twice | rule add twice | the second rule is added, with a warning that it shadows or duplicates the first *(docs silent)* | — | unknown | |
| MK-radd-12 | the scenario file is damaged | rule add | a storage failure occurs and the file is not overwritten *(docs silent)* | — | no | DATA |

### mock rule remove
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-rrm-01 | the initial scene contains two rules | `rule remove demo 1` | the first rule is removed and the second becomes rule 1 *(docs silent on the remaining rule being renumbered)* | — (audit only) | no | |
| MK-rrm-02 | the initial scene contains two rules | the index is `0`, `3`, or `-1` | `out of range (1..2)` *(docs silent on the range and message text)* | — | no | |
| MK-rrm-03 | the index is `abc` | rule remove | a parse error occurs *(docs silent on the parse-error behavior)* | — | no | |
| MK-rrm-04 | `--in ghost` names an absent scene | rule remove | scene not found *(docs silent on the not-found result)* | — | no | |
| MK-rrm-05 | the scenario is absent | rule remove | not found *(docs silent)* | — | no | |

### mock received
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-recv-01 | capture with writes for psu1 | `received psu1` | last write, exit 0 *(docs silent on the exit code)* | MockReceivedWritesCommandRenderTests.Default_prints_only_the_last_write_and_succeeds | no | |
| MK-recv-02 | | `--all` | every write oldest first | MockReceivedWritesCommandRenderTests.All_prints_every_write_in_order | no | |
| MK-recv-03 | no matching write | `received psu1` | nothing, non-zero *(docs silent)* | MockReceivedWritesCommandRenderTests.Empty_writes_nothing_and_returns_nonzero | no | |
| MK-recv-04 | | `--count` at 0 | prints 0, exit 0 | MockReceivedWritesCommandRenderTests.Count_prints_the_number_and_succeeds_even_at_zero | no | |
| MK-recv-05 | | `--match :VOLT` / `--exact ":VOLT 24.000"` | substring / exact filter | MockReceivedWritesQueryHandlerTests.Exact_filter_matches_only_the_full_scpi | no | |
| MK-recv-06 | | `--match` and `--exact` together | refused | — | unknown | |
| MK-recv-07 | | `--json` (default/all/empty/count) | parseable array / count object *(docs silent on the JSON shapes)* | MockReceivedWritesCommandRenderTests.Json_all_emits_a_parseable_array | no | |
| MK-recv-08 | no IVICLI_CAPTURE, no `--capture` | received | error saying no capture configured *(docs silent on the error message)* | — | unknown | |
| MK-recv-09 | capture unreadable | received | io failure *(docs silent)* | MockReceivedWritesQueryHandlerTests.Unreadable_capture_surfaces_an_io_failure | no | |
| MK-recv-10 | invalid alias | received | refused *(docs silent)* | MockReceivedWritesQueryHandlerTests.Invalid_device_alias_is_rejected | no | |
| MK-recv-11 | writes for other devices | received psu1 | not reported *(docs silent on filtering out other devices)* | MockReceivedWritesCaptureRoundTripTests.Writes_for_other_devices_are_not_reported | no | |

### mock serve
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-serve-01 | `demo` exists, fresh config | `serve demo --type socket` | registers device/binding/server/route, prints resource, runs foreground | ServeMockCommandHandlerTests.A_first_run_registers_a_bound_mock_device_a_server_and_its_route | no | |
| MK-serve-02 | | each type without --port | default ports 5025/4880/1024/3240 | ServeMockCommandHandlerTests.Each_type_takes_its_default_port_and_endpoint | no | |
| MK-serve-03 | | no `--type` | parse error | MockServeCommandTests.Serve_requires_a_type | no | |
| MK-serve-04 | | `--type foo` / `--profile foo` | refused | ServeMockCommandHandlerTests.A_type_other_than_the_four_is_refused | no | |
| MK-serve-05 | scenario absent | serve | refused, nothing registered (ADR 0056 §1) *(docs silent on nothing registered)* | ServeMockCommandHandlerTests.A_scenario_that_does_not_exist_is_refused | no | |
| MK-serve-06 | `--alias` names a real device | serve | refused by name, nothing changed (§3) | ServeMockCommandHandlerTests.A_device_with_a_transport_is_refused_by_name | no | DATA |
| MK-serve-07 | same alias bound to other scenario | serve | refused | ServeMockCommandHandlerTests.A_mock_device_bound_to_another_scenario_is_refused | no | |
| MK-serve-08 | server with that name differs in port | serve | refused | ServeMockCommandHandlerTests.A_server_that_differs_in_type_bind_or_port_is_refused | no | |
| MK-serve-09 | server already running | serve again | refused, record kept (§6) | ServeMockCommandHandlerTests.A_server_whose_recorded_process_runs_is_refused_and_its_record_kept | no | UNTRUE |
| MK-serve-10 | stopped earlier | serve again | reuses all entries, changes nothing *(docs silent on reuse of all entries after stopping)* | ServeMockCommandHandlerTests.A_second_run_reuses_every_entry_and_changes_nothing | no | |
| MK-serve-11 | after `deactivate` | serve again | binds again (ADR 0056 Consequences) | ServeMockCommandHandlerTests.An_unbound_mock_device_is_bound_again | no | |
| MK-serve-12 | running | Ctrl+C | server stops, entries kept for `unserve`/rerun, exit 0 *(docs silent on entries kept and exit code)* | StartServerLifecycleAuditTests.Cancelled_run_emits_start_then_stop (audit only) | unknown | |
| MK-serve-13 | port already in use | serve | bind error, no stale "running" record *(docs silent)* | — | unknown | UNTRUE |
| MK-serve-14 | `--alias ivi-management-api` | serve | refused | ServeMockCommandHandlerTests.The_management_api_name_is_refused | no | |
| MK-serve-15 | session save fails | serve | error; entries remain registered (as pinned) *(docs silent)* | ServeMockCommandHandlerTests.A_failed_session_save_leaves_the_entries_registered | no | |

### mock unserve
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| MK-unserve-01 | served then stopped | `unserve mock-socket-5025` | device, binding, server, route removed; scenario kept | UnserveMockCommandHandlerTests.It_removes_the_device_its_binding_the_server_and_its_route | no | |
| MK-unserve-02 | name unknown | unserve | refused | UnserveMockCommandHandlerTests.A_name_with_no_device_is_refused | no | |
| MK-unserve-03 | device has a real transport | unserve | refused | UnserveMockCommandHandlerTests.A_device_with_a_transport_is_refused | no | DATA |
| MK-unserve-04 | server running | unserve | refused, record kept *(docs silent on the record being kept)* | UnserveMockCommandHandlerTests.A_running_server_is_refused_and_its_record_kept | no | |
| MK-unserve-05 | server has extra route | unserve | refused, left to `server` *(docs silent on leaving it to `server`)* | UnserveMockCommandHandlerTests.A_server_with_two_routes_is_refused | no | DATA |
| MK-unserve-06 | already unserved | unserve again | refused: no device | UnserveMockCommandHandlerTests.A_name_with_no_device_is_refused | no | |
| MK-unserve-07 | default device was the mock | unserve | default cleared | UnserveMockCommandHandlerTests.The_default_device_is_cleared_when_it_named_the_device | no | |
| MK-unserve-08 | none | `unserve` (no args) | usage error | MockUnserveCommandTests.Unserve_takes_one_name | no | |

## Gateway servers

### server list
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-list-01 | no config file (first run) | `server list` | says no servers are configured, exit 0 *(docs silent)* | — | unknown | |
| SV-list-02 | two servers configured | `server list` | one line per server with name, type, bind:port *(docs silent on the listing format)* | — | unknown | |
| SV-list-03 | config.toml is invalid TOML | `server list` | error naming the config as unreadable, non-zero exit; file untouched *(docs silent on the error text, exit code, and file preservation)* | — | unknown | DATA |
| SV-list-04 | config from an older version (no servers table) | `server list` | treated as no servers, exit 0 *(docs silent on handling a missing servers table)* | — | unknown | |

Skipped: extra arguments/flags (the parser rejects them); JSON output (there is no `--json` on this command).

### server add
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-add-01 | no configuration | `server add gw --type socket` | server saved with bind 127.0.0.1, port 5025; "added server gw" *(docs silent on the saved message and persistence)* | ServerCommandAddTests.Omitting_the_port_uses_the_type_default (port only) | no | |
| SV-add-02 | no configuration | `server add gw --type hislip` / `--type usbip` | port 4880 / 3240 | ServerCommandAddTests.Omitting_the_port_uses_the_type_default | no | |
| SV-add-03 | no configuration | `server add gw --type vxi11` (no --port) | saved with the type's usual port (portmapper 111) or a clear "--port required" *(docs silent on the vxi11 port or required-option error)* | — | yes | |
| SV-add-04 | no configuration | `server add gw --type local` (no --port) | saved; port irrelevant for local *(docs silent on local port behavior and persistence)* | — | yes | |
| SV-add-05 | any configuration | `server add gw` (no --type) | usage error: --type required *(docs silent on the usage-error behavior)* | — | unknown | |
| SV-add-06 | any configuration | `server add gw --type ftp` | error "unknown server type", nothing written *(docs silent on the error message and write behavior)* | — | unknown | |
| SV-add-07 | any configuration | `server add gw --type socket --port 70000` / `--port 0` / `--port abc` | error invalid port, nothing written *(docs silent on invalid-port handling and write behavior)* | — | unknown | |
| SV-add-08 | any configuration | `server add gw --type socket --bind not-an-ip` | error invalid bind, nothing written *(docs silent on invalid-bind handling and write behavior)* | — | unknown | |
| SV-add-09 | any configuration | `server add "bad name!" --type socket` | error invalid server name *(docs silent on server-name validation and error text)* | — | unknown | |
| SV-add-10 | gw exists | `server add gw --type socket` again | error "already exists", existing entry unchanged *(docs silent on the direct `server add` duplicate message and unchanged-entry guarantee)* | — | unknown | DATA |
| SV-add-11 | gw1 on 127.0.0.1:5025 exists | `server add gw2 --type socket` (same port) | warning or refusal that the port collides *(docs silent on port-collision handling)* | — | unknown | |
| SV-add-12 | configuration directory is not writable | `server add gw --type socket` | error config storage failed, non-zero; no "added" message *(docs silent on storage-error behavior and success-message suppression)* | — | unknown | UNTRUE |
| SV-add-13 | configuration is invalid TOML | `server add ...` | error; damaged file not overwritten *(docs silent on invalid-configuration handling and file preservation)* | — | unknown | DATA |
| SV-add-14 | any configuration | `server add` (no args) | usage error naming missing name/--type *(docs silent on the usage error and its message)* | — | unknown | |

### server remove
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-remove-01 | gw exists with no routes | `server remove gw` | removed; "removed server gw" *(docs silent on the success message)* | ConfigMutatedWiringTests (audit only) | unknown | |
| SV-remove-02 | gw has routes | `server remove gw` | server and its routes removed | — | unknown | DATA |
| SV-remove-03 | gw is running (`server start gw` in another terminal) | `server remove gw` | refused or warned "server is running; stop it first" *(docs silent on running-server handling)* | — | yes | UNTRUE |
| SV-remove-04 | no gw | `server remove gw` | error "no such server", non-zero *(docs silent on the missing-server message)* | — | unknown | |
| SV-remove-05 | gw was already removed | `server remove gw` again | error "no such server" *(docs silent on the missing-server message)* | — | unknown | |
| SV-remove-06 | configuration is not writable or invalid | `server remove gw` | error; no "removed" message; file untouched *(docs silent on removal-error behavior and file preservation)* | — | unknown | UNTRUE |
| SV-remove-07 | any configuration | `server remove` (no args) | usage error *(docs silent on the usage-error behavior)* | — | unknown | |

### server route list
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-rlist-01 | no routes | `server route list` | says none *(docs silent on the empty-listing message)* | ServerRouteCommandRenderTests.An_empty_listing_says_so | no | |
| SV-rlist-02 | routes exist (usbtmc and cdc-acm) | `server route list` | server, endpoint, device, and profile where not default *(docs silent on the listing fields and rendering)* | ServerRouteCommandRenderTests.A_mixed_listing_marks_only_the_route_that_chose | no | |
| SV-rlist-03 | configuration is invalid | `server route list` | error, non-zero *(docs silent on invalid-configuration handling)* | — | unknown | |

### server route add
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-radd-01 | server gw and device dmm exist | `server route add gw hislip0 dmm` | route saved with profile usbtmc *(docs silent on route persistence)* | ServerRouteCommandProfileTests.Adding_a_route_without_the_option_exports_the_instrument_profile | no | |
| SV-radd-02 | usbip server exists | `server route add gw hislip0 dmm --profile cdc-acm` | route saved with cdc-acm *(docs silent on route persistence)* | ServerRouteCommandProfileTests.Adding_a_route_with_the_serial_profile_records_it | no | |
| SV-radd-03 | any configuration | `server route add gw hislip0 dmm --profile foo` | refused, nothing written *(docs silent on invalid-profile handling and write behavior)* | ServerRouteCommandProfileTests.An_unknown_profile_is_refused_and_nothing_is_written | no | |
| SV-radd-04 | server gw does not exist | `server route add gw hislip0 dmm` | error server missing, nothing written *(docs silent on missing-server handling and write behavior)* | — | unknown | |
| SV-radd-05 | device dmm does not exist | `server route add gw hislip0 dmm` | error device missing, nothing written *(docs silent on missing-device handling and write behavior)* | — | unknown | |
| SV-radd-06 | route gw/hislip0 exists | add the same endpoint again | error duplicate; existing route unchanged *(docs silent on duplicate-route handling)* | — | unknown | DATA |
| SV-radd-07 | any configuration | malformed endpoint / device name | error naming the bad argument *(docs silent on malformed-argument handling and error text)* | — | unknown | |
| SV-radd-08 | gw is running | `server route add ...` | told the running server does not pick it up until restart *(docs silent on running-server route refresh behavior)* | — | unknown | UNTRUE |
| SV-radd-09 | any configuration | fewer than 3 args | usage error *(docs silent on the usage-error behavior)* | — | unknown | |

### server route remove
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-rrm-01 | route gw/hislip0 exists | `server route remove gw hislip0` | removed | ConfigMutatedWiringTests (audit only) | unknown | |
| SV-rrm-02 | no such route | `server route remove gw hislip0` | error not found, non-zero *(docs silent on not-found handling)* | — | unknown | |
| SV-rrm-03 | malformed endpoint | `server route remove gw hislip0` | error invalid endpoint *(docs silent on invalid-endpoint handling and error text)* | — | unknown | |
| SV-rrm-04 | configuration is not writable | `server route remove gw hislip0` | error; no success message *(docs silent on write-error handling and success-message suppression)* | — | unknown | UNTRUE |

### server start
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-start-01 | gw configured on 127.0.0.1, port free | `server start gw` | listens in foreground; `status` shows running pid *(docs silent on the running-pid status format)* | — | unknown | |
| SV-start-02 | gw running | Ctrl+C | stops, PID file removed, exit 0; audit start→stop *(docs silent on PID file removal and exit code)* | StartServerLifecycleAuditTests.Cancelled_run_emits_start_then_stop (audit only) | unknown | |
| SV-start-03 | port already in use by another program | `server start gw` | error "port in use" naming the port, non-zero, no PID file left *(docs silent on the error text, port naming and exit code)* | StartServerLifecycleAuditTests.Failed_run_emits_start_then_crashed (audit only) | unknown | |
| SV-start-04 | gw already running in another terminal | `server start gw` again | refused "already running (pid N)"; first instance and its PID file kept *(docs silent)* | — | yes | UNTRUE |
| SV-start-05 | no gw | `server start gw` | error "no such server" *(docs silent)* | — | unknown | |
| SV-start-06 | any | `server start "bad!"` | error invalid name *(docs silent on the invalid-name message)* | — | unknown | |
| SV-start-07 | stale PID file from crash | `server start gw` | starts, replaces stale PID file | — | unknown | |
| SV-start-08 | config invalid | `server start gw` | config error, non-zero *(docs silent)* | — | unknown | |
| SV-start-09 | gw has no routes | `server start gw` | starts, or warns nothing is routed *(docs silent on whether it warns about no routes)* | — | unknown | |
| SV-start-10 | any | `server start` (no args) | usage error | — | unknown | |

### server stop
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-stop-01 | gw running | `server stop gw` | process ends, "stopped server gw (pid N)", status then stopped *(docs silent on the confirmation message and stopped status)* | StopServerCommandHandlerTests.HandleAsync_returns_entry_when_server_running (handler only) | unknown | |
| SV-stop-02 | gw not running, no PID file | `server stop gw` | error "not running", non-zero *(docs silent)* | StopServerCommandHandlerTests.HandleAsync_fails_with_NotRunning_when_no_pid_file | no | |
| SV-stop-03 | no gw in config | `server stop gw` | error "no such server" *(docs silent)* | StopServerCommandHandlerTests.HandleAsync_fails_with_Unknown_when_server_absent_from_config | no | |
| SV-stop-04 | stale PID file after crash, PID dead | `server stop gw` | stale file cleared; told it was not running *(docs silent)* | — | unknown | |
| SV-stop-05 | stale PID file after crash, PID reused by an unrelated process | `server stop gw` | unrelated process left alone; stale file cleared; told it was not running *(docs silent)* | — | yes | DATA, UNTRUE |
| SV-stop-06 | gw running, then `server remove gw` | `server stop gw` | stops the still-running process *(docs silent)* | — | yes | UNTRUE |
| SV-stop-07 | invalid name | `server stop "bad!"` | error invalid name *(docs silent on the invalid-name message)* | StopServerCommandHandlerTests.HandleAsync_fails_with_InvalidName_when_name_is_garbage | no | |
| SV-stop-08 | gw started twice (SV-start-04) | `server stop gw` | stops the running instance *(docs silent)* | — | yes | UNTRUE |

### server status
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-status-01 | no config | `server status` | servers (none), routes (none) *(docs silent on the empty output for servers and routes)* | — | unknown | |
| SV-status-02 | gw running | `server status` | gw [running pid N] *(docs silent on the running-pid output format)* | — | unknown | |
| SV-status-03 | gw stopped | `server status` | gw [stopped] *(docs silent on the stopped output format)* | — | unknown | |
| SV-status-04 | stale PID, process dead | `server status` | gw marked stale / not running *(docs silent on stale-PID handling)* | — | unknown | |
| SV-status-05 | stale PID reused by unrelated process | `server status` | gw not running *(docs silent on PID-reuse handling)* | — | yes | UNTRUE |
| SV-status-06 | first instance running, second `start` failed on port | `server status` | gw [running pid of first] *(docs silent on the running PID)* | — | yes | UNTRUE |
| SV-status-07 | config invalid | `server status` | config error, non-zero *(docs silent)* | — | unknown | |

### server log
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| SV-log-01 | gw has a log file | `server log gw` | last 50 lines, exit 0 | — | unknown | |
| SV-log-02 | gw running | `server log gw -f`, then Ctrl+C | follows new lines; Ctrl+C exits cleanly *(docs silent on clean exit on Ctrl+C)* | — | unknown | |
| SV-log-03 | gw never started, log dir exists | `server log gw` | error "no log file for server gw" *(docs silent on the missing-log error message)* | — | unknown | |
| SV-log-04 | first run: log directory does not exist | `server log gw` | same clear "no log" error *(docs silent on the missing-directory behavior and error message)* | — | yes | |
| SV-log-05 | servers `a` and `a-b` both have logs | `server log a` | shows a's log only *(docs silent on whether prefix-matching logs are excluded)* | — | yes | UNTRUE |
| SV-log-06 | no server gw in config | `server log gw` | error "no such server" *(docs silent on the no-such-server error)* | — | unknown | |
| SV-log-07 | any | `--tail -1` / `--tail abc` | usage error *(docs silent on which `--tail` values are rejected)* | — | unknown | |

## Management API

### api start
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| AP-start-01 | first run, no config, no tokens | `api start` | HTTP listener on `127.0.0.1:8080`; requests pass without a token | ApiTokenAuthenticationTests.Empty_store_with_AllowAnonymous_lets_request_through (middleware only) | no | |
| AP-start-02 | tokens exist | `api start`, request without token | 401 `missing API token` *(docs silent on the message text)* | ApiTokenAuthenticationTests.Missing_token_with_tokens_configured_returns_401 | no | |
| AP-start-03 | any | `api start --port 9000` | listens on `9000` | — | unknown | |
| AP-start-04 | any | `--port 0`, `--port 70000`, `--port abc` | clear usage error, non-zero exit, no listener *(docs silent on the validation message and no-listener behavior)* | — | unknown | |
| AP-start-05 | any | `--bind not-an-ip` | `invalid --bind value`, usage exit *(docs silent on the message text)* | — | no | |
| AP-start-06 | no tokens | `--bind` non-loopback without `--allow-anonymous` | refused before binding with a remediation message | — | no | |
| AP-start-07 | no tokens | `--bind` non-loopback `--allow-anonymous` | listener starts, anonymous allowed | — | no | |
| AP-start-08 | port already used by another program | `api start` | error naming the port, non-zero exit *(docs silent)* | — | unknown | |
| AP-start-09 | one `api start` already running | second `api start` (same port) | second fails; first keeps running and `api stop` still stops it *(docs silent)* | — | yes | UNTRUE |
| AP-start-10 | running | Ctrl+C | listener stops, exit 0, PID record removed *(docs silent on exit code)* | — | no | |
| AP-start-11 | any | `--tls` alone (no cert, no self-signed) | error: needs cert or self-signed *(docs silent on the error wording)* | TlsConfigTests.From_enabled_with_neither_cert_nor_selfSigned_fails | no | |
| AP-start-12 | any | `--tls --tls-self-signed` | HTTPS on `8443`, warning `dev only` | TlsCertificateLoaderTests.Load_self_signed_returns_a_valid_24h_cert (loader only) | no | |
| AP-start-13 | `--tls-cert` with both cert and `--tls-self-signed` | `--tls-cert` with both cert and `--tls-self-signed` | error: choose one *(docs silent on the error wording)* | TlsConfigTests.From_enabled_with_both_cert_and_selfSigned_fails | no | |
| AP-start-14 | cert file missing | `--tls-cert missing.pfx` | error naming file, non-zero exit, no listener *(docs silent on whether the error names the file)* | TlsCertificateLoaderTests.Load_cert_path_missing_returns_TlsCertFileMissing | no | |
| AP-start-15 | PFX with password | `--tls-password-env VAR` with VAR unset or wrong | error saying password missing/wrong *(docs silent on the message text)* | — | unknown | |
| AP-start-16 | PEM cert | `--tls-cert x.pem` without `--tls-key` | error asking for the key | — | unknown | |
| AP-start-17 | any | `--tls-client-required` without `--tls-client-ca` | error: CA required | TlsConfigTests.From_client_required_without_ca_path_fails | no | |
| AP-start-18 | mTLS on | client without certificate | handshake refused | — | unknown | |
| AP-start-19 | TLS on with file cert, running | cert/key files replaced on disk | next handshake uses new cert, no restart | — | unknown | |
| AP-start-20 | TLS on, running | rotated file is invalid/half-written | old cert keeps serving, warning logged | — | unknown | |
| AP-start-21 | config file has `[api.tls]` | `api start` with no `--tls` flags | config TLS used; any `--tls*` flag fully overrides it | — | no | |
| AP-start-22 | damaged config file | `api start` | error about config, or start with defaults and a warning *(docs silent)* | — | unknown | |
| AP-start-23 | damaged token file | `api start`, request | request rejected (401 `token_store_unavailable`), not silently anonymous | — | no | |
| AP-start-24 | loopback start with tokens; all tokens then revoked | request without token | loopback behaves as no tokens, or stays locked with message *(docs silent on behavior after revocation)* | ApiTokenAuthenticationTests.Empty_store_without_AllowAnonymous_blocks_request (middleware only) | unknown | |

Skipped: JSON vs table and two devices do not apply to `api start`.

### api stop
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| AP-stop-01 | listener running | `api stop` | listener ends, `Management API stopped.`, exit `0` *(docs silent on the message and exit code)* | — | no | |
| AP-stop-02 | nothing running, no PID record | `api stop` | `not running`, non-zero exit *(docs silent)* | — | no | |
| AP-stop-03 | stale PID record, process gone | `api stop` | stale record cleaned, says it was not running *(docs silent on the not-running message)* | — | no | |
| AP-stop-04 | stale PID record whose PID now belongs to an unrelated program | `api stop` | unrelated program untouched; reports not running *(docs silent on the unrelated-process safety and report)* | — | yes | DATA |
| AP-stop-05 | stopped | `api stop` again | `not running` *(docs silent)* | — | no | |

Skipped: there are no flags; the output has one form.

### api token create
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| AP-create-01 | first run, no token file | `api token create` | token printed once, file created with hash only | ApiTokenHandlersTests.Create_mints_token_with_ivicli_pat_prefix_and_persists_hash; TomlApiTokenStoreTests.SaveAsync_creates_parent_directory_if_missing | no | |
| AP-create-02 | tokens exist | `create` again | new token added, existing kept *(docs silent on whether existing tokens are kept)* | — | no | DATA |
| AP-create-03 | any | `--label` > 64 chars | refused or visibly truncated *(docs silent on whether it refuses or truncates)* | ApiTokenHandlersTests.Create_truncates_label_to_64_chars | no | |
| AP-create-04 | any | `--scope read:devices --scope write:scpi` | token restricted to those scopes, listed in output | TomlApiTokenStoreTests.Round_trip_preserves_scopes_and_expires_at (store only) | no | |
| AP-create-05 | any | `--scope write:scip` (typo / unknown) | error listing allowed scopes, nothing stored *(docs silent on the error behavior and whether nothing is stored)* | — | yes | UNTRUE |
| AP-create-06 | any | `--expires 30d` / `12h` / `5m` | expiry printed and stored | ApiTokenCommandParseExpiresTests.Duration_shortcuts_add_to_now | no | |
| AP-create-07 | any | `--expires bogus` / `0d` | usage error, nothing stored *(docs silent on whether nothing is stored)* | ApiTokenCommandParseExpiresTests.Malformed_input_returns_null | no | |
| AP-create-08 | any | `--expires 2020-01-01T00:00:00Z` (past) | error: already expired *(docs silent on the already-expired error behavior)* | — | yes | UNTRUE |
| AP-create-09 | damaged token file | `create` | error, damaged file left untouched *(docs silent)* | — | no | DATA |
| AP-create-10 | token dir not writable | `create` | error, no token printed *(docs silent on whether the token is printed)* | ApiTokenHandlersTests.Create_surfaces_store_save_failure | no | |
| AP-create-11 | server running and serving authenticated requests | `create` | new token persists and works *(docs silent)* | — | unknown | DATA |

### api token list
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| AP-list-01 | no token file | `list` | `"(no API tokens)"` *(docs silent)* | — | no | |
| AP-list-02 | no token file | `list --json` | `[]` *(docs silent)* | — | no | |
| AP-list-03 | tokens exist | `list` | table with id, label, created, expires, scopes, last used; no raw token | ApiTokenHandlersTests.List_returns_all_tokens_from_store (handler only) | no | |
| AP-list-04 | tokens exist | `list --json` | JSON array with same fields, no hash of raw token required *(docs silent on the JSON array shape)* | — | no | |
| AP-list-05 | damaged token file | `list` | error, non-zero exit *(docs silent)* | — | no | |
| AP-list-06 | older token file (no scopes/expiry) | `list` | shown as unrestricted / never | TomlApiTokenStoreTests.Load_legacy_token_without_scopes_or_expiry_defaults_to_unrestricted | no | |

### api token revoke
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| AP-revoke-01 | token exists | `revoke <id>` | removed, `"revoked ..."`, exit 0 *(docs silent on the success message and exit code)* | ApiTokenHandlersTests.Revoke_removes_token_by_id | no | |
| AP-revoke-02 | any | `revoke unknown` | `"no API token with id"`, non-zero *(docs silent)* | ApiTokenHandlersTests.Revoke_unknown_id_returns_RevokeApiTokenUnknown | no | |
| AP-revoke-03 | any | `revoke` (no id) | usage error | — | no | |
| AP-revoke-04 | already revoked | `revoke <id>` again | `"no API token with id"` *(docs silent)* | — | no | |
| AP-revoke-05 | server running, client using that token | `revoke <id>` | next request with it gets 401; token stays revoked *(docs silent)* | — | unknown | UNTRUE |
| AP-revoke-06 | damaged token file | `revoke <id>` | error, file untouched *(docs silent)* | — | no | DATA |

### Management API (HTTP / WebSocket)
| ID | Given | When | Then (user expects) | Pinned by | Differs | Risk |
|---|---|---|---|---|---|---|
| AP-http-01 | tokens exist | no Authorization header | 401 missing token | ApiTokenAuthenticationTests.Missing_token_with_tokens_configured_returns_401 | no | |
| AP-http-02 | tokens exist | wrong token | 401 invalid | ApiTokenAuthenticationTests.Invalid_token_returns_401 | no | |
| AP-http-03 | expired token | request | 401 `"API token has expired."` | ScopeExpiryTests.Expired_token_is_rejected_with_401_and_expired_token_audit | no | |
| AP-http-04 | scoped token without write:scpi | SCPI query (HTTP, any path spelling, WebSocket) | 403 insufficient_scope | ScopeExpiryTests.Scoped_token_lacking_write_scope_is_403_on_query; ScopeExpiryTests.Scoped_token_lacking_write_scope_is_403_whatever_the_path_spelling; ScopeExpiryTests.Scoped_token_lacking_write_scope_is_403_on_the_visa_websocket | no | |
| AP-http-05 | legacy unrestricted token | any route | allowed | ScopeExpiryTests.Legacy_unrestricted_token_passes_every_scope_gate | no | |
| AP-http-06 | any | GET /healthz without token | 200 | ApiTokenAuthenticationTests.Healthz_is_accessible_without_token_even_when_anonymous_disabled | no | |
| AP-http-07 | tokens exist | WebSocket with `ivi-cli-pat.<token>` sub-protocol | accepted | — | unknown | |
| AP-http-08 | damaged token file | request | 401 `token_store_unavailable` | — | no | |
| AP-http-09 | TLS on | plain http:// request to the HTTPS port | refused *(docs silent on the refusal behavior)* | — | unknown | |
