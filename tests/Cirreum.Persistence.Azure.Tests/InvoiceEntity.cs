namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;

// Shares the "billing" container with its sibling by repeating the same attributes, with no
// common base record.
[Container("billing")]
[PartitionKeyPath("/accountId")]
[DefaultTimeToLive(days: 90)]
[IndexingPolicy(IndexingMode.Consistent)]
[ExcludedPath("/notes/*")]
public sealed record InvoiceEntity : Entity {
	public string? AccountId { get; set; }
	public string? InvoiceNumber { get; set; }
}
