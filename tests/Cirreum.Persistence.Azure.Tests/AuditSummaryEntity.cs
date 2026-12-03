namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;

// Shares the "audit" container but declares a default the other entity does not.
[Container("audit")]
[DefaultTimeToLive(days: 30)]
public sealed record AuditSummaryEntity : Entity {
}
