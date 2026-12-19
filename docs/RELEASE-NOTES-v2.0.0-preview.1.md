# Cirreum.Coordination 2.0.0-preview.1 — leases, and asking only for what you use

The first preview of Cirreum.Coordination 2.0.0, the package's move to .NET 11.

## What's in this preview

**Targets `net11.0`.** `net10.0` applications stay on 1.x, which continues to be serviced. The package has no
dependencies.

**Leases.** `ILeaseProvider` gives a named lease to one holder at a time. `TryHoldAsync` renews it while work runs,
releases it afterwards, and cancels `Lost` when it is no longer held. Each taking has a higher fencing number, so
storage can refuse a late write from an earlier holder. The in-memory backend covers one instance; a distributed
backend follows in `Cirreum.Coordination.Redis` 2.0.

**A subscriber can learn that it missed signals.** `SubscribeAsync` takes an `onReconnected` callback for a connection
that was lost and restored.

**A component can ask for one primitive.** `RequireReplayGuard()`, `RequireRequestThrottle()` and
`AddSignalBroadcaster()` replace the all-or-nothing `AddCoordination()`. Using only signals no longer makes an
application choose a backend, and a backend may offer only the primitives it supports.

**The in-memory backend matches a distributed one.** A failing signal handler is logged and no longer stops the
others or reaches the publisher, and a cancelled call no longer uses up a token or counts a hit.

**Expiry can be tested without waiting.** The in-memory backend uses the registered `TimeProvider`.

**The startup check looks at the registration in use.** It also names the primitive that has no backend.

## Compatibility

Breaking: see [MIGRATION-v2.md](MIGRATION-v2.md). This is a prerelease; the 2.0.0 surface may still change
before GA.

## See also

- [MIGRATION-v2.md](MIGRATION-v2.md)
- [CHANGELOG.md](CHANGELOG.md) — `[Unreleased]` collects every 2.0.0 change across the previews.
