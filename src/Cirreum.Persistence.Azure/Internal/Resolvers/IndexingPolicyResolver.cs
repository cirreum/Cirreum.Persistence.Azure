namespace Cirreum.Persistence.Internal.Resolvers;

using Microsoft.Azure.Cosmos;
using System.Collections.ObjectModel;
using System.Reflection;
using System.Text.Json;

internal static class IndexingPolicyResolver {

	public static IndexingPolicy? GetIndexingPolicy<TEntity>(JsonNamingPolicy? namingPolicy = null) where TEntity : IEntity =>
		GetIndexingPolicy(typeof(TEntity), namingPolicy);

	public static IndexingPolicy? GetIndexingPolicy(Type itemType, JsonNamingPolicy? namingPolicy = null) {

		namingPolicy ??= JsonNamingPolicy.CamelCase;

		var policyAttribute = itemType.GetCustomAttribute<IndexingPolicyAttribute>();

		// An entity that declares paths or indexes and no [IndexingPolicy] declares a
		// consistent, automatic policy carrying them.
		var policy = new IndexingPolicy {
			IndexingMode = policyAttribute is null
				? IndexingMode.Consistent
				: MapIndexingMode(policyAttribute.Mode),
			Automatic = policyAttribute?.Automatic ?? true
		};

		ResolveExcludedPaths(itemType, policy);
		ResolveIncludedPaths(itemType, policy, namingPolicy);
		ResolveCompositeIndexes(itemType, policy, namingPolicy);
		ResolveSpatialIndexes(itemType, policy, namingPolicy);

		if (policyAttribute is null && !DeclaresAnything(policy)) {
			return null;
		}

		if (!StatesRootPath(policy)) {
			policy.IncludedPaths.Add(new IncludedPath { Path = RootPath });
		}

		return policy;
	}

	/// <summary>
	/// The path that covers every property of an item.
	/// </summary>
	internal const string RootPath = "/*";

	/// <summary>
	/// Determines whether <paramref name="policy"/> says what happens to the root path. A
	/// policy that indexes nothing has no root path to state.
	/// </summary>
	internal static bool StatesRootPath(IndexingPolicy policy) =>
		policy.IndexingMode == IndexingMode.None
		|| policy.IncludedPaths.Any(p => p.Path == RootPath)
		|| policy.ExcludedPaths.Any(p => p.Path == RootPath);

	private static bool DeclaresAnything(IndexingPolicy policy) =>
		policy.IncludedPaths.Count > 0
		|| policy.ExcludedPaths.Count > 0
		|| policy.CompositeIndexes.Count > 0
		|| policy.SpatialIndexes.Count > 0;

	private static void ResolveExcludedPaths(Type itemType, IndexingPolicy policy) {

		foreach (var attribute in itemType.GetCustomAttributes<ExcludedPathAttribute>()) {
			policy.ExcludedPaths.Add(new ExcludedPath { Path = attribute.Path });
		}
	}

	private static void ResolveIncludedPaths(Type itemType, IndexingPolicy policy, JsonNamingPolicy namingPolicy) {

		foreach (var property in itemType.GetProperties()) {

			var attribute = property.GetCustomAttribute<IncludedPathAttribute>();

			if (attribute is null) {
				continue;
			}

			var path = attribute.Path ?? $"/{ResolvePropertyName(property, namingPolicy)}/?";
			policy.IncludedPaths.Add(new IncludedPath { Path = path });
		}
	}

	private static void ResolveCompositeIndexes(Type itemType, IndexingPolicy policy, JsonNamingPolicy namingPolicy) {

		var groupMap = new Dictionary<string, List<(int Position, CompositePath Path)>>();

		foreach (var property in itemType.GetProperties()) {

			foreach (var attribute in property.GetCustomAttributes<CompositeIndexAttribute>()) {

				var path = attribute.Path ?? $"/{ResolvePropertyName(property, namingPolicy)}";

				var compositePath = new CompositePath {
					Path = path,
					Order = MapCompositePathSortOrder(attribute.Order)
				};

				if (groupMap.TryGetValue(attribute.GroupName, out var paths)) {
					paths.Add((attribute.Position, compositePath));
				} else {
					groupMap[attribute.GroupName] = [(attribute.Position, compositePath)];
				}
			}
		}

		foreach (var group in groupMap.Values) {

			var compositeIndex = new Collection<CompositePath>();

			foreach (var entry in group.OrderBy(x => x.Position)) {
				compositeIndex.Add(entry.Path);
			}

			policy.CompositeIndexes.Add(compositeIndex);
		}
	}

	private static void ResolveSpatialIndexes(Type itemType, IndexingPolicy policy, JsonNamingPolicy namingPolicy) {

		var spatialMap = new Dictionary<string, List<SpatialType>>();

		foreach (var property in itemType.GetProperties()) {

			foreach (var attribute in property.GetCustomAttributes<SpatialIndexAttribute>()) {

				var path = attribute.Path ?? $"/{ResolvePropertyName(property, namingPolicy)}/*";

				if (spatialMap.TryGetValue(path, out var types)) {
					types.Add(MapSpatialType(attribute.SpatialType));
				} else {
					spatialMap[path] = [MapSpatialType(attribute.SpatialType)];
				}
			}
		}

		foreach (var (path, types) in spatialMap) {

			var spatialPath = new SpatialPath { Path = path };

			foreach (var type in types) {
				spatialPath.SpatialTypes.Add(type);
			}

			policy.SpatialIndexes.Add(spatialPath);
		}
	}

	internal static string ResolvePropertyName(PropertyInfo property, JsonNamingPolicy namingPolicy) =>
		StoredPropertyName.Resolve(property, namingPolicy) ?? namingPolicy.ConvertName(property.Name);

	private static IndexingMode MapIndexingMode(Persistence.IndexingMode mode) =>
		mode switch {
			Persistence.IndexingMode.Consistent => IndexingMode.Consistent,
			Persistence.IndexingMode.Lazy => IndexingMode.Lazy,
			Persistence.IndexingMode.None => IndexingMode.None,
			_ => IndexingMode.Consistent
		};

	private static CompositePathSortOrder MapCompositePathSortOrder(Persistence.CompositePathSortOrder order) =>
		order switch {
			Persistence.CompositePathSortOrder.Ascending => CompositePathSortOrder.Ascending,
			Persistence.CompositePathSortOrder.Descending => CompositePathSortOrder.Descending,
			_ => CompositePathSortOrder.Ascending
		};

	private static SpatialType MapSpatialType(Persistence.SpatialType type) =>
		type switch {
			Persistence.SpatialType.Point => SpatialType.Point,
			Persistence.SpatialType.LineString => SpatialType.LineString,
			Persistence.SpatialType.Polygon => SpatialType.Polygon,
			Persistence.SpatialType.MultiPolygon => SpatialType.MultiPolygon,
			_ => SpatialType.Point
		};

}
