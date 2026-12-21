# Cirreum.Persistence.Azure 5.0.0-preview.1 — Cosmos DB persistence on .NET 11

The first preview of Cirreum.Persistence.Azure 5.0.0, the package's move to .NET 11.

## What's in this preview

**Targets `net11.0`,** on `Cirreum.Persistence.NoSql` 2.0.0-preview.1, `Cirreum.Domain` 6.0.0-preview.1 and
`Cirreum.ServiceProvider` 2.0.0-preview.1. `net10.0` applications stay on 4.x.

**Writes return the new ETag.** With `OptimizeBandwidth` on, the default, a create or update returned the entity it
was given without the ETag Cosmos DB assigned. Updating it then failed: "Missing valid ETag" after a create, a
conflict after an update. The entity now carries the new ETag.

**Reads that find nothing look further.** `FirstOrNullAsync` and `ExistsAsync` with a predicate read one page, and
Cosmos DB can return an empty page before the item. They now read until they find one or the results end.

**Patches stay within Cosmos DB's limit.** An auditable entity's patch takes eight operations, since two are kept for
the audit fields, and the ninth fails with a message that says why.

**Each instance and each host keeps its own.** Settings live in each host's services rather than in a static
registry, and each instance has its own health result, so a failing database no longer shows the healthy result of
another.

**The in-memory repository behaves like the Cosmos one.** It serializes with System.Text.Json, refuses a stale ETag,
applies every patch operation and throws the same exceptions.

**Smaller fixes.** A create tried again keeps its id, a property can belong to two unique keys, a hard delete returns
the deleted entity, and a host configured only through `AddCosmosDb` can build a repository.

## Compatibility

Breaking: see [MIGRATION-v5.md](MIGRATION-v5.md). This is a prerelease; the 5.0.0 surface may still change before GA.

## See also

- [MIGRATION-v5.md](MIGRATION-v5.md)
- [CHANGELOG.md](CHANGELOG.md) — `[Unreleased]` collects every 5.0.0 change across the previews.
