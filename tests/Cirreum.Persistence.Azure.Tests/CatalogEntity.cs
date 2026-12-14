namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;
using System.Text.Json.Serialization;

// Declares every container setting: unique keys (one explicit path, two derived), an indexing
// policy with included, excluded, composite and spatial paths, and a time-to-live default.
[Container("catalog")]
[PartitionKeyPath("/tenantId")]
[DefaultTimeToLive(hours: 1)]
[IndexingPolicy(IndexingMode.Consistent)]
[ExcludedPath("/*")]
public sealed record CatalogEntity : Entity {

	public string? TenantId { get; set; }

	[UniqueKey("sku", "/sku")]
	[IncludedPath]
	public string? Sku { get; set; }

	[UniqueKey("contact", null!)]
	public string? ContactEmail { get; set; }

	[UniqueKey("contact", null!)]
	[JsonPropertyName("region_code")]
	public string? Region { get; set; }

	[CompositeIndex("byCategory", CompositePathSortOrder.Ascending, 0)]
	public string? Category { get; set; }

	[CompositeIndex("byCategory", CompositePathSortOrder.Descending, 1)]
	public decimal Price { get; set; }

	[SpatialIndex(SpatialType.Point)]
	public object? Location { get; set; }

}
