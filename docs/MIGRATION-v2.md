# Cirreum.Coordination v1 → v2 Migration

## Why v2

v2 is the package's move to .NET 11. It adds leases, tells a subscriber when it may have missed signals, and lets a
component ask for only the primitives it uses. The in-memory backend now behaves as a distributed one does when a
handler fails or a caller cancels.

## Breaking Changes — Find/Replace Table

| Removed or changed | Replace with |
|---|---|
| `net10.0` | `net11.0`. A `net10.0` application stays on 1.x. |
| `ISignalBroadcaster.SubscribeAsync(channel, handler, cancellationToken)`, in a class that implements it | `SubscribeAsync(channel, handler, onReconnected, cancellationToken)` |

Code that calls `SubscribeAsync` without `onReconnected` still compiles. No other member changed. Three in-memory behaviors changed; see the walkthrough.

## New Capabilities

| Capability | Use |
|---|---|
| `ILeaseProvider` | A named lease with one holder at a time. |
| `TryHoldAsync(...)` | Holds a lease while work runs, renewing it and reporting when it is lost. |
| `RequireLeases()` | Asks for `ILeaseProvider`. Not part of `AddCoordination()`. |
| `onReconnected` | Told when signals may have been missed. |
| `TimeProvider` | The in-memory backend uses the registered one. |
| `RequireReplayGuard()` | Asks for `IReplayGuard` only. |
| `RequireRequestThrottle()` | Asks for `IRequestThrottle` only. |
| `AddSignalBroadcaster()` | Asks for `ISignalBroadcaster` only. Needs no backend. |

## Migration Walkthrough

1. **Target `net11.0`** and use the .NET 11 SDK.
2. **Replace `AddCoordination()` in a component** with the method for the primitive it uses. An application
   then chooses a backend only when one is needed. `AddCoordination()` still asks for all three of
   these, but not for leases.
3. **Check your signal handlers.** On the in-memory backend, an exception from a handler used to reach the
   publisher and stop the remaining handlers. It is now logged and not passed on.
4. **Check handlers that use their cancellation token.** They no longer receive the publisher's token.
5. **If you implement or mock `ISignalBroadcaster`,** add `onReconnected`. A backend with a connection calls it
   after the connection was lost and restored, never at the same time as the handler.
6. **Expect `OperationCanceledException`** from the in-memory backend when the token is already cancelled.

## What Didn't Change

- `IReplayGuard`, `IRequestThrottle`, `ThrottleOutcome` and `ISignalBroadcaster.PublishAsync`.
- `AddCoordination`, `UseInMemory`, `WithScope` and `CoordinationScope`.
- `ICoordinationPostureCheck`.

## Downstream Package Impact

`Cirreum.Coordination.Redis`, `Cirreum.AuthenticationProvider`, `Cirreum.Authentication.SignedRequest` and
`Cirreum.Runtime.Authentication` move to `net11.0` with their own majors.
