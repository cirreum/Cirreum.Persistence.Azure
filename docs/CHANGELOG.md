# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Breaking

- Targets `net11.0` only. `net10.0` applications stay on 4.x. See [MIGRATION-v5.md](MIGRATION-v5.md).
- On `Cirreum.Persistence.NoSql` 2.0: `QueryAsync(parameterizedQuery, parameters)` takes `object?` values, and
  `Etag` has a setter. Also on `Cirreum.Domain` 6.0 and `Cirreum.ServiceProvider` 2.0.
- An auditable entity's `UpdatePartialAsync` takes at most eight operations, and any other entity's at most ten.
  Two are kept for the audit fields. Nine reached Cosmos DB as eleven and were refused there.
- The in-memory repository serializes with System.Text.Json, checks ETags, and throws `NotFoundException`,
  `AlreadyExistsException` and `ConcurrencyException` instead of `CosmosException`. `UpdateAsync(entity)`
  checks the ETag; it skipped the check.

### Changed

- Each host keeps its own instance settings in its services. A second host in the same process with the same
  service key got the first host's settings.
- The in-memory repository applies `Add`, `Remove` and `Increment`, and records `IncrementByPath`.
- References `Microsoft.Extensions.Caching.Memory`, which `Cirreum.ServiceProvider` 2.0 no longer brings in.

### Fixed

- With `OptimizeBandwidth` on (the default), `CreateAsync`, `UpdateAsync` and a soft delete return the entity
  with the ETag Cosmos DB assigned. Updating an entity returned by `CreateAsync` threw "Missing valid ETag", and
  one returned by `UpdateAsync` was refused as a conflict. The setting's documentation described `true` and
  `false` the wrong way round.
- `FirstOrNullAsync` and `ExistsAsync` with a predicate read until they find an item or the results end. They
  read one page, and Cosmos DB can return an empty page before the item.
- `CreateAsync` tried again with the same entity keeps its id. It appended the partition key a second time.
- A property can belong to more than one `[UniqueKey]`. It threw `AmbiguousMatchException`.
- A hard delete returns the deleted entity. It returned null.
- Each instance has its own health result. A second instance reported the first one's cached result, so a
  failing database could show as healthy. A cancelled health check no longer releases a lock it never took.
- A host configured only through `AddCosmosDb` can build a repository. The container factory and query
  processor were registered only from configuration.

## [4.3.0] - 2026-12-14

### Changed

- `[IndexingPolicy]` is optional. An entity that declares `[IncludedPath]`, `[ExcludedPath]`,
  `[CompositeIndex]` or `[SpatialIndex]` without it resolves to a consistent, automatic
  indexing policy carrying what it declared. Before, those attributes were ignored and the
  entity had no policy. `[IndexingPolicy]` remains the way to choose a mode or turn automatic
  indexing off.
- A resolved indexing policy that neither includes nor excludes the root path (`/*`) now
  includes it, in `CosmosContainerDefinition`, in `ToArmResource()` and in the properties a
  container is created with. A policy with `IndexingMode.None` is unchanged.
- Existing containers are not modified. A newly created container, and a deployment from
  `ToArmResource()`, receives the declared indexes.
- Entities that share a container are compared on the resolved policy. An entity whose index
  attributes were ignored before can now disagree with a sibling that declares none, which is
  reported as a conflict by `CosmosContainerDefinition.GetAll` and when the container is
  first used. An explicit default policy and no policy still agree.
## [4.2.0] - 2026-12-14

### Added

- `CosmosContainerDefinition` reports the container settings an entity type declares, with
  no Cosmos connection and no service registration:
  - `Get<TEntity>()` / `Get(Type)` for one entity type;
  - an optional `JsonNamingPolicy` on `Get` and `GetAll` for an instance that does not
    serialize in camel case (see Fixed);
  - `GetAll(...)` over assemblies or entity types returns one definition per container and
    throws `InvalidOperationException`, with the same differences text as the runtime check,
    when two entities declare different settings for one container;
  - `UniqueKeys` and `IndexingPolicy` (`CosmosIndexingPolicy`, `CosmosCompositePath`,
    `CosmosSpatialIndex`) are structured lists; `IndexingPolicy` is `null` when the entity
    declares none;
  - `TimeToLive` (`CosmosTimeToLive`) is `Off`, `Enabled`, or `EnabledWithDefault` with its
    seconds;
  - `PartitionKeyVersion` reports the partition key definition version (2);
  - `ToContainerProperties()` returns the Cosmos SDK `ContainerProperties`;
  - `ToArmResource()` returns the `resource` object of an Azure Resource Manager
    `sqlDatabases/containers` resource (`defaultTtl`, `partitionKey.paths`, lower-case
    indexing mode and sort orders), omitting settings the entity does not declare.
- Containers are auto-created from `CosmosContainerDefinition`, so the definition a tool
  reads is the definition a container is created with.

### Changed

- A LINQ query that refers to a property that is never stored (`[JsonIgnore]`) now throws
  `InvalidOperationException` naming the property. Previously it was translated to a
  property no document has and matched nothing. This applies to `Entity.ModifiedOn`, which
  is computed from `_ts`: query `ModifiedOnRaw` (Unix time in seconds) instead. `CreatedOn`
  is stored and is unaffected.

### Fixed

A stored property has one name, decided by the serializer: `[JsonPropertyName]` when
present, otherwise the instance's `SerializationOptions.NamingPolicy`. Queries and derived
container paths did not all follow that rule. They do now.

- LINQ queries name a property as it is stored. Previously every query used the camel-cased
  C# property name, so:
  - a predicate on a property with `[JsonPropertyName]` named a property no document has
    and matched nothing. This included `Entity.Etag` (`_etag`) and `Entity.ModifiedOnRaw`
    (`_ts`);
  - with a `NamingPolicy` other than `CamelCase`, every predicate did the same.

  Queries on properties without `[JsonPropertyName]`, under the default policy, are
  translated exactly as before, including how constants (dates, enums, GUIDs, numbers) are
  written.
- Index and unique-key paths derived from a property name follow the instance's
  `NamingPolicy`. Previously they were always camel-cased. Unchanged under the default
  policy.
- The `ModifiedBy` and `ModifiedInTimeZone` paths written by `UpdatePartialAsync` follow
  `[JsonPropertyName]` and the instance's `NamingPolicy`. Unchanged under the default policy.
- A `[UniqueKey]` with a `null` path now uses the stored property name, as the indexing
  attributes do. Previously it used the C# property name unchanged (`/Email`), a path no
  stored document has under the default camel-case serialization.
- The package no longer requires the ASP.NET Core shared framework. It declared a reference to
  `Microsoft.AspNetCore.App` and used nothing from it, which made every application that
  referenced it depend on the ASP.NET Core runtime. `IHttpClientFactory` now comes from the
  `Microsoft.Extensions.Http` package.

### Updated

- Updated NuGet packages (.NET 10.0.16 security servicing wave).

## [4.1.0] - 2026-12-03

### Added

- Container time-to-live is set when a container is auto-created
  (`IsAutoResourceCreationEnabled`):
  - an entity with `[DefaultTimeToLive(...)]` creates its container with that default,
    whether or not it implements `ITimeToLiveEntity`;
  - an entity that implements `ITimeToLiveEntity` and declares no default creates its
    container with time-to-live on and no default, so only entities that set `TimeToLive`
    expire;
  - any other entity leaves time-to-live off, as before.
- When an auto-created container already exists and its time-to-live differs from what the
  entity declares, the difference is logged: a warning when the entity declares
  `[DefaultTimeToLive]`, information otherwise. Existing containers are never modified.

### Changed

- Entities that share a container must declare the same container settings (partition key
  path, unique keys, indexing policy, time-to-live). With `IsAutoResourceCreationEnabled`,
  the first operation on an entity whose settings differ from those of an entity already
  resolved for the same container and service key now throws `InvalidOperationException`
  naming both entities and the settings that differ. Previously the container was created
  from whichever entity was used first and the other declaration was ignored. Declare shared
  settings once, for example on a base record both entities derive from.

### Fixed

- `TimeToLive` set on an entity is now written to and read from the stored document as
  `ttl` (fixed in Cirreum.Persistence.NoSql 1.1.0; this release takes that version).

## [4.0.14] - 2026-11-29

### Updated

- Updated NuGet packages (.NET 10.0.15 servicing wave).

## [4.0.12] - 2026-10-27

### Updated

- Updated NuGet packages.

## [4.0.11] - 2026-10-26

### Updated

- **`Cirreum.Domain`** — `5.1.0` → `5.1.1` (re-pinned against `Cirreum.Contracts` 6.2.0, host invocations). Where referenced, **`Cirreum.Messaging.Distributed`** — `2.0.6` → `2.1.0` (envelope `Subject`).

## [4.0.10] - 2026-10-25

### Updated

- Updated NuGet packages.

## [4.0.9] - 2026-08-29

### Updated

- Updated NuGet packages.

## [4.0.8] - 2026-08-25

### Updated

- Updated NuGet packages.

## [4.0.7] - 2026-08-24

### Updated

- Updated NuGet packages.

## [4.0.6] - 2026-08-20

### Updated

- Updated NuGet packages.

## [4.0.5] - 2026-08-19

### Updated

- Updated NuGet packages.

## [4.0.4] - 2026-08-17

### Updated

- Updated NuGet packages.

## [4.0.3] - 2026-08-04

### Updated

- Updated NuGet packages (Cirreum spine 4.2.0 wave: `Cirreum.Contracts` 4.2.0 / `Cirreum.Domain` 4.2.0 and current patch releases).

## [4.0.2] - 2026-07-31

### Updated

- Updated NuGet packages (Cirreum spine 4.0.1 wave: `Cirreum.Contracts` 4.0.1 / `Cirreum.Domain` 4.0.1 / `Cirreum.Kernel` 2.0.1 / `Cirreum.AuthenticationProvider` 2.0.3).

## [4.0.1] - 2026-07-30

### Security

- **`IProtectedRepository<T>.CreateAsync` verifies the authorized parent IS the persisted
  parent.** It previously authorized the caller against the `parentResourceId` argument without
  checking it matched the entity's declared `ParentResourceId` — a caller could authorize against
  a parent they held rights on while persisting the entity under (and inheriting the ACL of) a
  different parent nobody authorized. A mismatch now throws `ArgumentException` before any
  permission check or write.

### Fixed

- **ACL ancestor-chain patches and the move-cascade query now use the instance's configured
  serializer naming** (`[JsonPropertyName]` → configured naming policy) instead of hardcoded
  camelCase strings. Under a snake/kebab naming policy the previous behavior silently wrote a
  phantom camelCase property, leaving the real ancestor chain unmaintained. The expression-based
  `PatchOperationBuilder` paths honor the configured naming policy for the same reason.
- **`CreateAsync` returns the persisted entity** — after the ancestor-chain patch, the entity is
  re-read so callers observe the materialized `AncestorResourceIds` instead of the pre-patch
  values.
- **In-memory repository applies path-based patch operations.** `SetByPath`/`ReplaceByPath`/
  `AddByPath`/`RemoveByPath` were silently ignored by `InMemoryRepository.UpdatePartialAsync`
  (only expression-based operations were applied), so the protected repository's ancestor patches
  were no-ops in tests. Path operations now resolve back to the entity property
  (`[JsonPropertyName]` → camelCase → case-insensitive name) and are applied. The partial-update
  item lookup also compared the raw partition-key string to `PartitionKey.ToString()` (the JSON
  form) and could never match — it now compares constructed `PartitionKey` values as
  `RestoreAsync` does.
- **`MoveAsync` documents its cascade semantics** — the descendant cascade is not atomic;
  re-running the move with the same target heals a partially-updated tree.
- **First test suite** (`tests/Cirreum.Persistence.Azure.Tests`): protected-repository create/move
  enforcement, parent cross-check, ancestor materialization, patch-path naming, and in-memory
  patch application. README and internal docs corrected (the ACL surface intentionally does not
  extend `IRepository<T>`; the authorization-pipeline dependency and in-memory raw-SQL limitation
  are now stated).

### Updated

- Re-pinned `Cirreum.Domain` `2.0.0` → `3.0.0` (restores operation-authorization enforcement;
  carries the `IPolicyAuthorizer` rename — see Cirreum.Domain `MIGRATION-v3.md`).

## [4.0.0] - 2026-07-29

### Breaking

- **Identity-based authentication with `IsAutoResourceCreationEnabled` is rejected at startup.**
  When the connection value is an account endpoint URI (identity auth), registration throws
  `NotSupportedException` if `IsAutoResourceCreationEnabled` is `true`: Cosmos DB data-plane RBAC
  cannot create databases or containers, so auto-creation under identity auth 403s at the first
  missing resource — at runtime, in production, after startup looked healthy. The flag defaults to
  `true`, so **every existing endpoint-auth configuration must now set it to `false` explicitly**
  and provision resources as infrastructure-as-code. Key-based connection strings are unaffected.
  See `MIGRATION-v4.md`.

### Added

- **Configurable credentials for identity-based authentication** via the nested `Credential` block
  from `Cirreum.ServiceProvider` 1.1.0 (`Mode`: `Default` / `ManagedIdentity` / `Developer`, plus
  optional `IdentityId` selecting a user-assigned managed identity). The endpoint path previously
  hardcoded `new DefaultAzureCredential()` with no options — no tenant pinning, no identity
  selection.
- `Identifier` on the instance settings now resolves as the Entra tenant, forwarded to every
  tenant-aware credential.
- A `Credential` block alongside a key-based connection string fails at startup with
  `InvalidOperationException` — identity configuration cannot apply to key authentication, and
  silently ignoring it would misrepresent how the instance authenticates.
- An unrecognized `CredentialMode` value fails at startup instead of silently degrading to the
  default chain.

## [3.0.0] - 2026-07-27

### Added

- **`AzureCosmosDefaults.HttpClientName`** — Cosmos gateway traffic now goes through a *named*
  `IHttpClientFactory` client (`"Cirreum.Cosmos"`) instead of the factory's unnamed one. Previously
  the only way to shape the handler underneath Cosmos was `ConfigureHttpClientDefaults`, which
  reaches every default client in the application rather than just this one:

  ```csharp
  builder.Services.AddHttpClient(AzureCosmosDefaults.HttpClientName)
      .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler {
          PooledConnectionLifetime = TimeSpan.FromSeconds(30),
          ConnectTimeout = TimeSpan.FromSeconds(2)
      });
  ```

  The framework names the client but deliberately does **not** configure it. The right handler values
  are environment-specific — aggressive recycling suits a local emulator behind a proxy and causes
  needless churn against real Azure — and `ConfigurePrimaryHttpMessageHandler` is last-write-wins, so
  a framework-supplied handler would fight the application's own. Stock defaults stay in place unless
  the application says otherwise, so nothing changes for anyone who doesn't opt in.

### Fixed

- **A blank `ApplicationName` no longer reaches the Cosmos SDK.** The user-agent name was built with
  `settings.ApplicationName ?? "Cirreum"`, which substitutes the default for `null` but not for an
  empty or whitespace string — and the SDK rejects `""` as an HTTP User-Agent value, so an instance
  configured with a blank name failed at client construction rather than falling back. The check is
  now `IsNullOrWhiteSpace`.

  The framework's own identity is also folded in: `ApplicationName` becomes
  `"{yours} cirreum/{version}"`, or just `cirreum/{version}` when none is configured. It previously
  went on the `HttpClient`'s default request headers, where the SDK — which sets `User-Agent` per
  request from its own container plus `ApplicationName` — would likely have overwritten it. One
  mechanism now, and it is the SDK's documented one.
- **Container resolution is now cached per service key instead of repeated on every operation.**
  Every repository call — read, write, delete, count, query — began by resolving its container, and
  nothing cached the result. What that cost depends on `IsAutoResourceCreationEnabled`:

  - **Off** (the production posture): `GetDatabase`/`GetContainer` are local constructions that never
    touch the network, so there is no latency change. What goes away is per-operation overhead — a
    keyed DI resolve, two SDK object allocations, and an async state machine on every read and write.
  - **On** (the default, and how development and bootstrapping run): resolving meant two Cosmos
    metadata round trips — `CreateDatabaseIfNotExistsAsync` and `CreateContainerIfNotExistsAsync`,
    each of which reads before it creates — paid on every operation for the life of the process.

  While the database and container did not yet exist, each of those reads returned **404** — so
  seeding a fresh service emitted a stream of expected not-founds through logs and, with distributed
  tracing enabled, through telemetry as failed dependency calls. That is the actual source of the
  not-found noise during seeding; the severity change below is a separate and smaller improvement.

  Resolution is now single-flighted per key, so a burst of concurrent first callers produces one
  resolution rather than one each. A failure is not cached — a transient error during startup would
  otherwise be permanent for the process.

  **Behavioural note:** auto-creation now runs once per key per process rather than on every
  operation. A database or container deleted underneath a running process is no longer silently
  recreated by the next call; operations against it fail until the process restarts. This only
  affects `IsAutoResourceCreationEnabled`, which is a development convenience rather than a
  production posture.

### Changed

- **A point read that finds nothing now logs at `Debug` instead of `Error`.** Event `20301` fired at
  `Error` severity for every miss — a 404 from Cosmos, or an item present but soft-deleted — even
  though the repository translates both into `NotFoundException`, which is the outcome `TryGet`
  semantics, existence probes and `Result`-pipeline mapping routinely expect. Every legitimate miss
  therefore reached production telemetry as a false alarm and could trip log-based alerting.

  Both of the event's call sites raise it for an ordinary miss, so this is not a narrowing of when
  `Error` is used — it is the whole event. Nothing else in the package logged a miss at `Error`; the
  one remaining `Error` (`ContainerFactory`, "failed to get container") is a genuine fault and is
  unchanged.

  **The event id `20301` is deliberately unchanged**, so log filters keyed on the number keep
  working. What changes is the severity, the message text, and the event name — `CosmosPointReadException`
  becomes `CosmosPointReadMiss`. The exception is still attached, so Cosmos diagnostics and the RU
  charge remain available to anyone enabling `Debug` for this category.

### Removed

- A stale duplicate `CHANGELOG.md` at the repository root, superseded by `docs/CHANGELOG.md` when the
  repo adopted the standard layout. It had been frozen at `2.0.0` since 2026-04-25 while the package
  shipped through `2.1.5`, and nothing referenced it — but it was the first thing a visitor to the
  repository saw.

## [2.1.5] - 2026-07-24

### Updated

- Updated NuGet packages.

## [2.1.4] - 2026-07-24

### Updated

- Updated NuGet packages.

## [2.1.3] - 2026-07-20

### Updated

- Updated NuGet packages.

## [2.1.2] - 2026-07-19

### Updated

- Updated NuGet packages.

## [2.1.1] - 2026-07-11

### Fixed

- Replaced leftover legacy `corr` naming with `cirreum`:
  - The Cosmos client's HTTP `User-Agent` product token is now `cirreum/{version}` (was `corr/{version}`).
  - The default `AzureCosmosInstanceSettings.DatabaseId` is now `cirreum-db` (was `corr-db`).

> **Upgrade note:** applications that relied on the default `DatabaseId` (i.e. never set it explicitly) will, after upgrading, target a database named `cirreum-db` instead of `corr-db`. With auto resource creation enabled (the default), an empty `cirreum-db` will be created and the existing `corr-db` data will appear missing. To keep using the existing database, set `"DatabaseId": "corr-db"` explicitly in configuration.

## [2.1.0] - 2026-07-11

### Added

- `AzureCosmosClientSettings` — a curated, configuration-bindable subset of `CosmosClientOptions`, exposed as `AzureCosmosInstanceSettings.ClientOptions`. Applications can now set safe Cosmos client knobs from configuration: `ConnectionMode`, `LimitToEndpoint`, `ConsistencyLevel`, `ApplicationRegion`/`ApplicationPreferredRegions`, request timeout and 429 retry settings, and gateway/direct-mode tuning. The headline case is `ConnectionMode: Gateway`, required by the Linux (vnext) Cosmos DB emulator and recommended for containerized workloads.

### Changed

- `AzureCosmosInstanceSettings.ClientOptions` now binds the curated `AzureCosmosClientSettings` instead of the raw SDK type. Configured values overlay the underlying `CosmosClientOptions` exactly once, before the `configureClientOptions` callback runs, so code-level configuration always wins over configuration-bound values. The raw SDK options remain internal (`SdkClientOptions`). Provider-managed options (`Serializer`, `HttpClientFactory`, `ApplicationName`, `EnableContentResponseOnWrite`, `AllowBulkExecution`) are not exposed to configuration.

> Note: a previously-inert `"ClientOptions"` block in an existing consumer's configuration will start taking effect for the curated options after upgrading (most significantly `ConnectionMode`). Review existing `"ClientOptions"` configuration before upgrading.

## [2.0.10] - 2026-07-07

### Updated

- Updated NuGet packages.

## [2.0.9] - 2026-07-05

### Updated

- Updated NuGet packages.

## [2.0.8] - 2026-07-04

### Updated

- Updated NuGet packages.

## [2.0.7] - 2026-07-04

### Updated

- Updated NuGet packages.

## [2.0.6] - 2026-07-04

### Updated

- Updated NuGet packages.

## [2.0.5] - 2026-05-10

### Updated

- Updated NuGet packages.

## [2.0.4] - 2026-05-07

### Updated

- Updated NuGet packages.

## [2.0.3] - 2026-05-01

### Updated

- Updated NuGet packages.
