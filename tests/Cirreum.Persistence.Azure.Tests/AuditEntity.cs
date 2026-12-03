namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;

// Implements ITimeToLiveEntity through Entity and declares no default.
[Container("audit")]
public sealed record AuditEntity : Entity {
}
