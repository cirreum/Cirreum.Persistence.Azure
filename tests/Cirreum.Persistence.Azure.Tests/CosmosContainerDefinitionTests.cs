namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;
using Cirreum.Persistence.Internal.Resolvers;
using System.Text.Json.Nodes;

public class CosmosContainerDefinitionTests {

	[Fact]
	public void An_entity_with_no_attributes_declares_only_the_defaults() {

		var definition = CosmosContainerDefinition.Get<PlainEntity>();

		definition.ContainerId.Should().Be(nameof(PlainEntity));
		definition.PartitionKeyPath.Should().Be("/id");
		definition.PartitionKeyVersion.Should().Be(2);
		definition.UniqueKeys.Should().BeEmpty();
		definition.IndexingPolicy.Should().BeNull();
		definition.TimeToLive.Should().Be(CosmosTimeToLive.Off);
		definition.EntityTypes.Should().Equal(typeof(PlainEntity));
	}

	[Fact]
	public void Time_to_live_has_three_states() {

		CosmosContainerDefinition.Get<PlainEntity>().TimeToLive.Mode
			.Should().Be(CosmosTimeToLiveMode.Off);

		var enabled = CosmosContainerDefinition.Get<AuditEntity>().TimeToLive;
		enabled.Mode.Should().Be(CosmosTimeToLiveMode.Enabled);
		enabled.DefaultSeconds.Should().BeNull();

		var withDefault = CosmosContainerDefinition.Get<SessionEntity>().TimeToLive;
		withDefault.Mode.Should().Be(CosmosTimeToLiveMode.EnabledWithDefault);
		withDefault.DefaultSeconds.Should().Be(12 * 3600);
	}

	[Fact]
	public void A_time_to_live_default_must_be_at_least_one_second() {

		var act = () => CosmosTimeToLive.EnabledWithDefault(0);

		act.Should().Throw<ArgumentOutOfRangeException>();
	}

	[Fact]
	public void Every_declared_setting_is_reported_as_structured_data() {

		var definition = CosmosContainerDefinition.Get<CatalogEntity>();

		definition.ContainerId.Should().Be("catalog");
		definition.PartitionKeyPath.Should().Be("/tenantId");
		definition.TimeToLive.Should().Be(CosmosTimeToLive.EnabledWithDefault(3600));

		definition.UniqueKeys.Should().HaveCount(2);
		definition.UniqueKeys.Should().ContainSingle(key => key.SequenceEqual(new[] { "/sku" }));
		definition.UniqueKeys.Should().ContainSingle(key =>
			key.SequenceEqual(new[] { "/contactEmail", "/region_code" }));

		var policy = definition.IndexingPolicy!;
		policy.Mode.Should().Be(IndexingMode.Consistent);
		policy.Automatic.Should().BeTrue();
		policy.IncludedPaths.Should().Equal("/sku/?");
		policy.ExcludedPaths.Should().Equal("/*");
		policy.CompositeIndexes.Should().ContainSingle()
			.Which.Should().Equal(
				new CosmosCompositePath("/category", CompositePathSortOrder.Ascending),
				new CosmosCompositePath("/price", CompositePathSortOrder.Descending));
		policy.SpatialIndexes.Should().ContainSingle();
		policy.SpatialIndexes[0].Path.Should().Be("/location/*");
		policy.SpatialIndexes[0].Types.Should().Equal(SpatialType.Point);
	}

	[Fact]
	public void A_unique_key_with_no_path_uses_the_stored_property_name() {

		var policy = UniqueKeyPolicyResolver.GetUniqueKeyPolicy<CatalogEntity>()!;

		policy.UniqueKeys.SelectMany(key => key.Paths)
			.Should().BeEquivalentTo("/sku", "/contactEmail", "/region_code");
	}

	[Fact]
	public void A_type_that_is_not_an_entity_is_rejected() {

		var act = () => CosmosContainerDefinition.Get(typeof(string));

		act.Should().Throw<InvalidOperationException>();
	}

	[Fact]
	public void Containers_are_created_from_the_definition() {

		// The properties the container factory creates a container with, and the properties
		// built from the public definition, are the same value.
		var created = ContainerPropertiesResolver.GetContainerProperties<CatalogEntity>();
		var declared = CosmosContainerDefinition.Get<CatalogEntity>().ToContainerProperties();

		Internal.ContainerDefinition.From(created)
			.Should().Be(Internal.ContainerDefinition.From(declared));

		created.PartitionKeyDefinitionVersion.Should().Be(Microsoft.Azure.Cosmos.PartitionKeyDefinitionVersion.V2);
		created.DefaultTimeToLive.Should().Be(3600);
		created.UniqueKeyPolicy.UniqueKeys.Should().HaveCount(2);
		created.IndexingPolicy.ExcludedPaths.Select(p => p.Path).Should().Equal("/*");
		created.IndexingPolicy.CompositeIndexes.Should().ContainSingle()
			.Which.Select(p => (p.Path, p.Order)).Should().Equal(
				("/category", Microsoft.Azure.Cosmos.CompositePathSortOrder.Ascending),
				("/price", Microsoft.Azure.Cosmos.CompositePathSortOrder.Descending));
		created.IndexingPolicy.SpatialIndexes.Should().ContainSingle()
			.Which.SpatialTypes.Should().Equal(Microsoft.Azure.Cosmos.SpatialType.Point);
	}

	[Fact]
	public void The_per_container_view_groups_entities_that_share_a_container() {

		var definitions = CosmosContainerDefinition.GetAll(
			typeof(SmsMessageEntity), typeof(EmailMessageEntity), typeof(CatalogEntity), typeof(SmsMessageEntity));

		definitions.Select(d => d.ContainerId).Should().Equal("catalog", "messages");
		definitions[1].EntityTypes.Should().Equal(typeof(SmsMessageEntity), typeof(EmailMessageEntity));
		definitions[1].TimeToLive.Should().Be(CosmosTimeToLive.EnabledWithDefault(730 * 86400));
	}

	[Fact]
	public void Unrelated_entities_that_repeat_the_same_attributes_share_a_container() {

		var definitions = CosmosContainerDefinition.GetAll(typeof(InvoiceEntity), typeof(ReceiptEntity));

		var billing = definitions.Should().ContainSingle().Subject;
		billing.ContainerId.Should().Be("billing");
		billing.EntityTypes.Should().Equal(typeof(InvoiceEntity), typeof(ReceiptEntity));

		var registry = new Internal.ContainerDefinitionRegistry();
		registry.EnsureAgreement("default", typeof(InvoiceEntity),
			Internal.ContainerDefinition.From(ContainerPropertiesResolver.GetContainerProperties<InvoiceEntity>()));
		var act = () => registry.EnsureAgreement("default", typeof(ReceiptEntity),
			Internal.ContainerDefinition.From(ContainerPropertiesResolver.GetContainerProperties<ReceiptEntity>()));
		act.Should().NotThrow();
	}

	[Fact]
	public void The_per_container_view_rejects_entities_that_disagree() {

		var act = () => CosmosContainerDefinition.GetAll(typeof(AuditEntity), typeof(AuditDetailEntity));

		act.Should().Throw<InvalidOperationException>()
			.Which.Message.Should()
			.Contain(typeof(AuditEntity).FullName).And
			.Contain(typeof(AuditDetailEntity).FullName).And
			.Contain("'audit'").And
			.Contain("partition key path").And
			.Contain("indexing policy").And
			.NotContain("service key");
	}

	[Fact]
	public void The_per_container_view_reads_concrete_entity_types_from_an_assembly() {

		// This assembly declares entities that disagree about the "audit" container, so the
		// assembly view reports the same conflict the runtime would.
		var act = () => CosmosContainerDefinition.GetAll(typeof(AuditEntity).Assembly);

		act.Should().Throw<InvalidOperationException>()
			.Which.Message.Should().Contain("'audit'");
	}

	[Fact]
	public void The_per_container_view_skips_abstract_entity_types() {

		var definitions = CosmosContainerDefinition.GetAll(typeof(Entity).Assembly);

		definitions.SelectMany(d => d.EntityTypes).Should().NotContain(type => type.IsAbstract);
	}

	[Fact]
	public void The_resource_manager_shape_omits_what_is_not_declared() {

		var resource = CosmosContainerDefinition.Get<PlainEntity>().ToArmResource();

		resource.ToJsonString().Should().Be(
			"""{"id":"PlainEntity","partitionKey":{"paths":["/id"],"kind":"Hash","version":2}}""");
	}

	[Fact]
	public void The_resource_manager_shape_writes_time_to_live_on_with_no_default_as_minus_one() {

		var resource = CosmosContainerDefinition.Get<AuditEntity>().ToArmResource();

		resource["defaultTtl"]!.GetValue<int>().Should().Be(-1);
	}

	[Fact]
	public void The_resource_manager_shape_uses_resource_manager_names() {

		var resource = CosmosContainerDefinition.Get<CatalogEntity>().ToArmResource();

		var expected = JsonNode.Parse(
			"""
			{
			  "id": "catalog",
			  "partitionKey": { "paths": ["/tenantId"], "kind": "Hash", "version": 2 },
			  "indexingPolicy": {
			    "indexingMode": "consistent",
			    "automatic": true,
			    "includedPaths": [ { "path": "/sku/?" } ],
			    "excludedPaths": [ { "path": "/*" } ],
			    "compositeIndexes": [
			      [
			        { "path": "/category", "order": "ascending" },
			        { "path": "/price", "order": "descending" }
			      ]
			    ],
			    "spatialIndexes": [ { "path": "/location/*", "types": ["Point"] } ]
			  },
			  "defaultTtl": 3600
			}
			""")!.AsObject();

		// Unique key order follows declaration order, which reflection does not guarantee.
		var uniqueKeys = resource["uniqueKeyPolicy"]!["uniqueKeys"]!.AsArray()
			.Select(key => string.Join(",", key!["paths"]!.AsArray().Select(p => p!.GetValue<string>())));
		uniqueKeys.Should().BeEquivalentTo("/sku", "/contactEmail,/region_code");

		resource.Remove("uniqueKeyPolicy");
		JsonNode.DeepEquals(resource, expected).Should().BeTrue(resource.ToJsonString());
	}

}
