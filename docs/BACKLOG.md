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

### Return the new ETag when `OptimizeBandwidth` is on

**SemVer:** Patch
**Trigger:** The next release of this package. First in this list.
**Noted:** 2026-12-19

`OptimizeBandwidth` defaults to `true`. In that mode `CreateAsync` and `UpdateAsync` return the
entity they were given, without the ETag Cosmos assigned. Updating an entity returned by
`CreateAsync` throws "Missing valid ETag". Updating one returned by `UpdateAsync` sends the old
ETag, which Cosmos rejects as a conflict. Reproduced with a substituted `Container`; both work
with the setting off. The response carries the new value in `ItemResponse.ETag`. `IEtagEntity.Etag`
has no setter, so on .NET 10 the provider has to assign it through the `init` accessor. The XML
documentation of the setting also describes `true` and `false` the wrong way round.

### `FirstOrNullAsync` and `ExistsAsync` read only one page

**SemVer:** Patch
**Trigger:** The next release of this package.
**Noted:** 2026-12-19

Both predicate methods call `ReadNextAsync` once. Cosmos can return an empty page while
`HasMoreResults` is still true, and the methods then answer "not found" for an item that exists.
Found by reading; confirm against the emulator. Read until an item or the end of the results.

### Enforce the ten-operation patch limit, counting the audit fields

**SemVer:** Patch
**Trigger:** The next release of this package.
**Noted:** 2026-12-19

`PatchOperationBuilder.CanAddPatchOperation` tests `Count > 10` before adding, so it accepts
eleven operations. `UpdatePartialAsync` then adds two more for an `IAuditableEntity`, so such an
entity has room for eight. Nine reach Cosmos as eleven and are refused there; ten fail with a
message that says the caller exceeded ten. Reject the ninth with a message that says why.

### `CreateAsync` changes the id again when it is retried

**SemVer:** Patch
**Trigger:** The next release of this package.
**Noted:** 2026-12-19

When the partition key differs from the id, `GenerateItemId` appends the partition key to
`entity.Id` in place. Calling `CreateAsync` again with the same instance, for example after a
failed call, appends it a second time. Leave an id that already ends with the suffix alone.

### Support more than one `[UniqueKey]` on a property

**SemVer:** Patch
**Trigger:** The next release of this package.
**Noted:** 2026-12-19

The attribute allows several per property, but `UniqueKeyPolicyResolver` reads a single one and
throws `AmbiguousMatchException`. Read them all.

### Hard delete returns null

**SemVer:** Patch
**Trigger:** The next release of this package.
**Noted:** 2026-12-19

`DeleteAsync(id, cancellationToken, softDelete: false)` returns `response.Resource`, and Cosmos
returns no content for a delete. The entity overload does the same when `OptimizeBandwidth` is
off. The contract says the deleted entity is returned. Found by reading.

### Move to `Cirreum.Persistence.NoSql` 2.0

**SemVer:** Major
**Trigger:** The .NET 11 branch of this package.
**Noted:** 2026-12-19

`IEtagEntity.Etag` has a setter there, so assign the new ETag directly and remove the `init`
workaround. `QueryAsync` parameters are `object?`: update both repositories, and the string pairs
in `DefaultProtectedRepository.CascadeAncestorUpdateAsync`.

### Make `InMemoryRepository` behave like the Cosmos repository

**SemVer:** Minor
**Trigger:** The next minor of this package.
**Noted:** 2026-12-19

- It serializes with Newtonsoft.Json, which ignores `[JsonPropertyName]`, so `Etag` is always
  blank on entities it returns.
- A stale ETag is accepted: `UpdateAsync` builds the conflict exception and does not throw it,
  and the overload without `ignoreEtag` skips the check.
- `IncrementByPath` is not recorded, and `Add`, `Remove` and `Increment` are not applied.
- It throws `CosmosException` where the Cosmos repository throws `NotFoundException`,
  `AlreadyExistsException` and `ConcurrencyException`.
