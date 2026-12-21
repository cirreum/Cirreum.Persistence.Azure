namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;
using Cirreum.Persistence.Internal;
using Cirreum.Persistence.Internal.Resolvers;
using Microsoft.Azure.Cosmos;
using System.Net;

public sealed class DefaultRepositoryTests {

	// --------------------------- ETag with OptimizeBandwidth ---------------------------

	[Fact]
	public async Task Create_returns_the_entity_with_the_new_etag() {
		var harness = new RepositoryHarness<AuditEntity>();
		var response = RepositoryHarness<AuditEntity>.Response("etag-1");
		harness.Container.CreateItemAsync(Arg.Any<AuditEntity>(), Arg.Any<PartitionKey?>(), Arg.Any<ItemRequestOptions>(), Arg.Any<CancellationToken>())
			.Returns(response);

		var created = await harness.CreateRepository().CreateAsync(new AuditEntity());

		created.Etag.Should().Be("etag-1");
	}

	[Fact]
	public async Task An_update_sends_the_etag_of_the_last_write_and_returns_the_next_one() {
		var harness = new RepositoryHarness<AuditEntity>();
		var createResponse = RepositoryHarness<AuditEntity>.Response("etag-1");
		var updateResponse = RepositoryHarness<AuditEntity>.Response("etag-2");
		harness.Container.CreateItemAsync(Arg.Any<AuditEntity>(), Arg.Any<PartitionKey?>(), Arg.Any<ItemRequestOptions>(), Arg.Any<CancellationToken>())
			.Returns(createResponse);
		harness.Container.UpsertItemAsync(Arg.Any<AuditEntity>(), Arg.Any<PartitionKey?>(), Arg.Any<ItemRequestOptions>(), Arg.Any<CancellationToken>())
			.Returns(updateResponse);
		var repository = harness.CreateRepository();

		var created = await repository.CreateAsync(new AuditEntity());
		var updated = await repository.UpdateAsync(created, ignoreEtag: false);

		await harness.Container.Received().UpsertItemAsync(
			Arg.Any<AuditEntity>(), Arg.Any<PartitionKey?>(),
			Arg.Is<ItemRequestOptions>(o => o.IfMatchEtag == "etag-1"), Arg.Any<CancellationToken>());
		updated.Etag.Should().Be("etag-2");
	}

	[Fact]
	public async Task A_hard_delete_returns_the_deleted_entity() {
		var harness = new RepositoryHarness<AuditEntity>();
		harness.Settings.OptimizeBandwidth = false;
		var response = Substitute.For<ItemResponse<AuditEntity>>();
		harness.Container.DeleteItemAsync<AuditEntity>(Arg.Any<string>(), Arg.Any<PartitionKey>(), Arg.Any<ItemRequestOptions>(), Arg.Any<CancellationToken>())
			.Returns(response);
		var entity = new AuditEntity();

		var deleted = await harness.CreateRepository().DeleteAsync(entity, softDelete: false);

		deleted.Should().BeSameAs(entity);
	}

	// --------------------------- Ids ---------------------------

	[Fact]
	public async Task A_create_tried_again_keeps_the_id_it_was_given() {
		var harness = new RepositoryHarness<RoutedEntity>();
		var response = RepositoryHarness<RoutedEntity>.Response("etag-1");
		harness.Container.CreateItemAsync(Arg.Any<RoutedEntity>(), Arg.Any<PartitionKey?>(), Arg.Any<ItemRequestOptions>(), Arg.Any<CancellationToken>())
			.Returns(
				_ => throw new CosmosException("busy", HttpStatusCode.ServiceUnavailable, 0, "", 0),
				_ => response);
		var repository = harness.CreateRepository();
		var entity = new RoutedEntity { Id = "item" };

		var first = () => repository.CreateAsync(entity).AsTask();
		await first.Should().ThrowAsync<CosmosException>();
		var idAfterTheFirstTry = entity.Id;
		await repository.CreateAsync(entity);

		entity.Id.Should().Be(idAfterTheFirstTry).And.StartWith("item").And.EndWith("pk-1");
	}

	// --------------------------- Patch limit ---------------------------

	[Fact]
	public async Task An_auditable_patch_takes_eight_operations_and_sends_ten() {
		var harness = new RepositoryHarness<AuditEntity>();
		var repository = harness.CreateRepository();

		await repository.UpdatePartialAsync("id", ops => {
			for (var i = 0; i < 8; i++) {
				ops.SetByPath($"/field{i}", i);
			}
		});

		await harness.Container.Received().PatchItemAsync<AuditEntity>(
			"id", Arg.Any<PartitionKey>(),
			Arg.Is<IReadOnlyList<PatchOperation>>(o => o.Count == 10),
			Arg.Any<PatchItemRequestOptions>(), Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task An_auditable_patch_refuses_a_ninth_operation_and_says_why() {
		var repository = new RepositoryHarness<AuditEntity>().CreateRepository();

		var act = () => repository.UpdatePartialAsync("id", ops => {
			for (var i = 0; i < 9; i++) {
				ops.SetByPath($"/field{i}", i);
			}
		}).AsTask();

		await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*audit fields*allows 8*");
	}

	[Fact]
	public void A_patch_takes_ten_operations_and_refuses_an_eleventh() {
		var builder = new PatchOperationBuilder<PlainEntity>();
		for (var i = 0; i < 10; i++) {
			builder.SetByPath($"/field{i}", i);
		}

		var act = () => builder.SetByPath("/field10", 10);

		act.Should().Throw<InvalidOperationException>().WithMessage("*at most 10*");
	}

	// --------------------------- Reads ---------------------------

	[Fact]
	public async Task A_read_goes_past_an_empty_page() {
		var empty = Substitute.For<FeedResponse<int>>();
		empty.GetEnumerator().Returns(_ => Enumerable.Empty<int>().GetEnumerator());
		var found = Substitute.For<FeedResponse<int>>();
		found.GetEnumerator().Returns(_ => new[] { 7 }.AsEnumerable().GetEnumerator());
		var iterator = Substitute.For<FeedIterator<int>>();
		iterator.HasMoreResults.Returns(true);
		iterator.ReadNextAsync(Arg.Any<CancellationToken>()).Returns(empty, found);

		var (wasFound, item, _) = await iterator.ReadFirstAsync(CancellationToken.None);

		wasFound.Should().BeTrue();
		item.Should().Be(7);
	}

	[Fact]
	public async Task A_read_of_no_results_finds_nothing() {
		var iterator = Substitute.For<FeedIterator<int>>();
		iterator.HasMoreResults.Returns(false);

		var (wasFound, _, _) = await iterator.ReadFirstAsync(CancellationToken.None);

		wasFound.Should().BeFalse();
	}

	// --------------------------- Unique keys ---------------------------

	[Fact]
	public void A_property_can_belong_to_two_unique_keys() {
		var policy = UniqueKeyPolicyResolver.GetUniqueKeyPolicy<TwoKeyEntity>();

		policy!.UniqueKeys.Select(k => string.Join(",", k.Paths))
			.Should().BeEquivalentTo(["/email,/tenant", "/email"]);
	}

}
