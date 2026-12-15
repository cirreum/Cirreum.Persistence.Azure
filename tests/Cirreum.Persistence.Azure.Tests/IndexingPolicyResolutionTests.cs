namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;
using Cirreum.Persistence.Internal.Resolvers;
using System.Text.Json.Nodes;

public class IndexingPolicyResolutionTests {

	[Fact]
	public void Index_attributes_without_an_indexing_policy_attribute_declare_a_policy() {

		var policy = CosmosContainerDefinition.Get<ImpliedPolicyEntity>().IndexingPolicy;

		policy.Should().NotBeNull();
		policy!.Mode.Should().Be(IndexingMode.Consistent);
		policy.Automatic.Should().BeTrue();
		policy.IncludedPaths.Should().Equal("/*");
		policy.ExcludedPaths.Should().BeEmpty();
		policy.CompositeIndexes.Should().ContainSingle()
			.Which.Should().Equal(
				new CosmosCompositePath("/ownerId", CompositePathSortOrder.Ascending),
				new CosmosCompositePath("/claimedOn", CompositePathSortOrder.Descending));
	}

	[Fact]
	public void An_excluded_path_without_an_indexing_policy_attribute_declares_a_policy() {

		var policy = CosmosContainerDefinition.Get<ExcludedOnlyEntity>().IndexingPolicy;

		policy.Should().NotBeNull();
		policy!.IncludedPaths.Should().Equal("/*");
		policy.ExcludedPaths.Should().Equal("/body/*");
	}

	[Fact]
	public void The_implied_policy_reaches_the_container_the_factory_creates() {

		var created = ContainerPropertiesResolver.GetContainerProperties<ImpliedPolicyEntity>();

		created.IndexingPolicy.IncludedPaths.Select(p => p.Path).Should().Equal("/*");
		created.IndexingPolicy.CompositeIndexes.Should().ContainSingle()
			.Which.Select(p => p.Path).Should().Equal("/ownerId", "/claimedOn");
	}

	[Fact]
	public void The_implied_policy_reaches_the_resource_manager_shape() {

		var resource = CosmosContainerDefinition.Get<ImpliedPolicyEntity>().ToArmResource();

		var expected = JsonNode.Parse(
			"""
			{
			  "indexingMode": "consistent",
			  "automatic": true,
			  "includedPaths": [ { "path": "/*" } ],
			  "compositeIndexes": [
			    [
			      { "path": "/ownerId", "order": "ascending" },
			      { "path": "/claimedOn", "order": "descending" }
			    ]
			  ]
			}
			""");

		JsonNode.DeepEquals(resource["indexingPolicy"], expected).Should().BeTrue(resource.ToJsonString());
	}

	[Fact]
	public void A_policy_that_does_not_state_the_root_path_includes_it() {

		// [IndexingPolicy] with one excluded path and no included path.
		var policy = CosmosContainerDefinition.Get<InvoiceEntity>().IndexingPolicy!;

		policy.IncludedPaths.Should().Equal("/*");
		policy.ExcludedPaths.Should().Equal("/notes/*");
	}

	[Fact]
	public void A_policy_that_excludes_the_root_path_does_not_also_include_it() {

		var policy = CosmosContainerDefinition.Get<CatalogEntity>().IndexingPolicy!;

		policy.IncludedPaths.Should().Equal("/sku/?");
		policy.ExcludedPaths.Should().Equal("/*");
	}

	[Fact]
	public void A_policy_that_indexes_nothing_gains_no_root_path() {

		var policy = CosmosContainerDefinition.Get<NotIndexedEntity>().IndexingPolicy!;

		policy.Mode.Should().Be(IndexingMode.None);
		policy.IncludedPaths.Should().BeEmpty();
	}

	[Fact]
	public void An_entity_with_no_index_attributes_still_declares_no_policy() {

		CosmosContainerDefinition.Get<PlainEntity>().IndexingPolicy.Should().BeNull();
	}

	[Fact]
	public void An_explicit_default_policy_agrees_with_an_entity_that_declares_none() {

		var declared = Settings<ExplicitDefaultPolicyEntity>();
		var undeclared = Settings<PlainEntity>();

		declared.DifferencesFrom(undeclared).Should().NotContain(d => d.StartsWith("indexing policy"));
	}

	[Fact]
	public void An_implied_policy_disagrees_with_an_entity_that_declares_none() {

		var implied = Settings<ImpliedPolicyEntity>();
		var undeclared = Settings<PlainEntity>();

		implied.DifferencesFrom(undeclared).Should().ContainSingle(d => d.StartsWith("indexing policy"));
	}

	private static Internal.ContainerDefinition Settings<TEntity>() where TEntity : IEntity =>
		Internal.ContainerDefinition.From(ContainerPropertiesResolver.GetContainerProperties<TEntity>());

}