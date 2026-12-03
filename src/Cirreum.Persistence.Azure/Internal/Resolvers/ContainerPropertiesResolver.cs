namespace Cirreum.Persistence.Internal.Resolvers;

using Cirreum.Persistence.Extensions;
using Microsoft.Azure.Cosmos;

internal static class ContainerPropertiesResolver {

	public static ContainerProperties GetContainerProperties<TEntity>() where TEntity : IEntity =>
		GetContainerProperties(typeof(TEntity));

	public static ContainerProperties GetContainerProperties(Type itemType) {

		itemType.EnsureIsItemType();

		var containerName =
			ContainerNameResolver.GetContainerName(itemType);

		var partitionKeyPath =
			PartitionKeyPathResolver.GetPartitionKeyPath(itemType);

		var uniqueKeyPolicy =
			UniqueKeyPolicyResolver.GetUniqueKeyPolicy(itemType);

		var indexingPolicy =
			IndexingPolicyResolver.GetIndexingPolicy(itemType);

		var defaultTimeToLive =
			DefaultTimeToLiveResolver.GetDefaultTimeToLive(itemType);

		return new ContainerProperties {
			Id = containerName,
			PartitionKeyPath = partitionKeyPath,
			UniqueKeyPolicy = uniqueKeyPolicy ?? new(),
			IndexingPolicy = indexingPolicy ?? new(),
			DefaultTimeToLive = defaultTimeToLive,
			PartitionKeyDefinitionVersion = PartitionKeyDefinitionVersion.V2
		};

	}

}
