namespace Cirreum.Persistence.Internal.Factories;

using Cirreum.Persistence;
using Cirreum.Persistence.Configuration;
using Cirreum.Persistence.Internal.Providers;
using Cirreum.Persistence.Internal.Resolvers;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.Net;

/// <summary>
/// Resolves the Cosmos container associated with an entity type and service key.
/// </summary>
/// <remarks>
/// <para>
/// Container resolution is cached for the lifetime of the factory, once per service key.
/// The factory itself is registered as a singleton for each closed entity type.
/// </para>
/// <para>
/// When automatic resource creation is enabled, caching prevents repeated Cosmos metadata
/// operations through <c>CreateDatabaseIfNotExistsAsync</c> and
/// <c>CreateContainerIfNotExistsAsync</c>. When automatic creation is disabled, caching
/// retains the equivalent lightweight SDK container handle and provides consistent behavior
/// across both configuration modes.
/// </para>
/// <para>
/// Failed initialization attempts are not retained. A later call may retry resolution after
/// a transient failure.
/// </para>
/// </remarks>
internal sealed class ContainerFactory<TEntity>(
	IServiceProvider serviceProvider,
	ILogger<ContainerFactory<TEntity>> logger
) : IContainerFactory<TEntity>
	where TEntity : IEntity {

	private static readonly string ContainerId =
		ContainerNameResolver.GetContainerName<TEntity>();

	private readonly ConcurrentDictionary<string, Lazy<Task<Container>>> _containers =
		new(StringComparer.Ordinal);

	public Task<Container> GetContainerAsync(string key) {

		ArgumentException.ThrowIfNullOrWhiteSpace(key);

		var lazy = this._containers.GetOrAdd(
			key,
			k => new Lazy<Task<Container>>(
				() => this.ResolveContainerAsync(k),
				LazyThreadSafetyMode.ExecutionAndPublication));

		// Every repository operation begins here. After successful initialization, return
		// the cached task directly. Incomplete, canceled, or faulted initialization is
		// awaited through the slower path so a failed cache entry can be removed.
		var resolution = lazy.Value;

		return resolution.IsCompletedSuccessfully
			? resolution
			: this.GetContainerCoreAsync(key, lazy);

	}

	private async Task<Container> GetContainerCoreAsync(
		string key,
		Lazy<Task<Container>> lazy) {

		try {
			return await lazy.Value.ConfigureAwait(false);
		} catch {

			// Do not retain a faulted initialization task. Remove the entry only
			// if it still contains the same Lazy instance that failed.
			this._containers.TryRemove(
				new KeyValuePair<string, Lazy<Task<Container>>>(key, lazy));

			throw;

		}

	}

	private async Task<Container> ResolveContainerAsync(string key) {

		var settings = serviceProvider.GetRequiredKeyedService<AzureCosmosInstanceSettings>(key);
		var entityName = typeof(TEntity).FullName;

		try {

			var provider =
				serviceProvider.GetRequiredKeyedService<ICosmosClientProvider>(key);

			if (!settings.IsAutoResourceCreationEnabled) {
				return provider
					.UseClient(client => client.GetDatabase(settings.DatabaseId))
					.GetContainer(ContainerId);
			}

			// Derived index and unique-key paths follow the naming policy this instance
			// serializes with, so the settings are resolved per service key.
			var containerProperties = ContainerPropertiesResolver.GetContainerProperties<TEntity>(
				settings.SerializationOptions.MappedNamingPolicy);
			var definition = ContainerDefinition.From(containerProperties);

			// Container settings are only applied here, on creation, so this is the only mode in
			// which two entity types declaring different settings for one container can matter.
			ContainerDefinitionRegistry.Shared.EnsureAgreement(key, typeof(TEntity), definition);

			// Typed rather than var: the call returns DatabaseResponse, and only the implicit
			// conversion to Database exposes CreateContainerIfNotExistsAsync.
			Database database = await provider
				.UseClientAsync(client => client.CreateDatabaseIfNotExistsAsync(settings.DatabaseId))
				.ConfigureAwait(false);

			var response = await database
				.CreateContainerIfNotExistsAsync(containerProperties)
				.ConfigureAwait(false);

			// The response distinguishes 201 Created from 200 OK, which is the question a
			// bootstrap run is actually asking — "ensured it exists" answers it for nothing.
			// Reading it here is the only chance: the implicit conversion to Container below
			// discards the status.
			if (logger.IsEnabled(LogLevel.Information)) {
				logger.LogInformation(
					"Cosmos container {ContainerId} {Outcome} in database {DatabaseId} " +
					"for entity {EntityType} using service key {ServiceKey}.",
					ContainerId,
					response.StatusCode == HttpStatusCode.Created ? "created" : "already existed",
					settings.DatabaseId,
					entityName,
					key);
			}

			// An existing container is never modified. Say so when it means the declared
			// time-to-live is not in effect: a warning when the entity declares a default,
			// information when the setting is only implied by ITimeToLiveEntity.
			if (response.StatusCode != HttpStatusCode.Created
				&& response.Resource is { } existing
				&& existing.DefaultTimeToLive != definition.DefaultTimeToLive) {
				const string logMessage =
					"Cosmos container {ContainerId} in database {DatabaseId} already exists with time-to-live " +
					"{ExistingTimeToLive}, but entity {EntityType} declares time-to-live {DeclaredTimeToLive}. " +
					"Existing containers are not modified; update the container for the declared setting to take effect.";
				var logLevel = definition.DefaultTimeToLive > 0 ? LogLevel.Warning : LogLevel.Information;
				if (logger.IsEnabled(logLevel)) {
					var existingTimeToLive = ContainerDefinition.DescribeTimeToLive(existing.DefaultTimeToLive);
					var declaredTimeToLive = ContainerDefinition.DescribeTimeToLive(definition.DefaultTimeToLive);
					logger.Log(
						logLevel,
						logMessage,
						ContainerId,
						settings.DatabaseId,
						existingTimeToLive,
						entityName,
						declaredTimeToLive);
				}
			}

			return response;

		} catch (Exception ex) {

			logger.LogError(
				ex,
				"Failed to resolve Cosmos container {ContainerId} in database {DatabaseId} " +
				"for entity {EntityType} using service key {ServiceKey}. " +
				"Automatic resource creation enabled: {AutoCreationEnabled}.",
				ContainerId,
				settings.DatabaseId,
				entityName,
				key,
				settings.IsAutoResourceCreationEnabled);

			throw;

		}

	}

}
