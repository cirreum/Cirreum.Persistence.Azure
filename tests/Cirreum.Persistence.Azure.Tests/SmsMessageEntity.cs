namespace Cirreum.Persistence.Azure.Tests;

public sealed record SmsMessageEntity : MessageEntity {
	public string? PhoneNumber { get; set; }
}
