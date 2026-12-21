# Cirreum.Persistence.Azure v4 → v5 Migration

## Why v5

v5 is the package's move to .NET 11, on `Cirreum.Persistence.NoSql` 2.0 and `Cirreum.Domain` 6.0. It also fixes how
writes return ETags, and makes the in-memory repository behave like the Cosmos one, so tests see what production
does.

## Breaking Changes — Find/Replace Table

| Removed or changed | Replace with |
|---|---|
| `net10.0` | `net11.0`. A `net10.0` application stays on 4.x. |
| `QueryAsync(query, IEnumerable<KeyValuePair<string, string>>)` | `IEnumerable<KeyValuePair<string, object?>>` |
| Up to ten `UpdatePartialAsync` operations on an auditable entity | Up to eight; split a larger patch in two |
| In-memory `CosmosException` (404, 409, 412) | `NotFoundException`, `AlreadyExistsException`, `ConcurrencyException` |
| In-memory `UpdateAsync(entity)` that ignored the ETag | Checks the ETag; pass `ignoreEtag: true` to skip it |

## New Capabilities

None.

## Migration Walkthrough

1. **Target `net11.0`** and use the .NET 11 SDK.
2. **Follow the `Cirreum.Persistence.NoSql` v2 migration guide.** Query parameters are `object?`, so a number or a
   date no longer needs to be a string.
3. **Remove ETag workarounds.** With `OptimizeBandwidth` on, a write now returns the entity with its new ETag, so
   re-reading an entity before updating it is no longer needed.
4. **Check patches of auditable entities.** One with nine or ten operations now fails before it is sent, with a
   message that says two are kept for the audit fields.
5. **Re-run tests that use the in-memory repository.** They now see ETag conflicts and the same exceptions as the
   Cosmos repository, and properties named by `[JsonPropertyName]` read back.

## What Didn't Change

- The configuration section, the instance settings and the registration methods.
- The repository interfaces, apart from the query parameters above.

## Downstream Package Impact

A package built on this one moves to `net11.0` with a major of its own.
