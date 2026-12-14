namespace Cirreum.Persistence.Internal.Resolvers;

using Microsoft.Azure.Cosmos;
using System.Text.Json;

internal static class ContainerPropertiesResolver {

	public static ContainerProperties GetContainerProperties<TEntity>(JsonNamingPolicy? namingPolicy = null) where TEntity : IEntity =>
		GetContainerProperties(typeof(TEntity), namingPolicy);

	// Containers are created from the public definition, so what a caller reads from
	// CosmosContainerDefinition is what a container is created with.
	public static ContainerProperties GetContainerProperties(Type itemType, JsonNamingPolicy? namingPolicy = null) =>
		CosmosContainerDefinition.Get(itemType, namingPolicy).ToContainerProperties();

}
