# Backlog

Deferred work for **Cirreum.Persistence.Azure**. Items here are tracked but not yet ready
to ship — either because the cost outweighs the benefit in isolation, or
because they're waiting on a forcing function (a related change, a consumer
upgrade, a coordinated multi-repo rollout).

## How this file works

- Each item is a `###` heading so it can be linked to and parsed.
- Each item declares **`SemVer:`** (`Patch` | `Minor` | `Major` | `Unspecified`),
  **`Trigger:`** (the human-readable condition that will make it ready), and
  **`Noted:`** (the date the item was added).
- The Cirreum DevOps release scripts (`PatchRelease`, `MinorRelease`,
  `MajorRelease`) surface items at-or-below the requested bump level so the
  operator can decide whether to fold them in before tagging.
- Items that ship: move from this file to `docs/CHANGELOG.md` under
  `[Unreleased]`. Items that grow into design discussions: promote to an ADR.

## Queued

### Translate a query on `ModifiedOn` instead of rejecting it

**SemVer:** Minor
**Trigger:** Applications ask to filter or sort on `ModifiedOn` directly.
**Noted:** 2026-12-14

`ModifiedOn` is computed from `_ts` and not stored, so a LINQ query that refers to it is
rejected with a message pointing at `ModifiedOnRaw`. A comparison such as
`x.ModifiedOn > since` could instead be rewritten to `x.ModifiedOnRaw > since.ToUnixTimeSeconds()`
before translation. Renaming the member is not enough: the constant is a date and `_ts` is
a number of seconds.

### Report drift between the declared definition and a live container

**SemVer:** Minor
**Trigger:** An application runs with `IsAutoResourceCreationEnabled` off and wants to know when its infrastructure has fallen behind its entities.
**Noted:** 2026-12-14

With automatic creation off, nothing compares the declared `CosmosContainerDefinition`
with the container that exists. A startup check could read the live container and log a
warning per differing setting; the comparison half already exists for shared containers.
Only time-to-live is compared today, and only when automatic creation is on.
