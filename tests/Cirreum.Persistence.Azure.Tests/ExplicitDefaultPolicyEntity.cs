namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;

// Declares [IndexingPolicy] and nothing else.
[Container("explicit-default")]
[IndexingPolicy(IndexingMode.Consistent)]
public sealed record ExplicitDefaultPolicyEntity : Entity {
	public string? Name { get; set; }
}