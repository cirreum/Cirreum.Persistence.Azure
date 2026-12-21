namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Exceptions;
using Cirreum.Persistence;
using Cirreum.Security;

public sealed class InMemoryRepositoryTests {

	private static InMemoryRepository<CounterEntity> CreateRepo() {
		var user = Substitute.For<IUserState>();
		user.Name.Returns("tester");
		var userAccessor = Substitute.For<IUserStateAccessor>();
		userAccessor.GetUserState().Returns(new ValueTask<IUserState>(user));
		return new(userAccessor, Substitute.For<IDateTimeClock>());
	}

	private static CounterEntity NewEntity() => new() { Id = Guid.NewGuid().ToString(), Count = 1, Note = "note" };

	[Fact]
	public async Task A_created_entity_has_an_etag() {
		var created = await CreateRepo().CreateAsync(NewEntity());

		created.Etag.Should().NotBeNullOrWhiteSpace();
	}

	[Fact]
	public async Task An_update_with_a_stale_etag_is_refused() {
		var repo = CreateRepo();
		var created = await repo.CreateAsync(NewEntity());
		await repo.UpdateAsync(created with { Note = "first" }, ignoreEtag: false);

		var act = () => repo.UpdateAsync(created with { Note = "second" }, ignoreEtag: false).AsTask();

		await act.Should().ThrowAsync<ConcurrencyException>();
	}

	[Fact]
	public async Task An_update_returns_the_next_etag() {
		var repo = CreateRepo();
		var created = await repo.CreateAsync(NewEntity());

		var updated = await repo.UpdateAsync(created with { Note = "changed" }, ignoreEtag: false);
		var again = await repo.UpdateAsync(updated with { Note = "again" }, ignoreEtag: false);

		again.Note.Should().Be("again");
	}

	[Fact]
	public async Task Increment_and_remove_are_applied() {
		var repo = CreateRepo();
		var created = await repo.CreateAsync(NewEntity());

		await repo.UpdatePartialAsync(created.Id, ops => ops
			.Increment(e => e.Count, 2)
			.Remove(e => e.Note));
		await repo.UpdatePartialAsync(created.Id, ops => ops.IncrementByPath("count", 3));

		var read = await repo.GetAsync(created.Id);
		read.Count.Should().Be(6);
		read.Note.Should().BeNull();
	}

	[Fact]
	public async Task A_missing_entity_throws_NotFoundException() {
		var act = () => CreateRepo().GetAsync(Guid.NewGuid().ToString()).AsTask();

		await act.Should().ThrowAsync<NotFoundException>();
	}

	[Fact]
	public async Task A_duplicate_create_throws_AlreadyExistsException() {
		var repo = CreateRepo();
		var entity = NewEntity();
		await repo.CreateAsync(entity);

		var act = () => repo.CreateAsync(entity with { }).AsTask();

		await act.Should().ThrowAsync<AlreadyExistsException>();
	}

}
