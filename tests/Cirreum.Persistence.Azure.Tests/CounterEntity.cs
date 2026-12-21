namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;

// An ETag entity with fields to patch.
public sealed record CounterEntity : Entity {

	public int Count { get; set; }

	public string? Note { get; set; }

}
