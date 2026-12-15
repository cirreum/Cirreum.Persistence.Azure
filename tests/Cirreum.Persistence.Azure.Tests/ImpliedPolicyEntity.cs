namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;

// Declares a composite index and no [IndexingPolicy].
[Container("implied")]
public sealed record ImpliedPolicyEntity : Entity {

	[CompositeIndex("byOwner", CompositePathSortOrder.Ascending, 0)]
	public string? OwnerId { get; set; }

	[CompositeIndex("byOwner", CompositePathSortOrder.Descending, 1)]
	public DateTimeOffset ClaimedOn { get; set; }

}