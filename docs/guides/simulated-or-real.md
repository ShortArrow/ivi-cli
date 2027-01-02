# Is this device simulated or real?

A device with a scenario assigned to it is simulated. A device without one is
real. Each device is separate: simulating `psu1` changes nothing for `psu2`.
A scenario is a file of requests and answers.

## How to tell which it is

Run:

```sh
ivicli mock scenario list-active
```

The command prints lines such as:

```text
psu1 -> demo
```

A device missing from this list is real, and one in it is simulated. With no
assignments, the command prints `(no active scenarios)`. Use `--json` for JSON
output.

`visa list` and `visa status` do not say whether a device is simulated. The
active-scenario list shows assignments. It does not reflect
`IVICLI_MOCK_ONLY`. HiSLIP and plugin devices connect even when they
are listed: see [When the rule does not hold](#when-the-rule-does-not-hold).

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

The next command goes to the instrument. Without `--for`, both commands act
on the current device selected by `visa use`.

You can assign a scenario when a command starts:

```sh
IVICLI_SCENARIO=demo IVICLI_SCENARIO_FOR=psu1 ivicli visa query '*IDN?'
```

This has the same effect as `activate`, and the assignment remains after the
variables are unset. Run `deactivate` too. Without `IVICLI_SCENARIO_FOR`, it
applies to the current device.

Set `IVICLI_MOCK_ONLY=1` for commands that must not reach any instrument:

```sh
IVICLI_MOCK_ONLY=1 ivicli visa query '*IDN?'
```

It simulates every device for those commands, including HiSLIP devices, and
nothing connects out. A device without a scenario gives made-up default
answers. This does not change assignments. The mock container sets it.

`ivicli mock serve` creates a device with no instrument behind it. That device
can never reach an instrument.

To write and serve a scenario, see
[Mock a VISA instrument](mock-a-visa-instrument.md). For the reasons, see
[ADR 0026 §18](../adr/0026-mock-scenario-system.md).

## What happens when a simulation is broken

In every row, `psu1` is meant to be simulated and `psu2` is real. `psu2` keeps
working with its instrument. **In the last three rows, a command for `psu1`
reaches its instrument.**

| Problem | Result for `psu1` | Fix |
| --- | --- | --- |
| Scenario file is missing or damaged | Fails with exit code 4; its instrument is not reached | Restore the scenario, or run `deactivate` to use the instrument |
| `session.json` beside `config.toml` is damaged or empty | Same failure | Repair it, or delete it; deletion clears every assignment and the current device |
| `IVICLI_SCENARIO` names no usable scenario while `IVICLI_SCENARIO_FOR=psu1` | Same failure | Correct the variable, or unset it and run `deactivate` |
| Both `session.json` and `session.simulated.txt` are unusable | Connects to its instrument, with a warning | Repair `session.json`, or delete it and run `activate` again |
| `IVICLI_SCENARIO`, used in place of `activate`, has no registered device to apply to | Connects to its instrument, with a warning | Set `IVICLI_SCENARIO_FOR` to `psu1` |
| `session.json` is deleted | Connects to its instrument, without a warning | Run `activate` again |

`session.json` records assignments. `session.simulated.txt` lists the names
of simulated devices.

The error names the address that was not reached and how to settle it.
`mock scenario remove` refuses to remove a scenario assigned to a device.

## When the rule does not hold

A device with a HiSLIP resource such as `...::hislip0::INSTR` always connects
to its instrument, even with a scenario assigned. A device handled by a
plugin also always connects. `IVICLI_MOCK_ONLY` stops a HiSLIP device. It does
not stop a plugin from taking a device.

`IVICLI_REPLAY` does not keep commands away from instruments. While it is set,
even a device with a scenario assigned connects to its instrument. Assign the
scenario with `activate` instead. Replay answers only together with
`IVICLI_MOCK_ONLY=1`.

A running server started with `server start` keeps using an instrument after
`activate` if it already connected that device. This also applies to new
clients until its idle connection is dropped. A running Management API started
with `api start` reads assignments when it starts. Stop and start both
after switching a real device to simulated.
