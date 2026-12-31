**English** | [日本語](conformance.jp.md)

# Standards conformance

How ivi-cli relates to the standards it implements, area by area. Each
entry is one of three kinds:

- **Follows**: the standard specifies the behaviour, and ivi-cli does what
  it says. The Spec column cites the clause.
- **Deviates**: the standard specifies the behaviour, and ivi-cli does
  something else. The entry links the issue that tracks it, and the Spec
  column cites the clause it departs from.
- **ivi-cli defines**: the standard is silent, so ivi-cli chose. The Spec
  column cites the ADR section that records why.

Every clause in a Spec column is carried by at least one test, as
`[Spec(Standard.Vxi11, "RULE B.6.19")]`, and every clause a test carries
is cited here; CI checks both ([ADR 0054](adr/0054-spec-traceability.md)).
A behaviour that no test pins does not belong here until one does. The
tests for one clause run with
`dotnet test -- --filter-trait "Spec=VXI-11 RULE B.6.19"`.

> This file is a living document: it describes the current behaviour and
> changes in the same pull request as the code. Its Japanese mirror,
> `conformance.jp.md`, changes with it.

Sources:

- VISA: IVI Foundation VPP-4.3, *The VISA Library*, Rev 7.2.1 (2024-01-04).
- HiSLIP: IVI Foundation IVI-6.1, *High-Speed LAN Instrument Protocol*,
  Rev 2.0 (2020-04-23).
- VXI-11: VXIbus Consortium, *TCP/IP Instrument Protocol Specification*,
  Rev 1.0 (1995-07-17).

## Device timeouts

A device's `timeout_ms` is the time one operation may take. Why each rule
below was chosen is in [ADR 0053](adr/0053-device-timeout.md).

### Every backend

| Kind | Behaviour | Spec |
| --- | --- | --- |
| ivi-cli defines | Write, query, read and trigger fail with `TransportTimeout` once `timeout_ms` has passed. This holds for every backend, built in or from a plugin, with or without the session pool. | ADR 0053 §1 |
| ivi-cli defines | After a timeout, whether ivi-cli's deadline passed or the backend reported the timeout itself, the session is closed and reopened before the next operation, so a late reply is never read as the answer to a later request, except on a serial line (below). Closing is abandoned if it takes longer than the operation was allowed. | ADR 0053 §3 |
| ivi-cli defines | Opening a session may take the longer of `timeout_ms` and 5 seconds, plus the grace below for a backend that enforces the timeout itself. | ADR 0053 §4 |
| ivi-cli defines | A backend that enforces the timeout itself (VXI-11, VISA, serial) gets one second beyond `timeout_ms` before ivi-cli abandons the operation, so its own timeout error arrives first. | ADR 0053 §2 |
| ivi-cli defines | A cancellation from the caller is reported as a cancellation, not as a timeout. | ADR 0053 §1 |
| ivi-cli defines | The service-request stream has no deadline. It carries on across a session that was reopened after a timeout, and ends when the session is closed by its owner: the caller, or the session pool when the pool is enabled. | ADR 0053 §1, ADR 0053 §3 |

ivi-cli abandons an operation by cancelling it, so a backend that does not
honour cancellation is not cut short: the Local backend (below), or a
plugin backend that ignores its cancellation token.

### VISA runtime (Local backend)

| Kind | Behaviour | Spec |
| --- | --- | --- |
| Follows | The session's `VI_ATTR_TMO_VALUE`, the minimum time an operation waits in milliseconds, is `timeout_ms`. | VPP-4.3 §5.1.2 |
| Follows | A timeout the runtime reports, `VI_ERROR_TMO` from `viRead` or `viWrite`, is reported as `TransportTimeout`. A trigger is sent as `*TRG` through `viWrite`. | VPP-4.3 §6.1.1, VPP-4.3 §6.1.4 |
| ivi-cli defines | ivi-cli passes the longer of `timeout_ms` and 5 seconds as `viOpen`'s timeout. VPP-4.3 uses that timeout for acquiring a lock (§4.3.3.2, RULE 4.3.18) and lets a VISA implementation use it to bound opening the session too (PERMISSION 4.3.2), without requiring it, so whether opening is bounded depends on the installed runtime. | ADR 0053 §4 |
| ivi-cli defines | After `VI_ERROR_TMO` the session is reopened (above). VPP-4.3 says nothing about the session's state after a timeout and does not ask for a device clear. | ADR 0053 §3 |

The Local backend calls the VISA runtime synchronously, so ivi-cli cannot
abandon a VISA call in progress: only the runtime's own timeouts end one.

### VXI-11 client

| Kind | Behaviour | Spec |
| --- | --- | --- |
| Follows | `timeout_ms` is sent as the `io_timeout` of `device_write`, `device_read` and `device_trigger`, which the server enforces (RULE B.6.19, B.6.27, B.6.44). | VXI-11 B.5.4 |
| Follows | The client has a timeout of its own, used when the server does not answer. | VXI-11 RULE B.4.4 |
| ivi-cli defines | The client's own timeout covers a whole operation: `io_timeout` plus one second, with `lock_timeout` sent as 0. VXI-11 suggests a client timeout longer than `io_timeout` plus `lock_timeout` for each call (OBSERVATION B.4.6). A query is a `device_write` followed by one or more `device_read` calls, so a later call can be cut short before its own `io_timeout` has passed. | ADR 0053 §2 |
| Follows | Error 15 from the server is reported as `TransportTimeout`. | VXI-11 RULE B.6.19, VXI-11 RULE B.6.27, VXI-11 RULE B.6.44 |
| ivi-cli defines | After a timeout the link is torn down and created again before the next operation. VXI-11 does not say what state a link is in after error 15; it expects a client to discard a reply that arrives late (OBSERVATION B.4.7), which a new link guarantees. | ADR 0053 §3 |
| ivi-cli defines | The VXI-11 client backend limits each RPC reply record to 16 MiB plus 4 KiB for headers and the data of one query or read answer across all its device_read replies to 16 MiB; a reply record split into several fragments is refused. When a reply is refused for exceeding the record limit, exceeding the answer limit, or being split into fragments, open, query, read, write, or trigger fails with a transport error and drops that session; during close, the refusal stops teardown, causes nothing more to be sent on that link, and releases the connection, while a device error reply from the instrument other than error 15 preserves the session for the next query, read, write or trigger call; after error 15, the link is torn down and created again before the next operation (ADR 0053 §3). | ADR 0029 §2b |

### VXI-11 gateway

| Kind | Behaviour | Spec |
| --- | --- | --- |
| Follows | An instrument behind the gateway that times out on a write is reported to the client as error 15. | VXI-11 RULE B.6.19 |
| Follows | Each `device_write` and `device_trigger` gets the `io_timeout` the client sent in place of the routed device's `timeout_ms`: the gateway waits at least that long and ends a call that runs past it with error 15. | VXI-11 B.4.3, VXI-11 RULE B.6.19, VXI-11 RULE B.6.44 |
| ivi-cli defines | A query runs during the `device_write` that carries it, so that call's `io_timeout` bounds the instrument's answer, and `device_read` returns the buffered answer at once. An `io_timeout` past one hour, including VISA's "infinite", is held to one hour, the longest device timeout ivi-cli accepts. An `io_timeout` of 0 keeps the routed device's `timeout_ms`, since a proxied call cannot complete in no time. After a call times out, the session to the instrument is reopened with the device's own `timeout_ms`, not the client's. | ADR 0053 §5 |
| ivi-cli defines | `lock_timeout` is ignored: the gateway implements no `device_lock`, so no call waits for a lock. | ADR 0053 §5 |
| Deviates | Behind the Local backend, only the device's `timeout_ms` applies, in both directions. The VISA session keeps the I/O timeout it was opened with, so VISA cuts a longer `io_timeout` short with error 15, and a VISA call cannot be interrupted, so an answer that arrives after a shorter `io_timeout` is still returned as a success. Tracked in [#266](https://github.com/ShortArrow/ivi-cli/issues/266). | VXI-11 B.4.3 |

### HiSLIP client

| Kind | Behaviour | Spec |
| --- | --- | --- |
| ivi-cli defines | `timeout_ms` bounds each operation. IVI-6.1 has no client I/O timeout; its only timed limit is the lock timeout (§2.6, §6.5). | ADR 0053 §1 |
| ivi-cli defines | After a timeout the connection is closed and opened again before the next operation, instead of resynchronising with a device clear (§6.12). Closing releases any lock the connection held (§2.6). | ADR 0053 §3 |

### SOCKET client

| Kind | Behaviour | Spec |
| --- | --- | --- |
| ivi-cli defines | No standard covers a raw SOCKET connection. `timeout_ms` bounds each operation, and the connection is reopened after a timeout. | ADR 0053 §1, ADR 0053 §3 |

### Serial line (Serial backend)

Why each rule below was chosen is in
[ADR 0055](adr/0055-serial-instruments.md).

| Kind | Behaviour | Spec |
| --- | --- | --- |
| ivi-cli defines | No standard covers a serial line. The port's read and write timeouts are `timeout_ms`, and a timeout the port reports is `TransportTimeout`. A port call that does not return is abandoned once `timeout_ms` and the grace above have passed. | ADR 0055 §8 |
| ivi-cli defines | A line carries no request identifiers, so a reply that arrives after the port was reopened following a timeout is read as the answer to the next request. | ADR 0055 §8 |
