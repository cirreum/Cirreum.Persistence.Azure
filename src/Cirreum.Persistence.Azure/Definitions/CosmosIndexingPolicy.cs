namespace Cirreum.Persistence;

using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using Sdk = Microsoft.Azure.Cosmos;

/// <summary>
/// The indexing policy an entity type declares for its Cosmos container.
/// </summary>
public sealed record CosmosIndexingPolicy {

	internal CosmosIndexingPolicy() {
	}

	/// <summary>
	/// Gets the indexing mode.
	/// </summary>
	public required Cirreum.Persistence.IndexingMode Mode { get; init; }

	/// <summary>
	/// Gets a value indicating whether items are indexed automatically.
	/// </summary>
	public required bool Automatic { get; init; }

	/// <summary>
	/// Gets the included paths.
	/// </summary>
	public required IReadOnlyList<string> IncludedPaths { get; init; }

	/// <summary>
	/// Gets the excluded paths.
	/// </summary>
	public required IReadOnlyList<string> ExcludedPaths { get; init; }

	/// <summary>
	/// Gets the composite indexes. The paths of each index are in index order.
	/// </summary>
	public required IReadOnlyList<IReadOnlyList<CosmosCompositePath>> CompositeIndexes { get; init; }

	/// <summary>
	/// Gets the spatial indexes.
	/// </summary>
	public required IReadOnlyList<CosmosSpatialIndex> SpatialIndexes { get; init; }

	internal static CosmosIndexingPolicy From(Sdk.IndexingPolicy policy) =>
		new() {
			Mode = policy.IndexingMode switch {
				Sdk.IndexingMode.Lazy => Cirreum.Persistence.IndexingMode.Lazy,
				Sdk.IndexingMode.None => Cirreum.Persistence.IndexingMode.None,
				_ => Cirreum.Persistence.IndexingMode.Consistent
			},
			Automatic = policy.Automatic,
			IncludedPaths = [.. policy.IncludedPaths.Select(p => p.Path)],
			ExcludedPaths = [.. policy.ExcludedPaths.Select(p => p.Path)],
			CompositeIndexes = [
				.. policy.CompositeIndexes.Select(index => (IReadOnlyList<CosmosCompositePath>)[
					.. index.Select(p => new CosmosCompositePath(
						p.Path,
						p.Order == Sdk.CompositePathSortOrder.Descending
							? Cirreum.Persistence.CompositePathSortOrder.Descending
							: Cirreum.Persistence.CompositePathSortOrder.Ascending))])
			],
			SpatialIndexes = [
				.. policy.SpatialIndexes.Select(p => new CosmosSpatialIndex(
					p.Path,
					[.. p.SpatialTypes.Select(FromSdk)]))
			]
		};

	internal Sdk.IndexingPolicy ToIndexingPolicy() {

		var policy = new Sdk.IndexingPolicy {
			IndexingMode = this.Mode switch {
				Cirreum.Persistence.IndexingMode.Lazy => Sdk.IndexingMode.Lazy,
				Cirreum.Persistence.IndexingMode.None => Sdk.IndexingMode.None,
				_ => Sdk.IndexingMode.Consistent
			},
			Automatic = this.Automatic
		};

		foreach (var path in this.IncludedPaths) {
			policy.IncludedPaths.Add(new Sdk.IncludedPath { Path = path });
		}

		foreach (var path in this.ExcludedPaths) {
			policy.ExcludedPaths.Add(new Sdk.ExcludedPath { Path = path });
		}

		foreach (var index in this.CompositeIndexes) {
			var composite = new Collection<Sdk.CompositePath>();
			foreach (var path in index) {
				composite.Add(new Sdk.CompositePath {
					Path = path.Path,
					Order = path.Order == Cirreum.Persistence.CompositePathSortOrder.Descending
						? Sdk.CompositePathSortOrder.Descending
						: Sdk.CompositePathSortOrder.Ascending
				});
			}
			policy.CompositeIndexes.Add(composite);
		}

		foreach (var index in this.SpatialIndexes) {
			var spatial = new Sdk.SpatialPath { Path = index.Path };
			foreach (var type in index.Types) {
				spatial.SpatialTypes.Add(ToSdk(type));
			}
			policy.SpatialIndexes.Add(spatial);
		}

		return policy;

	}

	internal JsonObject ToArmResource() {

		var resource = new JsonObject {
			["indexingMode"] = this.Mode switch {
				Cirreum.Persistence.IndexingMode.Lazy => "lazy",
				Cirreum.Persistence.IndexingMode.None => "none",
				_ => "consistent"
			},
			["automatic"] = this.Automatic
		};

		if (this.IncludedPaths.Count > 0) {
			resource["includedPaths"] = ToPathObjects(this.IncludedPaths);
		}

		if (this.ExcludedPaths.Count > 0) {
			resource["excludedPaths"] = ToPathObjects(this.ExcludedPaths);
		}

		if (this.CompositeIndexes.Count > 0) {
			var indexes = new JsonArray();
			foreach (var index in this.CompositeIndexes) {
				var paths = new JsonArray();
				foreach (var path in index) {
					paths.Add(new JsonObject {
						["path"] = path.Path,
						["order"] = path.Order == Cirreum.Persistence.CompositePathSortOrder.Descending
							? "descending"
							: "ascending"
					});
				}
				indexes.Add(paths);
			}
			resource["compositeIndexes"] = indexes;
		}

		if (this.SpatialIndexes.Count > 0) {
			var indexes = new JsonArray();
			foreach (var index in this.SpatialIndexes) {
				var types = new JsonArray();
				foreach (var type in index.Types) {
					types.Add(type.ToString());
				}
				indexes.Add(new JsonObject {
					["path"] = index.Path,
					["types"] = types
				});
			}
			resource["spatialIndexes"] = indexes;
		}

		return resource;

	}

	private static JsonArray ToPathObjects(IReadOnlyList<string> paths) {
		var array = new JsonArray();
		foreach (var path in paths) {
			array.Add(new JsonObject { ["path"] = path });
		}
		return array;
	}

	private static Cirreum.Persistence.SpatialType FromSdk(Sdk.SpatialType type) =>
		type switch {
			Sdk.SpatialType.LineString => Cirreum.Persistence.SpatialType.LineString,
			Sdk.SpatialType.Polygon => Cirreum.Persistence.SpatialType.Polygon,
			Sdk.SpatialType.MultiPolygon => Cirreum.Persistence.SpatialType.MultiPolygon,
			_ => Cirreum.Persistence.SpatialType.Point
		};

	private static Sdk.SpatialType ToSdk(Cirreum.Persistence.SpatialType type) =>
		type switch {
			Cirreum.Persistence.SpatialType.LineString => Sdk.SpatialType.LineString,
			Cirreum.Persistence.SpatialType.Polygon => Sdk.SpatialType.Polygon,
			Cirreum.Persistence.SpatialType.MultiPolygon => Sdk.SpatialType.MultiPolygon,
			_ => Sdk.SpatialType.Point
		};

}
