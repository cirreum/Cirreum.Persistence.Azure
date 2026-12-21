namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;

// Its partition key differs from its id, so the stored id carries the partition key.
public sealed record RoutedEntity : BaseEntity {

	protected override string GetPartitionKeyValue() => "pk-1";

}
