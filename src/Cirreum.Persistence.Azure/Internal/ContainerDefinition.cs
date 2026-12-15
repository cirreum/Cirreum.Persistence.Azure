namespace Cirreum.Persistence.Internal;

using Cirreum.Persistence.Internal.Resolvers;
using Microsoft.Azure.Cosmos;

/// <summary>
/// The container settings an entity type declares, in a form that can be compared with the
/// settings another entity type declares for the same container.
/// </summary>
internal sealed record ContainerDefinition(
	string ContainerId,
	string PartitionKeyPath,
	string UniqueKeys,
	string IndexingPolicy,
	int? DefaultTimeToLive) {

	public static ContainerDefinition From(ContainerProperties properties) =>
		new(
			properties.Id,
			properties.PartitionKeyPath,
			DescribeUniqueKeys(properties.UniqueKeyPolicy),
			DescribeIndexingPolicy(properties.IndexingPolicy),
			properties.DefaultTimeToLive);

	/// <summary>
	/// Names the settings whose values differ from <paramref name="other"/>.
	/// </summary>
	public IReadOnlyList<string> DifferencesFrom(ContainerDefinition other) {

		List<string> differences = [];

		if (!string.Equals(this.PartitionKeyPath, other.PartitionKeyPath, StringComparison.Ordinal)) {
			differences.Add($"partition key path ('{this.PartitionKeyPath}' vs '{other.PartitionKeyPath}')");
		}

		if (!string.Equals(this.UniqueKeys, other.UniqueKeys, StringComparison.Ordinal)) {
			differences.Add($"unique keys ('{this.UniqueKeys}' vs '{other.UniqueKeys}')");
		}

		if (!string.Equals(this.IndexingPolicy, other.IndexingPolicy, StringComparison.Ordinal)) {
			differences.Add($"indexing policy ('{this.IndexingPolicy}' vs '{other.IndexingPolicy}')");
		}

		if (this.DefaultTimeToLive != other.DefaultTimeToLive) {
			differences.Add(
				$"time-to-live ({DescribeTimeToLive(this.DefaultTimeToLive)} vs {DescribeTimeToLive(other.DefaultTimeToLive)})");
		}

		return differences;

	}

	public static string DescribeTimeToLive(int? defaultTimeToLive) =>
		defaultTimeToLive switch {
			null => "off",
			DefaultTimeToLiveResolver.EnabledWithoutDefault => "on with no default",
			_ => $"on with a default of {defaultTimeToLive} seconds"
		};

	private static string DescribeUniqueKeys(UniqueKeyPolicy? policy) =>
		policy is null
			? ""
			: Join(policy.UniqueKeys.Select(key => Join(key.Paths, ",")), ";");

	private static string DescribeIndexingPolicy(IndexingPolicy? policy) {

		if (policy is null) {
			return "";
		}

		// A policy that does not state the root path includes it, so the default policy and
		// one that names the root path describe the same container.
		IEnumerable<string> includedPaths = policy.IncludedPaths.Select(p => p.Path);
		if (!IndexingPolicyResolver.StatesRootPath(policy)) {
			includedPaths = includedPaths.Append(IndexingPolicyResolver.RootPath);
		}

		var included = Join(includedPaths, ",");
		var excluded = Join(policy.ExcludedPaths.Select(p => p.Path), ",");

		// Order within a composite index is significant; order between indexes is not.
		var composite = Join(
			policy.CompositeIndexes.Select(index => string.Join(">", index.Select(p => $"{p.Path} {p.Order}"))),
			";");

		var spatial = Join(
			policy.SpatialIndexes.Select(p => $"{p.Path}:{Join(p.SpatialTypes.Select(t => t.ToString()), ",")}"),
			";");

		return $"mode={policy.IndexingMode}; automatic={policy.Automatic}; " +
			$"included=[{included}]; excluded=[{excluded}]; composite=[{composite}]; spatial=[{spatial}]";

	}

	private static string Join(IEnumerable<string> values, string separator) =>
		string.Join(separator, values.Order(StringComparer.Ordinal));

}
