namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;

// Not an ITimeToLiveEntity, and declares a container default.
[DefaultTimeToLive(hours: 12)]
public sealed record SessionEntity : BaseEntity {
}
