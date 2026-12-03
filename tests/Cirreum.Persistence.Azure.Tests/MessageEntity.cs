namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;

// A shared container declared once, on a base record.
[Container("messages")]
[PartitionKeyPath("/partition")]
[DefaultTimeToLive(days: 730)]
public abstract record MessageEntity : Entity {
}
