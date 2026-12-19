# Backlog

Deferred work for **Cirreum.Coordination**. Items here are tracked but not yet ready
to ship — either because the cost outweighs the benefit in isolation, or because they're waiting on a
forcing function (a related change, a consumer upgrade, a coordinated multi-repo rollout).

## How this file works

- Each item is a `###` heading so it can be linked to and parsed.
- Each item declares **`SemVer:`** (`Patch` | `Minor` | `Major` | `Unspecified`),
  **`Trigger:`** (the human-readable condition that will make it ready), and
  **`Noted:`** (the date the item was added).
- The Cirreum DevOps release scripts (`PatchRelease`, `MinorRelease`, `MajorRelease`) surface items
  at-or-below the requested bump level so the operator can decide whether to fold them in before tagging.
- Items that ship: move from this file to `docs/CHANGELOG.md` under `[Unreleased]`. Items that grow into
  design discussions: promote to an ADR.

## Queued

### Let a claim be released

**SemVer:** Major
**Trigger:** An application has operations that are retried with the same idempotency key. Settle before
2.0.0 GA.
**Noted:** 2026-12-19

A claimed token stays claimed until it expires, so an operation that fails after claiming cannot be retried
with the same key. Nonce protection must never release a claim, so this probably belongs in a separate
interface and not in `IReplayGuard`. Only the caller that made the claim may release it. It needs a Redis
version as well as the in-memory one.
