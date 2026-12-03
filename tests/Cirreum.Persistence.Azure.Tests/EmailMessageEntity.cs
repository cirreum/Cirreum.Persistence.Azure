namespace Cirreum.Persistence.Azure.Tests;

public sealed record EmailMessageEntity : MessageEntity {
	public string? Address { get; set; }
}
