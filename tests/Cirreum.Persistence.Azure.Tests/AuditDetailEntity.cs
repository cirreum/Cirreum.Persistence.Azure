namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;

// Shares the "audit" container but declares a different partition key and an indexing policy.
[Container("audit")]
[PartitionKeyPath("/tenantId")]
[IndexingPolicy(IndexingMode.Consistent)]
[ExcludedPath("/payload/*")]
public sealed record AuditDetailEntity : Entity {
	public string? TenantId { get; set; }
}
