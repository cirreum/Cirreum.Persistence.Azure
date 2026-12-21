namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;

// Email is unique on its own and within a tenant.
public sealed record TwoKeyEntity : BaseEntity {

	[UniqueKey("per-tenant", null!)]
	[UniqueKey("global", null!)]
	public string Email { get; init; } = "";

	[UniqueKey("per-tenant", null!)]
	public string Tenant { get; init; } = "";

}
