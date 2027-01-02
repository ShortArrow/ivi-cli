# Is this device simulated or real?

**English** | [日本語](simulated-or-real.jp.md)

A device with a scenario assigned to it is simulated. A device without one is
real. Each device is separate: simulating `psu1` changes nothing for `psu2`. A
scenario is a file of requests and answers. The exceptions are under [When the
rule does not hold](#when-the-rule-does-not-hold).

## How to tell which it is

Run:

```sh
ivicli mock scenario list-active
```

The command prints lines such as:

```text
psu1 -> demo *
```

A device missing from this list is real, and one in it is simulated. The `*`
marks the current device. With no assignments, the command prints `(no active
scenarios)`. Use `--json` for JSON output.

Before you rely on the list, check three things:

- The name is spelled as in `visa list`. `activate` accepts a name that is not
  registered, and the device you meant stays real.
- None of the cases under
  [When the rule does not hold](#when-the-rule-does-not-hold) applies: HiSLIP
  and plugin devices, `IVICLI_REPLAY`, and servers and commands that are already
  running.
- `IVICLI_MOCK_ONLY` is not set. While it is, devices missing from the list are
  simulated too.

`visa list` and `visa status` do not say whether a device is simulated.

## How to switch

Assign a scenario to one device:

```sh
ivicli mock scenario activate demo --for psu1
```

`psu1` stays simulated for later commands. Clear the assignment before using
its instrument:

```sh
ivicli mock scenario deactivate --for psu1
```

The next command goes to the instrument, unless `IVICLI_SCENARIO` or
`IVICLI_MOCK_ONLY` is still set. Without `--for`, both commands act on the
current device selected by `visa use`.

You can assign a scenario when a command starts:

```sh
IVICLI_SCENARIO=demo IVICLI_SCENARIO_FOR=psu1 ivicli visa query psu1 '*IDN?'
```

This has the same effect as `activate`, and the assignment remains after the
variables are unset. Run `deactivate` too. Always set `IVICLI_SCENARIO_FOR`.
Without it the scenario goes to the current device, even when the command
names another one; the named device then connects to its instrument, without a
warning.

Set `IVICLI_MOCK_ONLY=1` for commands that must not reach any instrument:

```sh
IVICLI_MOCK_ONLY=1 ivicli visa query '*IDN?'
```

**Only `1` and `true` work.** Any other value, such as `yes` or `on`, is
ignored without a warning, and commands reach the instruments.

It simulates every registered device for those commands, including HiSLIP
devices, except a device handled by a plugin. `visa scan` ignores it and still
looks for instruments on the network. A device without a scenario gives
made-up default answers. This does not change assignments. The mock container
sets it.

`ivicli mock serve` creates a device with no instrument behind it. That device
can never reach an instrument.

To write and serve a scenario, see [Mock a VISA
instrument](mock-a-visa-instrument.md). For the reasons, see [ADR 0026
§18](../adr/0026-mock-scenario-system.md).

## What happens when a simulation is broken

In every row, `psu1` is meant to be simulated and `psu2` is real. `psu2` keeps
working with its instrument. **In the last three rows, a command for `psu1`
reaches its instrument.**

| Problem | Result for `psu1` | Fix |
| --- | --- | --- |
| Scenario file is missing or damaged | `visa query`, `read`, `write` and `script` fail with exit code 4; its instrument is not reached | Restore the scenario, or run `deactivate` to use the instrument |
| `session.json` beside `config.toml` is damaged or empty | Same failure | Repair it. Or start over (below the table) |
| `IVICLI_SCENARIO` names no usable scenario while `IVICLI_SCENARIO_FOR=psu1` | Same failure | Correct the variable. Or, to use the instrument, unset it and run `deactivate` |
| `session.json` is damaged or empty, and `session.simulated.txt` is missing or unusable | Connects to its instrument, with a warning | Repair `session.json`, or start over |
| `IVICLI_SCENARIO`, used in place of `activate`, has no registered device to apply to | Connects to its instrument, with a warning | Set `IVICLI_SCENARIO_FOR` to `psu1` |
| `session.json` is deleted | Connects to its instrument, without a warning | Start over |

To start over:

1. Stop every running server, Management API and command such as
   `visa monitor`. One left running can keep using an instrument.
2. Note the names in `session.simulated.txt`, if it is there. The first
   `activate` removes the others from it.
3. Delete `session.json`. Every device is now real.
4. Run `activate` with `--for` once for each device to simulate. A device you
   leave out stays real, without a warning.
5. Check the result with `ivicli mock scenario list-active`.
6. Run `visa use`, and start the servers again.

`session.json` records assignments. `session.simulated.txt` lists the names of
simulated devices.

The error names the address that was not reached and how to settle it. `mock
scenario remove` refuses to remove a scenario assigned to a device.

## When the rule does not hold

A device with a HiSLIP resource such as `...::hislip0::INSTR` always connects
to its instrument, even with a scenario assigned. A device handled by a plugin
also always connects. `IVICLI_MOCK_ONLY` simulates a HiSLIP device, but not
one a plugin handles.

`IVICLI_REPLAY` does not keep commands away from instruments. While it names a
scenario that loads, even a device with a scenario assigned connects to its
instrument. Unset it, and assign the scenario with `activate`. Replay answers
only together with `IVICLI_MOCK_ONLY=1`.

A running server started with `server start` keeps using an instrument after
`activate` if it already connected that device, for new clients too. After
`deactivate` it can go on simulating the device, with made-up default answers
in place of the scenario's. A running Management API started with `api start`
reads assignments when it starts. After switching a device in either
direction, stop and start every running server and Management API.

A command that is already running, such as `visa monitor`, goes on as it
started. Stop it before you switch.
