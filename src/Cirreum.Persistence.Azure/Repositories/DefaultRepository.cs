namespace Cirreum.Persistence;

using Cirreum.Persistence.Configuration;
using Cirreum.Persistence.Extensions;
using Cirreum.Persistence.Internal.Resolvers;
using Cirreum.Security;
using Cirreum.ServiceProvider.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Runtime.CompilerServices;

sealed partial class DefaultRepository<TEntity>
	: IRepository<TEntity>
	where TEntity : IEntity {

	private readonly ILogger<DefaultRepository<TEntity>> _logger;
	private readonly IUserStateAccessor _userAccessor;
	private readonly IDateTimeClock _datetimeService;
	private readonly ICosmosQueryableProcessor _queryableProcessor;
	private readonly IContainerFactory<TEntity> _containerProvider;
	private readonly AzureCosmosInstanceSettings _settings;
	private readonly string _serviceKey;

	(bool OptimizeBandwidth, ItemRequestOptions Options) RequestOptions =>
		(this._settings.OptimizeBandwidth,
		new ItemRequestOptions {
			EnableContentResponseOnWrite = !this._settings.OptimizeBandwidth
		});

	/// <summary>
	/// Keyed Constructor.
	/// </summary>
	/// <param name="key">The service key this instance was resolved from.</param>
	/// <param name="services">The host's services, which hold the instance settings.</param>
	/// <param name="containerProvider"></param>
	/// <param name="logger"></param>
	/// <param name="queryableProcessor"></param>
	/// <param name="userAccessor"></param>
	/// <param name="datetimeService"></param>
	public DefaultRepository(
		[ServiceKey] string key,
		IServiceProvider services,
		IContainerFactory<TEntity> containerProvider,
		ICosmosQueryableProcessor queryableProcessor,
		ILogger<DefaultRepository<TEntity>> logger,
		IUserStateAccessor userAccessor,
		IDateTimeClock datetimeService) :
		this(key, services.GetRequiredKeyedService<AzureCosmosInstanceSettings>(key),
			containerProvider, queryableProcessor, logger, userAccessor, datetimeService) {
	}

	/// <summary>
	/// Default Constructor.
	/// </summary>
	/// <param name="services">The host's services, which hold the instance settings.</param>
	/// <param name="containerProvider"></param>
	/// <param name="logger"></param>
	/// <param name="queryableProcessor"></param>
	/// <param name="userAccessor"></param>
	/// <param name="datetimeService"></param>
	public DefaultRepository(
		IServiceProvider services,
		IContainerFactory<TEntity> containerProvider,
		ICosmosQueryableProcessor queryableProcessor,
		ILogger<DefaultRepository<TEntity>> logger,
		IUserStateAccessor userAccessor,
		IDateTimeClock datetimeService) :
		this(ServiceProviderSettings.DefaultKey, services, containerProvider, queryableProcessor, logger, userAccessor, datetimeService) {
	}

	// The settings come from the host's own service collection, so two hosts in one process keep their own.
	internal DefaultRepository(
		string key,
		AzureCosmosInstanceSettings settings,
		IContainerFactory<TEntity> containerProvider,
		ICosmosQueryableProcessor queryableProcessor,
		ILogger<DefaultRepository<TEntity>> logger,
		IUserStateAccessor userAccessor,
		IDateTimeClock datetimeService) =>
		(this._serviceKey, this._settings, this._containerProvider, this._logger, this._queryableProcessor, this._userAccessor, this._datetimeService) =
		(key, settings, containerProvider, logger, queryableProcessor, userAccessor, datetimeService);

	/// <summary>The settings of the instance this repository belongs to.</summary>
	internal AzureCosmosInstanceSettings Settings => this._settings;

	const char IdPKSeparator = '\u03B6';
	private static string GenerateItemId(IEntity entity) {
		if (entity.PartitionKey == entity.Id) {
			return entity.Id;
		}
		// An id that already carries the partition key (a create tried again) is left as it is.
		var suffix = string.Concat(IdPKSeparator, entity.PartitionKey);
		if (entity.Id.EndsWith(suffix, StringComparison.Ordinal)) {
			return entity.Id;
		}
		return string.Concat(entity.Id, suffix);
	}

	// The entity a write returns. With OptimizeBandwidth Cosmos DB sends no content back, so the entity
	// given is returned with the ETag the write assigned; otherwise the stored entity is returned.
	private static TEntity Written(TEntity value, ItemResponse<TEntity> response, bool optimizeBandwidth) {
		if (!optimizeBandwidth) {
			return response.Resource;
		}
		if (value is IEtagEntity etagEntity && response.ETag is { Length: > 0 } etag) {
			etagEntity.Etag = etag;
		}
		return value;
	}
	private static PartitionKey ResolvePartitionKey(string entityId) {
		var separatorIndex = entityId.IndexOf(IdPKSeparator);
		if (separatorIndex == -1) {
			return new PartitionKey(entityId);
		}

		var key = entityId.AsSpan()[(separatorIndex + 1)..];
		return new PartitionKey(key.ToString());
	}
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	private static PartitionKey ValidatePartitionKey(TEntity entity) {
		var pk = new PartitionKey(entity.PartitionKey);
		var idPk = ResolvePartitionKey(entity.Id);
		if (idPk != pk) {
			throw new InvalidOperationException("The partition key value has been modified.");
		}
		return pk;
	}

	private static readonly bool _requiresTypeFilter =
		PartitionKeyPathResolver.GetPartitionKeyPath<TEntity>() == "/entityType";

	private static readonly PartitionKey? _entityTypePartitionKey =
		_requiresTypeFilter ? new PartitionKey(typeof(TEntity).Name) : null;

	private static QueryRequestOptions CreateQueryOptions(int maxItemCount = -1, int maxConcurrency = -1) =>
		new() {
			MaxConcurrency = maxConcurrency,
			MaxItemCount = maxItemCount,
			PartitionKey = _entityTypePartitionKey
		};

	private static Expression<Func<TEntity, bool>> CombineFilters(
		Expression<Func<TEntity, bool>>? predicate,
		bool includeDeleted) {

		var combined = predicate;

		// Filter by entity type when container is shared (partitioned by entityType)
		if (_requiresTypeFilter) {
			var typeFilter = (Expression<Func<TEntity, bool>>)(x =>
				x.EntityType == typeof(TEntity).Name);

			combined = combined == null
				? typeFilter
				: combined.AndAlso(typeFilter);
		}

		// Filter out soft-deleted unless explicitly included
		if (!typeof(IDeletableEntity).IsAssignableFrom(typeof(TEntity)) || includeDeleted) {
			return combined ?? (x => true);
		}

		var deleteFilter = (Expression<Func<TEntity, bool>>)(x =>
			!((IDeletableEntity)x).IsDeleted);

		return combined == null
			? deleteFilter
			: combined.AndAlso(deleteFilter);
	}

}