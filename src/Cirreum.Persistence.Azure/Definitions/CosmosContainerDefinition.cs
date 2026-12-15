namespace Cirreum.Persistence;

using Cirreum.Persistence.Extensions;
using Cirreum.Persistence.Internal;
using Cirreum.Persistence.Internal.Resolvers;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Sdk = Microsoft.Azure.Cosmos;

/// <summary>
/// The Cosmos container settings declared by an entity type: the settings a container is
/// created with when automatic resource creation is enabled.
/// </summary>
public sealed record CosmosContainerDefinition {

	internal CosmosContainerDefinition() {
	}

	/// <summary>
	/// Gets the container id.
	/// </summary>
	public required string ContainerId { get; init; }

	/// <summary>
	/// Gets the partition key path.
	/// </summary>
	public required string PartitionKeyPath { get; init; }

	/// <summary>
	/// Gets the partition key definition version.
	/// </summary>
	public required int PartitionKeyVersion { get; init; }

	/// <summary>
	/// Gets the unique keys, each as the paths that make up the key. Empty when the entity
	/// type declares none.
	/// </summary>
	public required IReadOnlyList<IReadOnlyList<string>> UniqueKeys { get; init; }

	/// <summary>
	/// Gets the indexing policy; <see langword="null"/> when the entity type declares no
	/// index attribute and the Cosmos default applies.
	/// </summary>
	public required CosmosIndexingPolicy? IndexingPolicy { get; init; }

	/// <summary>
	/// Gets the time-to-live setting.
	/// </summary>
	public required CosmosTimeToLive TimeToLive { get; init; }

	/// <summary>
	/// Gets the entity types the definition was resolved from.
	/// </summary>
	public required IReadOnlyList<Type> EntityTypes { get; init; }

	/// <summary>
	/// Gets the container definition declared by <typeparamref name="TEntity"/>.
	/// </summary>
	/// <typeparam name="TEntity">The entity type.</typeparam>
	/// <param name="namingPolicy">
	/// The naming policy the entity is serialized with, used for paths derived from a property
	/// name; camel case when <see langword="null"/>.
	/// </param>
	public static CosmosContainerDefinition Get<TEntity>(JsonNamingPolicy? namingPolicy = null) where TEntity : IEntity =>
		Get(typeof(TEntity), namingPolicy);

	/// <summary>
	/// Gets the container definition declared by <paramref name="entityType"/>.
	/// </summary>
	/// <param name="entityType">The entity type.</param>
	/// <param name="namingPolicy">
	/// The naming policy the entity is serialized with, used for paths derived from a property
	/// name; camel case when <see langword="null"/>.
	/// </param>
	/// <exception cref="InvalidOperationException">
	/// <paramref name="entityType"/> does not implement <see cref="IEntity"/>.
	/// </exception>
	public static CosmosContainerDefinition Get(Type entityType, JsonNamingPolicy? namingPolicy = null) {

		ArgumentNullException.ThrowIfNull(entityType);
		entityType.EnsureIsItemType();

		var uniqueKeyPolicy = UniqueKeyPolicyResolver.GetUniqueKeyPolicy(entityType, namingPolicy);
		var indexingPolicy = IndexingPolicyResolver.GetIndexingPolicy(entityType, namingPolicy);

		return new() {
			ContainerId = ContainerNameResolver.GetContainerName(entityType),
			PartitionKeyPath = PartitionKeyPathResolver.GetPartitionKeyPath(entityType),
			PartitionKeyVersion = (int)Sdk.PartitionKeyDefinitionVersion.V2,
			UniqueKeys = uniqueKeyPolicy is null
				? []
				: [.. uniqueKeyPolicy.UniqueKeys.Select(key => (IReadOnlyList<string>)[.. key.Paths])],
			IndexingPolicy = indexingPolicy is null
				? null
				: CosmosIndexingPolicy.From(indexingPolicy),
			TimeToLive = CosmosTimeToLive.FromContainerValue(
				DefaultTimeToLiveResolver.GetDefaultTimeToLive(entityType)),
			EntityTypes = [entityType]
		};

	}

	/// <summary>
	/// Gets one container definition for each container declared by the entity types in
	/// <paramref name="assemblies"/>. An entity type is a concrete class that implements
	/// <see cref="IEntity"/>.
	/// </summary>
	/// <param name="assemblies">The assemblies to read entity types from.</param>
	/// <returns>The definitions, ordered by container id.</returns>
	/// <exception cref="InvalidOperationException">
	/// Two entity types declare different settings for the same container.
	/// </exception>
	public static IReadOnlyList<CosmosContainerDefinition> GetAll(params IEnumerable<Assembly> assemblies) =>
		GetAll(namingPolicy: null, assemblies);

	/// <inheritdoc cref="GetAll(IEnumerable{Assembly})"/>
	/// <param name="namingPolicy">
	/// The naming policy the entities are serialized with, used for paths derived from a
	/// property name; camel case when <see langword="null"/>.
	/// </param>
	/// <param name="assemblies">The assemblies to read entity types from.</param>
	public static IReadOnlyList<CosmosContainerDefinition> GetAll(
		JsonNamingPolicy? namingPolicy,
		params IEnumerable<Assembly> assemblies) {

		ArgumentNullException.ThrowIfNull(assemblies);

		return GetAll(namingPolicy, assemblies
			.SelectMany(assembly => assembly.GetTypes())
			.Where(type =>
				type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
				&& typeof(IEntity).IsAssignableFrom(type))
			.OrderBy(type => type.FullName, StringComparer.Ordinal));

	}

	/// <summary>
	/// Gets one container definition for each container declared by
	/// <paramref name="entityTypes"/>.
	/// </summary>
	/// <param name="entityTypes">The entity types.</param>
	/// <returns>The definitions, ordered by container id.</returns>
	/// <exception cref="InvalidOperationException">
	/// A type does not implement <see cref="IEntity"/>, or two entity types declare different
	/// settings for the same container.
	/// </exception>
	public static IReadOnlyList<CosmosContainerDefinition> GetAll(params IEnumerable<Type> entityTypes) =>
		GetAll(namingPolicy: null, entityTypes);

	/// <inheritdoc cref="GetAll(IEnumerable{Type})"/>
	/// <param name="namingPolicy">
	/// The naming policy the entities are serialized with, used for paths derived from a
	/// property name; camel case when <see langword="null"/>.
	/// </param>
	/// <param name="entityTypes">The entity types.</param>
	public static IReadOnlyList<CosmosContainerDefinition> GetAll(
		JsonNamingPolicy? namingPolicy,
		params IEnumerable<Type> entityTypes) {

		ArgumentNullException.ThrowIfNull(entityTypes);

		Dictionary<string, (CosmosContainerDefinition Definition, ContainerDefinition Settings, List<Type> EntityTypes)> containers =
			new(StringComparer.Ordinal);

		foreach (var entityType in entityTypes.Distinct()) {

			var definition = Get(entityType, namingPolicy);
			var settings = ContainerDefinition.From(definition.ToContainerProperties());

			if (!containers.TryGetValue(definition.ContainerId, out var first)) {
				containers[definition.ContainerId] = (definition, settings, [entityType]);
				continue;
			}

			var differences = settings.DifferencesFrom(first.Settings);
			if (differences.Count > 0) {
				throw new InvalidOperationException(
					ContainerDefinitionRegistry.DescribeConflict(
						entityType,
						first.EntityTypes[0],
						definition.ContainerId,
						serviceKey: null,
						differences));
			}

			first.EntityTypes.Add(entityType);

		}

		return [
			.. containers.Values
				.OrderBy(container => container.Definition.ContainerId, StringComparer.Ordinal)
				.Select(container => container.Definition with { EntityTypes = [.. container.EntityTypes] })
		];

	}

	/// <summary>
	/// Creates the Cosmos SDK container properties for the definition.
	/// </summary>
	public Sdk.ContainerProperties ToContainerProperties() {

		var uniqueKeyPolicy = new Sdk.UniqueKeyPolicy();
		foreach (var paths in this.UniqueKeys) {
			var key = new Sdk.UniqueKey();
			foreach (var path in paths) {
				key.Paths.Add(path);
			}
			uniqueKeyPolicy.UniqueKeys.Add(key);
		}

		return new Sdk.ContainerProperties {
			Id = this.ContainerId,
			PartitionKeyPath = this.PartitionKeyPath,
			UniqueKeyPolicy = uniqueKeyPolicy,
			IndexingPolicy = this.IndexingPolicy?.ToIndexingPolicy() ?? new(),
			DefaultTimeToLive = this.TimeToLive.ToContainerValue(),
			PartitionKeyDefinitionVersion = (Sdk.PartitionKeyDefinitionVersion)this.PartitionKeyVersion
		};

	}

	/// <summary>
	/// Creates the <c>resource</c> object of an Azure Resource Manager
	/// <c>Microsoft.DocumentDB/databaseAccounts/sqlDatabases/containers</c> resource for the
	/// definition. A setting the entity type does not declare is omitted.
	/// </summary>
	public JsonObject ToArmResource() {

		var resource = new JsonObject {
			["id"] = this.ContainerId,
			["partitionKey"] = new JsonObject {
				["paths"] = new JsonArray(this.PartitionKeyPath),
				["kind"] = "Hash",
				["version"] = this.PartitionKeyVersion
			}
		};

		if (this.UniqueKeys.Count > 0) {
			var uniqueKeys = new JsonArray();
			foreach (var paths in this.UniqueKeys) {
				var keyPaths = new JsonArray();
				foreach (var path in paths) {
					keyPaths.Add(path);
				}
				uniqueKeys.Add(new JsonObject { ["paths"] = keyPaths });
			}
			resource["uniqueKeyPolicy"] = new JsonObject { ["uniqueKeys"] = uniqueKeys };
		}

		if (this.IndexingPolicy is not null) {
			resource["indexingPolicy"] = this.IndexingPolicy.ToArmResource();
		}

		if (this.TimeToLive.ToContainerValue() is { } defaultTtl) {
			resource["defaultTtl"] = defaultTtl;
		}

		return resource;

	}

}
