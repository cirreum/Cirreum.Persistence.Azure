namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence.Internal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

public class CosmosSerializerTimeToLiveTests {

	// The options CosmosRegistrationExtensions builds for the Cosmos client.
	private static readonly CosmosSystemTextJsonSerializer Serializer = new(new JsonSerializerOptions {
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase
	});

	private static JsonElement Write<T>(T entity) {
		using var stream = Serializer.ToStream(entity);
		return JsonDocument.Parse(stream).RootElement.Clone();
	}

	[Fact]
	public void TimeToLive_is_written_as_ttl_seconds() {

		var json = Write(new AuditEntity { TimeToLive = TimeSpan.FromDays(30) });

		json.GetProperty("ttl").GetInt32().Should().Be(30 * 86400);
	}

	[Fact]
	public void TimeToLive_is_omitted_when_not_set() {

		var json = Write(new AuditEntity());

		json.TryGetProperty("ttl", out _).Should().BeFalse();
	}

	[Fact]
	public void TimeToLive_is_omitted_after_being_cleared() {

		var entity = new AuditEntity { TimeToLive = TimeSpan.FromDays(30) };
		entity.TimeToLive = null;

		Write(entity).TryGetProperty("ttl", out _).Should().BeFalse();
	}

	[Fact]
	public void TimeToLive_round_trips_through_the_serializer() {

		var entity = new SmsMessageEntity { PhoneNumber = "555-0100", TimeToLive = TimeSpan.FromHours(6) };

		var read = Serializer.FromStream<SmsMessageEntity>(Serializer.ToStream(entity));

		read.TimeToLive.Should().Be(TimeSpan.FromHours(6));
		read.PhoneNumber.Should().Be("555-0100");
	}

	[Fact]
	public void TimeToLive_is_read_from_a_stored_document() {

		var stream = new MemoryStream(Encoding.UTF8.GetBytes("""{"id":"a","ttl":90}"""));

		Serializer.FromStream<AuditEntity>(stream).TimeToLive.Should().Be(TimeSpan.FromSeconds(90));
	}

}
