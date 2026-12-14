namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;

// One property of each kind a query predicate commonly compares against.
public sealed record QueryProbeEntity : SoftDeleteEntity {
	public string? Name { get; set; }
	public QueryProbeStatus Status { get; set; }
	public Guid CorrelationId { get; set; }
	public DateTime SentAt { get; set; }
	public DateTimeOffset? SeenOn { get; set; }
	public decimal Amount { get; set; }
	public TimeSpan Elapsed { get; set; }
	public List<string> Tags { get; set; } = [];
}
