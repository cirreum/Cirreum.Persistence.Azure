namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;

// Declares an excluded path and no [IndexingPolicy].
[Container("excluded-only")]
[ExcludedPath("/body/*")]
public sealed record ExcludedOnlyEntity : Entity {
	public string? Body { get; set; }
}