namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence.Internal;
using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Cosmos.Linq;
using System.Linq.Expressions;
using System.Text.Json;
using System.Text.Json.Serialization;

// A property has one stored name, decided by the serializer. Queries, patch paths and
// container paths must all use it.
public class StoredPropertyNameTests {

	// Builds the client the way CosmosRegistrationExtensions does. Nothing here opens a
	// connection: translating a LINQ query to text is local.
	private static Container CreateContainer(JsonNamingPolicy namingPolicy) {

		var serializer = new CosmosSystemTextJsonSerializer(new JsonSerializerOptions {
			DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
			PropertyNamingPolicy = namingPolicy
		});

		var client = new CosmosClient(
			$"AccountEndpoint=https://localhost:8081/;AccountKey={Convert.ToBase64String(new byte[32])};",
			new CosmosClientOptions { Serializer = serializer });

		return client.GetContainer("db", "container");

	}

	// The query shape DefaultRepository uses.
	private static string Translate<TEntity>(Container container, Expression<Func<TEntity, bool>> predicate) =>
		container
			.GetItemLinqQueryable<TEntity>()
			.Where(predicate)
			.ToQueryDefinition()
			.QueryText;

	private static string Serialize<TEntity>(Container container, TEntity entity) {
		using var stream = container.Database.Client.ClientOptions.Serializer.ToStream(entity);
		using var reader = new StreamReader(stream);
		return reader.ReadToEnd();
	}

	[Fact]
	public void A_query_names_a_property_as_it_is_stored() {

		var container = CreateContainer(JsonNamingPolicy.CamelCase);

		Serialize(container, new SmsMessageEntity { PhoneNumber = "1" }).Should().Contain("\"phoneNumber\"");
		Translate<SmsMessageEntity>(container, x => x.PhoneNumber == "1").Should().Contain("[\"phoneNumber\"]");
	}

	[Fact]
	public void A_query_honours_JsonPropertyName() {

		var container = CreateContainer(JsonNamingPolicy.CamelCase);

		Serialize(container, new CatalogEntity { Region = "eu" }).Should().Contain("\"region_code\"");
		Translate<CatalogEntity>(container, x => x.Region == "eu").Should().Contain("[\"region_code\"]");
	}

	[Fact]
	public void A_query_on_the_etag_and_timestamp_uses_the_system_property_names() {

		var container = CreateContainer(JsonNamingPolicy.CamelCase);

		Translate<QueryProbeEntity>(container, x => x.Etag == "e").Should().Contain("[\"_etag\"]");
		Translate<QueryProbeEntity>(container, x => x.ModifiedOnRaw > 5).Should().Contain("[\"_ts\"]");
	}

	[Fact]
	public void A_query_follows_a_snake_case_policy() {

		var container = CreateContainer(JsonNamingPolicy.SnakeCaseLower);

		Serialize(container, new SmsMessageEntity { PhoneNumber = "1" }).Should().Contain("\"phone_number\"");
		Translate<SmsMessageEntity>(container, x => x.PhoneNumber == "1").Should().Contain("[\"phone_number\"]");
	}

	[Fact]
	public void Query_constants_are_written_as_before() {

		// The text of each query as translated before the serializer named LINQ members.
		// Only member names were meant to change; these pin the constants.
		var container = CreateContainer(JsonNamingPolicy.CamelCase);

		var guid = Guid.Parse("11111111-2222-3333-4444-555555555555");
		var utc = new DateTime(2026, 12, 14, 10, 30, 15, 123, DateTimeKind.Utc).AddTicks(4567);
		var offset = new DateTimeOffset(2026, 12, 14, 10, 30, 15, 123, TimeSpan.FromHours(-5)).AddTicks(4567);
		var statuses = new[] { QueryProbeStatus.Draft, QueryProbeStatus.Sent };
		var elapsed = TimeSpan.FromMinutes(90);

		Translate<QueryProbeEntity>(container, x => x.Status == QueryProbeStatus.Sent)
			.Should().Be("""SELECT VALUE root FROM root WHERE (root["status"] = 1)""");
		Translate<QueryProbeEntity>(container, x => statuses.Contains(x.Status))
			.Should().Be("""SELECT VALUE root FROM root WHERE (root["status"] IN (0, 1))""");
		Translate<QueryProbeEntity>(container, x => x.CorrelationId == guid)
			.Should().Be("""SELECT VALUE root FROM root WHERE (root["correlationId"] = "11111111-2222-3333-4444-555555555555")""");
		Translate<QueryProbeEntity>(container, x => x.SentAt > utc)
			.Should().Be("""SELECT VALUE root FROM root WHERE (root["sentAt"] > "2026-12-14T10:30:15.1234567Z")""");
		Translate<QueryProbeEntity>(container, x => x.SeenOn > offset)
			.Should().Be("""SELECT VALUE root FROM root WHERE (root["seenOn"] > "2026-12-14T10:30:15.1234567-05:00")""");
		Translate<QueryProbeEntity>(container, x => x.Amount > 12.50m)
			.Should().Be("""SELECT VALUE root FROM root WHERE (root["amount"] > 12.5)""");
		Translate<QueryProbeEntity>(container, x => x.Elapsed == elapsed)
			.Should().Be("""SELECT VALUE root FROM root WHERE (root["elapsed"] = "01:30:00")""");
		Translate<QueryProbeEntity>(container, x => x.Tags.Contains("a") && !x.IsDeleted)
			.Should().Be("""SELECT VALUE root FROM root WHERE (ARRAY_CONTAINS(root["tags"], "a") AND (NOT root["isDeleted"]))""");
	}

	[Fact]
	public void A_query_on_a_property_that_is_never_stored_is_rejected() {

		var container = CreateContainer(JsonNamingPolicy.CamelCase);
		var since = DateTimeOffset.UtcNow;

		var modifiedOn = () => Translate<QueryProbeEntity>(container, x => x.ModifiedOn > since);
		modifiedOn.Should().Throw<InvalidOperationException>()
			.Which.Message.Should()
			.Contain("ModifiedOn").And
			.Contain("not stored").And
			.Contain("ModifiedOnRaw");

		var timeToLive = () => Translate<QueryProbeEntity>(container, x => x.TimeToLive != null);
		timeToLive.Should().Throw<InvalidOperationException>()
			.Which.Message.Should().Contain("TimeToLive").And.NotContain("ModifiedOnRaw");
	}

	[Fact]
	public void A_query_on_stored_audit_properties_is_accepted() {

		var container = CreateContainer(JsonNamingPolicy.CamelCase);
		var since = DateTimeOffset.UtcNow;

		Translate<QueryProbeEntity>(container, x => x.CreatedOn > since && x.ModifiedOnRaw > 5 && !x.IsDeleted)
			.Should().Contain("[\"createdOn\"]").And.Contain("[\"_ts\"]");
	}

	[Fact]
	public void A_patch_path_follows_the_same_rules() {

		var camel = new PatchOperationBuilder<CatalogEntity>(JsonNamingPolicy.CamelCase);
		camel.Set(x => x.ContactEmail, "a").Set(x => x.Region, "eu");
		camel.PatchOperations.Select(p => p.Path).Should().Equal("/contactEmail", "/region_code");

		var snake = new PatchOperationBuilder<CatalogEntity>(JsonNamingPolicy.SnakeCaseLower);
		snake.Set(x => x.ContactEmail, "a").Set(x => x.Region, "eu");
		snake.PatchOperations.Select(p => p.Path).Should().Equal("/contact_email", "/region_code");
	}

	[Fact]
	public void Derived_container_paths_follow_the_naming_policy() {

		var definition = CosmosContainerDefinition.Get<CatalogEntity>(JsonNamingPolicy.SnakeCaseLower);

		// Derived paths follow the policy; [JsonPropertyName] and explicit paths do not change.
		definition.UniqueKeys.Should().ContainSingle(key =>
			key.SequenceEqual(new[] { "/contact_email", "/region_code" }));
		definition.UniqueKeys.Should().ContainSingle(key => key.SequenceEqual(new[] { "/sku" }));
		definition.IndexingPolicy!.IncludedPaths.Should().Equal("/sku/?");
		definition.IndexingPolicy.CompositeIndexes.Should().ContainSingle()
			.Which.Select(p => p.Path).Should().Equal("/category", "/price");
		definition.IndexingPolicy.SpatialIndexes[0].Path.Should().Be("/location/*");
		definition.PartitionKeyPath.Should().Be("/tenantId");
	}

	[Fact]
	public void A_derived_container_path_matches_the_stored_name_under_any_policy() {

		foreach (var policy in new[] { JsonNamingPolicy.CamelCase, JsonNamingPolicy.SnakeCaseLower, JsonNamingPolicy.KebabCaseLower }) {

			var container = CreateContainer(policy);
			var stored = Serialize(container, new CatalogEntity { ContactEmail = "a", Region = "eu" });

			foreach (var path in CosmosContainerDefinition.Get<CatalogEntity>(policy).UniqueKeys.SelectMany(key => key)) {
				if (path == "/sku") {
					continue; // explicit path; the property is null and not written
				}
				stored.Should().Contain($"\"{path.TrimStart('/')}\"");
			}

		}
	}

	[Fact]
	public void The_per_container_view_accepts_a_naming_policy() {

		var definitions = CosmosContainerDefinition.GetAll(JsonNamingPolicy.SnakeCaseLower, typeof(CatalogEntity));

		definitions.Should().ContainSingle()
			.Which.UniqueKeys.SelectMany(key => key).Should().Contain("/contact_email");
	}

}
