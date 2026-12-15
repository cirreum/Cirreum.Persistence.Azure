namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;

// Turns indexing off.
[Container("not-indexed")]
[IndexingPolicy(IndexingMode.None, Automatic = false)]
public sealed record NotIndexedEntity : Entity {
	public string? Name { get; set; }
}