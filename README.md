# Cirreum.Persistence.Azure

[![NuGet Version](https://img.shields.io/nuget/v/Cirreum.Persistence.Azure.svg?style=flat-square&labelColor=1F1F1F&color=003D8F)](https://www.nuget.org/packages/Cirreum.Persistence.Azure/)
[![NuGet Downloads](https://img.shields.io/nuget/dt/Cirreum.Persistence.Azure.svg?style=flat-square&labelColor=1F1F1F&color=003D8F)](https://www.nuget.org/packages/Cirreum.Persistence.Azure/)
[![GitHub Release](https://img.shields.io/github/v/release/cirreum/Cirreum.Persistence.Azure?style=flat-square&labelColor=1F1F1F&color=FF3B2E)](https://github.com/cirreum/Cirreum.Persistence.Azure/releases)
[![License](https://img.shields.io/badge/license-MIT-F2F2F2?style=flat-square&labelColor=1F1F1F)](https://github.com/cirreum/Cirreum.Persistence.Azure/blob/main/LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10.0-003D8F?style=flat-square&labelColor=1F1F1F)](https://dotnet.microsoft.com/)

**Enterprise-grade Azure Cosmos DB persistence layer for .NET applications**

## Overview

**Cirreum.Persistence.Azure** provides a production-ready persistence layer for Azure Cosmos DB with NoSQL support. Built on the repository pattern, it seamlessly integrates with the Cirreum Foundation Framework to deliver consistent, scalable data access patterns.

## Key Features

- **Repository Pattern Implementation** - Clean abstraction over Azure Cosmos DB operations
- **Object-Level ACL** - `IProtectedRepository<T>` enforces per-entity permissions through `IResourceAccessEvaluator`, with hierarchy walks and per-request L1 caching
- **Soft Delete with Audit** - Opt-in soft-delete is the default destructive path; tracks `DeletedBy`, `DeletedOn`, and time zone via `IDeletableEntity`
- **Multi-Instance Support** - Keyed service registration for multiple database connections
- **Declarative Indexing Policies** - Attribute-driven indexing configuration on entity classes
- **In-Memory Testing** - Built-in in-memory repository for unit testing
- **Health Checks** - Native ASP.NET Core health check integration
- **Performance Optimized** - Bandwidth optimization and efficient query processing
- **Security Integrated** - User context tracking and Azure Identity support
- **Strongly Typed** - Full generic support with compile-time type safety

## Quick Start

```csharp
// Program.cs - Register with IHostApplicationBuilder
builder.AddCosmosDb("default", settings => {
    settings.ConnectionString = "AccountEndpoint=https://...;AccountKey=...";
    settings.DatabaseId = "MyDatabase";
    settings.OptimizeBandwidth = true;
});

// Inject and use repository (primary constructor)
public sealed class UserService(
    [FromKeyedServices("default")] IRepository<User> repository) {

    public Task<User?> GetUserAsync(string id, CancellationToken ct) =>
        repository.GetAsync(id, cancellationToken: ct);
}
```

## Configuration

### Programmatic Configuration

```csharp
// Simple connection string
builder.AddCosmosDb("default", "AccountEndpoint=https://...;AccountKey=...");

// Full configuration
builder.AddCosmosDb("default", settings => {
    settings.ConnectionString = "AccountEndpoint=https://...;AccountKey=...";
    settings.DatabaseId = "MyDatabase";
    settings.ApplicationName = "MyApp";
    settings.OptimizeBandwidth = true;
    settings.AllowBulkExecution = false;
    settings.IsAutoResourceCreationEnabled = true;
}, clientOptions => {
    clientOptions.ConnectionMode = ConnectionMode.Direct;
}, healthOptions => {
    healthOptions.ContainerIds = ["users", "orders"];
});
```

### Multiple Database Instances

```csharp
// Register multiple databases with keyed services
builder.AddCosmosDb("primary", "AccountEndpoint=https://primary.documents.azure.com;AccountKey=...");
builder.AddCosmosDb("analytics", "AccountEndpoint=https://analytics.documents.azure.com;AccountKey=...");

// Inject specific instance
public class AnalyticsService([FromKeyedServices("analytics")] IRepository<Event> repository)
{
    // Uses the analytics database connection
}
```

### appsettings.json Configuration

```json
{
  "ServiceProviders": {
    "Persistence": {
      "Azure": {
        "default": {
          "Name": "MyCosmosDb",
          "DatabaseId": "MyDatabase",
          "ApplicationName": "MyApp",
          "OptimizeBandwidth": true,
          "AllowBulkExecution": false,
          "IsAutoResourceCreationEnabled": true,
          "HealthOptions": {
            "ContainerIds": ["users", "orders"]
          }
        }
      }
    }
  }
}
```

The `Name` property is used to resolve the connection string via `Configuration.GetConnectionString(name)`. For production, store connection strings in Azure Key Vault using the naming convention `ConnectionStrings--{Name}` (e.g., `ConnectionStrings--MyCosmosDb`).

> **`IsAutoResourceCreationEnabled` — turn it off in production.**
>
> It defaults to `true` so a first run works with no configuration, and the samples above show it on because they are getting-started samples. That is a convenience, not a recommendation for how to run.
>
> It exists for local development and for seeding a new environment, where having the schema appear on first run is the point. In production, resources are normally provisioned as infrastructure as code — leaving this on means the application creates anything it finds missing, with throughput and indexing taken from entity attributes rather than from the deployment that owns those decisions.
>
> ```json
> "IsAutoResourceCreationEnabled": false
> ```
>
> Cost is bounded either way: container resolution is cached per service key, so the existence checks run once per key per process rather than on every repository operation.

## Identity-Based Authentication (Entra)

Set the connection value to the **account endpoint URI** instead of a key-based connection string
and the provider authenticates with Entra. The nested `Credential` block (shared across Cirreum
providers) selects how:

```json
"default": {
  "Name": "MyCosmosDb",
  "DatabaseId": "MyDatabase",
  "Identifier": "<tenant-id, optional>",
  "IsAutoResourceCreationEnabled": false,
  "Credential": { "Mode": "ManagedIdentity", "IdentityId": "<user-assigned-client-id>" }
}
```

| Mode | Credential | When to use |
| --- | --- | --- |
| `Default` | `DefaultAzureCredential` | General-purpose; tries the full credential chain |
| `ManagedIdentity` | `ManagedIdentityCredential` | Production; deterministic, no chain fallback |
| `Developer` | Visual Studio → Azure CLI → Azure PowerShell | Local runs as the signed-in developer |

`IdentityId` selects a user-assigned managed identity (under `Default` it pins the chain's
managed-identity leg; ignored by `Developer`). `Identifier` sets the Entra tenant for the
tenant-aware credentials. Omitting the `Credential` block entirely means `Default`.

Two configurations are rejected at startup rather than discovered at runtime:

- **Identity auth + `IsAutoResourceCreationEnabled`** — not supported. Cosmos DB data-plane RBAC
  cannot create databases or containers, so auto-creation under identity auth would 403 at the
  first missing resource. Set `"IsAutoResourceCreationEnabled": false` and provision resources as
  infrastructure-as-code.
- **A `Credential` block with a key-based connection string** — a contradiction; identity
  configuration cannot apply to key authentication.

The identity needs **data-plane RBAC** on the account — the built-in *Cosmos DB Data Contributor*
role covers item operations and the `readMetadata` action the health check needs to read the
database. Control-plane (ARM) roles like account *Contributor* do not grant data access, and
data-plane roles do not grant resource creation — which is exactly why auto-creation is rejected.

## Tuning Cosmos HTTP traffic

Gateway traffic goes through a named `IHttpClientFactory` client, so you can shape the handler under Cosmos without touching every other client in the application:

```csharp
builder.Services.AddHttpClient(AzureCosmosDefaults.HttpClientName)
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler {
        PooledConnectionLifetime = TimeSpan.FromSeconds(30),
        PooledConnectionIdleTimeout = TimeSpan.FromSeconds(15),
        ConnectTimeout = TimeSpan.FromSeconds(2)
    });
```

The framework names the client but deliberately does **not** configure it. The right handler values are environment-specific — the aggressive recycling above suits a local emulator and is needless churn against real Azure — and `ConfigurePrimaryHttpMessageHandler` is last-write-wins, so a framework-supplied handler would fight yours. Leave it alone and stock defaults apply.

> **Do not set `HttpClient.Timeout` on this client.** The SDK owns the request budget through `RequestTimeout` and enforces it with cancellation tokens. An `HttpClient.Timeout` shorter than that budget preempts the SDK's retry logic, so a retryable transient surfaces as `CosmosOperationCanceledException` instead of a 408 or 503 the SDK can classify. Tune `RequestTimeout` in configuration instead.

### Emulator dev-loop stalls

If you run the Linux Cosmos emulator behind Docker Desktop and see requests stall for seconds after an idle gap, this is why: the port proxy silently drops idle pooled connections without sending a FIN or RST, so the client never learns they are dead. The next gateway metadata call — typically the collection-cache lookup on the first operation after the gap — rides a dead connection and blocks until `RequestTimeout` elapses and the retry fires.

Usually that is just a slow first request. It turns into a hard failure when the caller is itself on a deadline: an inbound webhook whose connector timeout expires mid-request aborts the operation rather than waiting.

Two settings together fix it — a short pooled-connection lifetime on the handler above, so the dead-connection window never opens, and a low `RequestTimeout` so any residual stall fails fast enough to retry inside the caller's window:

```json
"ClientOptions": { "RequestTimeout": "00:00:02" }
```

Both are development settings. Against real Azure the connection recycling buys nothing and a two-second `RequestTimeout` is too aggressive.

## Declarative Indexing Policy

When `IsAutoResourceCreationEnabled` is `true`, containers are auto-created with indexing policies defined directly on your entity classes via attributes from `Cirreum.Persistence.NoSql`:

```csharp
[Container("tasks")]
[PartitionKeyPath("/clientId")]
[IndexingPolicy(IndexingMode.Consistent, Automatic = true)]
[ExcludedPath("/description/*")]
[ExcludedPath("/content/*")]
[ExcludedPath("/*")]
public record TaskItem : Entity {

    [IncludedPath]
    [CompositeIndex("type-client-date", CompositePathSortOrder.Ascending, position: 0)]
    [CompositeIndex("type-client-status-date", CompositePathSortOrder.Ascending, position: 0)]
    public string Type { get; set; }

    [IncludedPath]
    [CompositeIndex("type-client-date", CompositePathSortOrder.Ascending, position: 1)]
    [CompositeIndex("type-client-status-date", CompositePathSortOrder.Ascending, position: 1)]
    public string ClientId { get; set; }

    [IncludedPath]
    [CompositeIndex("type-client-status-date", CompositePathSortOrder.Ascending, position: 2)]
    public string Status { get; set; }

    [IncludedPath]
    [CompositeIndex("type-client-date", CompositePathSortOrder.Descending, position: 2)]
    [CompositeIndex("type-client-status-date", CompositePathSortOrder.Descending, position: 3)]
    public DateTimeOffset CreatedAt { get; set; }

    public string Description { get; set; }
    public string Content { get; set; }

}
```

The resolver automatically derives JSON paths from `[JsonPropertyName]` attributes or camelCase property names. An entity that declares no index attribute at all uses the Cosmos DB default policy (auto-index all paths).

`[IndexingPolicy]` is optional. An entity that declares `[IncludedPath]`, `[ExcludedPath]`, `[CompositeIndex]` or `[SpatialIndex]` without it gets a consistent, automatic policy carrying what it declared; add `[IndexingPolicy]` to choose another mode or to turn automatic indexing off.

Cosmos requires a policy to include or exclude the root path (`/*`). A policy that does neither includes it, so a policy with only composite indexes still indexes every property. To index only chosen properties, declare `[ExcludedPath("/*")]` as in the example above.

Entities that share a container must resolve to the same policy. One that declares indexes and one that declares none disagree.

### Supported Attributes

| Attribute | Target | Description |
|-----------|--------|-------------|
| `[IndexingPolicy]` | Class | Sets indexing mode (`Consistent`, `Lazy`, `None`) and `Automatic` flag; optional when the defaults (`Consistent`, automatic) are wanted |
| `[IncludedPath]` | Property | Includes the property path in indexing (auto-derives `/{name}/?`) |
| `[ExcludedPath]` | Class | Excludes a path from indexing (supports wildcards) |
| `[CompositeIndex]` | Property | Groups properties into composite indexes by name, ordered by position |
| `[SpatialIndex]` | Property | Adds spatial indexing (`Point`, `LineString`, `Polygon`, `MultiPolygon`) |

## Time to Live

An entity that implements `ITimeToLiveEntity` (including every `Entity`-derived type) can set `TimeToLive`, stored as `ttl` on the document. Set it to `null` to use the container default, or to `Timeout.InfiniteTimeSpan` to never expire.

Cosmos DB only honors `ttl` when time-to-live is enabled on the container. When `IsAutoResourceCreationEnabled` is `true`, a container is created with:

| Entity | Container time-to-live |
|--------|------------------------|
| Has `[DefaultTimeToLive(...)]` | On, with that default |
| Implements `ITimeToLiveEntity`, no attribute | On, no default (only entities that set `TimeToLive` expire) |
| Neither | Off |

```csharp
[Container("sessions")]
[DefaultTimeToLive(hours: 12)]
public record Session : Entity { }
```

An existing container is never modified. If its setting differs from the declared one, the difference is logged on first use; update the container yourself. Time-to-live is measured from each document's last write, so enabling a default on an existing container deletes documents older than that default.

## Shared Containers

Entities that map to the same container must declare the same container settings: partition key path, unique keys, indexing policy and time-to-live. When `IsAutoResourceCreationEnabled` is `true`, the first operation on an entity whose settings differ from an entity already resolved for that container throws `InvalidOperationException` naming both entities and the differing settings.

Declare the container once, on a base record:

```csharp
[Container("messages")]
[PartitionKeyPath("/partition")]
[DefaultTimeToLive(days: 730)]
public abstract record MessageEntity : Entity { }

public record SmsMessage : MessageEntity { }
public record EmailMessage : MessageEntity { }
```

## Reading Container Definitions

`CosmosContainerDefinition` reports the container settings an entity type declares. It needs no Cosmos connection and no service registration, and it is what a container is created from when `IsAutoResourceCreationEnabled` is `true`. Use it to generate infrastructure (Bicep, ARM) for accounts where the application does not create its own containers.

```csharp
// One entity type
var definition = CosmosContainerDefinition.Get<Order>();

// One definition per container, across an assembly or a set of types.
// Throws if two entities declare different settings for the same container.
var containers = CosmosContainerDefinition.GetAll(typeof(Order).Assembly);

// For an instance that does not serialize in camel case, pass its naming policy
var snake = CosmosContainerDefinition.GetAll(JsonNamingPolicy.SnakeCaseLower, typeof(Order).Assembly);

foreach (var container in containers) {
    JsonObject resource = container.ToArmResource();
}
```

| Member | Meaning |
|--------|---------|
| `ContainerId`, `PartitionKeyPath`, `PartitionKeyVersion` | The container id and its partition key |
| `UniqueKeys` | Each unique key as its list of paths; empty when none is declared |
| `IndexingPolicy` | The declared policy; `null` when the entity declares no index attribute and the Cosmos default applies |
| `TimeToLive` | `Off`, `Enabled` (no container default), or `EnabledWithDefault` with `DefaultSeconds` |
| `EntityTypes` | The entity types the definition was resolved from |
| `ToContainerProperties()` | The Cosmos SDK `ContainerProperties` |
| `ToArmResource()` | The `resource` object of a `Microsoft.DocumentDB/databaseAccounts/sqlDatabases/containers` resource; undeclared settings are omitted |

Paths derived from a property name use the name the property is stored under: `[JsonPropertyName]` when present, otherwise the naming policy (camel case unless one is passed). At runtime the container is created with the instance's configured `NamingPolicy`; pass the same policy here when it is not camel case.

## Querying

A LINQ query names each property as it is stored: `[JsonPropertyName]` when present, otherwise the instance's `NamingPolicy`. Write predicates against the C# properties; `x.Etag` is translated to `_etag` and `x.ModifiedOnRaw` to `_ts`.

A property that is never stored (`[JsonIgnore]`) cannot be queried, and a query that refers to one throws `InvalidOperationException`. `ModifiedOn` is such a property: it is computed from `_ts`. Filter on `ModifiedOnRaw`, which is Unix time in seconds:

```csharp
var since = DateTimeOffset.UtcNow.AddDays(-7).ToUnixTimeSeconds();
var recent = await repository.QueryAsync(x => x.ModifiedOnRaw > since);
```

`CreatedOn` is stored and can be queried directly. A path or query written by hand (`SetByPath`, an explicit attribute path) uses the stored names.

## Soft Delete

Entities that implement `IDeletableEntity` participate in soft-delete semantics. The `softDelete` parameter on `DeleteAsync` defaults to `true` — destructive hard-delete requires explicit opt-in:

```csharp
// Soft delete (default) — sets DeletedBy / DeletedOn / IsDeleted, preserves the row
await repository.DeleteAsync(entity, ct);

// Hard delete — removes the row from Cosmos
await repository.DeleteAsync(entity, ct, softDelete: false);

// Restore a soft-deleted entity
var (restored, entity) = await repository.RestoreAsync(id, ct);
```

Soft-deleted entities are filtered out by default on reads. Pass `includeDeleted: true` to include them. Hard-delete and soft-delete on entities that don't implement `IDeletableEntity` will throw — the safer default forces a deliberate choice.

## Protected Resources (Object-Level ACL)

For entities that carry embedded ACLs, inject `IProtectedRepository<T>` instead of `IRepository<T>`. The protected repository composes `IResourceAccessEvaluator` and runs the ACL check before every operation, walking the resource hierarchy and applying root defaults as needed.

> **Requires an authorized invocation.** The evaluator reads the caller from the authorization
> context that the operation-authorization pipeline populates before the handler runs. Calling any
> `IProtectedRepository<T>` member outside that flow — a background service, queue consumer,
> startup initializer, or hosted job — throws `InvalidOperationException` rather than evaluating
> against a missing caller.

> **Create authorizes the declared parent.** `CreateAsync(entity, parentResourceId, permission, …)`
> requires `parentResourceId` to equal the entity's own `ParentResourceId` — the parent the
> permission is checked against must be the parent the entity is persisted under (and whose ACL it
> inherits). A mismatch throws `ArgumentException` before any check or write.

> **Move cascades are not atomic.** `MoveAsync` patches each descendant's ancestor chain
> individually; a fault or cancellation mid-cascade leaves the tree partially updated. Re-running
> `MoveAsync` with the same target heals it — the cascade recomputes every descendant's chain from
> current state.

### Defining a protected entity

```csharp
[Container("documents")]
[PartitionKeyPath("/folderId")]
public sealed record DocumentEntity : Entity, IProtectedResource, IDeletableEntity {

    public required string FolderId { get; init; }

    // IProtectedResource — embedded ACL
    public string ResourceId => Id;
    public string? ParentResourceId => FolderId;
    public IReadOnlyList<string> AncestorResourceIds { get; init; } = [];
    public IReadOnlyList<AccessEntry> AccessList { get; init; } = [];
    public bool InheritPermissions { get; init; } = true;

    // IDeletableEntity — soft-delete fields
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedOn { get; set; }
    public string? DeletedBy { get; set; }
    public string? DeletedInTimeZone { get; set; }
}
```

### Consuming from a handler

`IProtectedRepository<T>` does **not** extend `IRepository<T>` — by design. The type system enforces that callers explicitly opt into ACL-bypass via `UseInnerRepositoryAsync` (audited; logged at Info level with caller file/line) rather than accidentally calling an unprotected method.

```csharp
public sealed class GetDocumentHandler(
    IProtectedRepository<DocumentEntity> repository
) : IOperationHandler<GetDocument, Document> {

    public async Task<Result<Document>> HandleAsync(GetDocument request, CancellationToken ct) {
        try {
            var entity = await repository.GetAsync(
                request.DocumentId,
                FolderPermissions.Document.Browse,
                ct);
            return entity.Map();
        } catch (NotFoundException) {
            return Result.NotFound<Document>(request.DocumentId);
        } catch (ForbiddenAccessException ex) {
            return ex; // implicit Exception → Result<Document>.Failure
        }
    }
}
```

For HTTP-only handlers, the `try/catch` blocks can be omitted entirely — the Cirreum default endpoint filter converts the propagating exceptions into Result-shaped HTTP responses. Add the catches when the handler may be composed into non-HTTP flows (sagas, queue consumers, scheduled jobs).

### Inner-repository escape hatch

When a handler genuinely needs the unprotected repository surface (system maintenance, projections, cross-cutting reads), use the audited escape hatch:

```csharp
await repository.UseInnerRepositoryAsync(async (inner, token) => {
    await inner.UpdatePartialAsync(documentId, ops => ops.Set(d => d.Indexed, true), cancellationToken: token);
}, ct);
```

Every call is logged at Info level with the entity type, caller member, file, and line — making ACL-bypass entry points trivially auditable.

## In-Memory Testing

For unit testing, use the built-in in-memory repository:

It serializes with System.Text.Json, checks ETags, applies every patch operation and throws the same
`NotFoundException`, `AlreadyExistsException` and `ConcurrencyException` as the Cosmos repository.

> **Limitation:** the in-memory repository does not support raw-SQL queries
> (`QueryAsync(string, …)` throws `NotImplementedException`), so `MoveAsync`'s descendant
> cascade cannot be exercised in-memory.

```csharp
// Register in-memory repository for testing
services.AddInMemoryCosmosRepository("test");

// Inject in tests
public class UserServiceTests
{
    private readonly IRepository<User> _repository;

    public UserServiceTests([FromKeyedServices("test")] IRepository<User> repository)
    {
        _repository = repository;
    }
}
```

## Contribution Guidelines

1. **Be conservative with new abstractions**  
   The API surface must remain stable and meaningful.

2. **Limit dependency expansion**  
   Only add foundational, version-stable dependencies.

3. **Favor additive, non-breaking changes**  
   Breaking changes ripple through the entire ecosystem.

4. **Include thorough unit tests**  
   All primitives and patterns should be independently testable.

5. **Document architectural decisions**  
   Context and reasoning should be clear for future maintainers.

6. **Follow .NET conventions**  
   Use established patterns from Microsoft.Extensions.* libraries.

## Versioning

Cirreum.Persistence.Azure follows [Semantic Versioning](https://semver.org/):

- **Major** - Breaking API changes
- **Minor** - New features, backward compatible
- **Patch** - Bug fixes, backward compatible

## License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.

---

**Cirreum Foundation Framework**  
*Layered simplicity for modern .NET*