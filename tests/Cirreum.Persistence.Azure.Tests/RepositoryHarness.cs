namespace Cirreum.Persistence.Azure.Tests;

using Cirreum.Persistence;
using Cirreum.Persistence.Configuration;
using Cirreum.Persistence.Internal.Factories;
using Cirreum.Persistence.Internal.Processors;
using Cirreum.Security;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Logging.Abstractions;

/// <summary>
/// A <see cref="DefaultRepository{TEntity}"/> over a substituted Cosmos <see cref="Container"/>.
/// </summary>
internal sealed class RepositoryHarness<TEntity> where TEntity : IEntity {

	public Container Container { get; } = Substitute.For<Container>();

	public AzureCosmosInstanceSettings Settings { get; } = new();

	public DefaultRepository<TEntity> CreateRepository() {
		var factory = Substitute.For<IContainerFactory<TEntity>>();
		factory.GetContainerAsync(Arg.Any<string>()).Returns(this.Container);
		var user = Substitute.For<IUserState>();
		user.Name.Returns("tester");
		var userAccessor = Substitute.For<IUserStateAccessor>();
		userAccessor.GetUserState().Returns(new ValueTask<IUserState>(user));
		return new DefaultRepository<TEntity>(
			"default",
			this.Settings,
			factory,
			Substitute.For<ICosmosQueryableProcessor>(),
			NullLogger<DefaultRepository<TEntity>>.Instance,
			userAccessor,
			Substitute.For<IDateTimeClock>());
	}

	/// <summary>A write response that, like Cosmos DB with OptimizeBandwidth on, carries an ETag and no entity.</summary>
	public static ItemResponse<TEntity> Response(string etag) {
		var response = Substitute.For<ItemResponse<TEntity>>();
		response.ETag.Returns(etag);
		return response;
	}

}
