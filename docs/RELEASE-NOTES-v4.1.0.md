# Cirreum.Persistence.Azure 4.1.0 — Container time-to-live

Entity time-to-live now reaches Cosmos DB, auto-created containers get the time-to-live
setting their entities declare, and entities that share a container must agree on its settings.

Additive, with one behavior change for entities that share a container (see below).

---

## Why this release exists

Two gaps meant `TimeToLive` on an entity did nothing:

- The value was never serialized, so no document carried `ttl`. That is fixed in
  Cirreum.Persistence.NoSql 1.1.0, which this release takes.
- Cosmos DB ignores `ttl` on a document unless time-to-live is enabled on the container, and
  auto-created containers were always created with it off.

---

## What's new

### Container time-to-live on auto-creation

Applies when `IsAutoResourceCreationEnabled` is `true` and the container does not exist yet.

| Entity | Container is created with |
|---|---|
| Has `[DefaultTimeToLive(...)]` (with or without `ITimeToLiveEntity`) | Time-to-live on, with that default |
| Implements `ITimeToLiveEntity`, no attribute | Time-to-live on, no default: only entities that set `TimeToLive` expire |
| Neither | Time-to-live off |

```csharp
[Container("messages")]
[DefaultTimeToLive(days: 730)]
public sealed record SmsMessage : Entity { }
```

`Entity` implements `ITimeToLiveEntity`, so containers created for `Entity`-derived types
now have time-to-live on with no default. Nothing expires in such a container unless an
entity sets `TimeToLive`.

### Existing containers are not modified

Changing, adding or removing `[DefaultTimeToLive]` has no effect on a container that already
exists; update it yourself. When the existing setting differs from the declared one, the
provider logs it on first use of the entity: a warning if the entity declares
`[DefaultTimeToLive]`, information otherwise.

Cosmos DB measures time-to-live from each document's last write. Enabling a default on an
existing container deletes every document last written longer ago than that default.

---

## What changed

### Entities that share a container must declare the same settings

A container has one partition key path, one unique key policy, one indexing policy and one
time-to-live setting, applied when it is created. Previously, when two entity types mapped to
the same container with different declarations, the container was created from whichever
entity was used first and the other declaration was silently ignored.

With `IsAutoResourceCreationEnabled`, the first operation on the second entity now throws
`InvalidOperationException` naming both entities and the settings that differ, and keeps
throwing until the declarations agree. The check is per service key.

Declare the container once, on a base record:

```csharp
[Container("messages")]
[PartitionKeyPath("/partition")]
[DefaultTimeToLive(days: 730)]
public abstract record MessageEntity : Entity { }

public sealed record SmsMessage : MessageEntity { }
public sealed record EmailMessage : MessageEntity { }
```

---

## Upgrading

- **Shared containers:** if two entities map to one container, check that their container
  attributes match before upgrading. An `Entity`-derived type and a type that does not
  implement `ITimeToLiveEntity` differ on time-to-live unless both carry the same
  `[DefaultTimeToLive]`.
- **Existing containers:** enable time-to-live on them yourself if you want `TimeToLive` or a
  default to take effect.
- **Auto-creation off:** nothing changes except that `ttl` is now written to documents.
