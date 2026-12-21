namespace Cirreum.Persistence.Internal.Resolvers;

using Microsoft.Azure.Cosmos;
using System.Reflection;
using System.Text.Json;

internal static class UniqueKeyPolicyResolver {

	static readonly Type ukAttributeType = typeof(UniqueKeyAttribute);

	public static UniqueKeyPolicy? GetUniqueKeyPolicy<TEntity>(JsonNamingPolicy? namingPolicy = null) where TEntity : IEntity =>
		GetUniqueKeyPolicy(typeof(TEntity), namingPolicy);

	public static UniqueKeyPolicy? GetUniqueKeyPolicy(Type itemType, JsonNamingPolicy? namingPolicy = null) {

		namingPolicy ??= JsonNamingPolicy.CamelCase;

		var keyNameToPathsMap = new Dictionary<string, List<string>>();

		// A property can carry several keys, so every attribute is read.
		foreach ((var uniqueKey, var property) in itemType.GetProperties()
					 .Where(x => Attribute.IsDefined(x, ukAttributeType))
					 .SelectMany(x => x.GetCustomAttributes<UniqueKeyAttribute>().Select(a => (a, x)))) {

			// A key with no explicit path uses the stored property name, resolved the same
			// way as the indexing paths.
			var propertyValue =
				uniqueKey.PropertyPath ?? $"/{IndexingPolicyResolver.ResolvePropertyName(property, namingPolicy)}";


			if (keyNameToPathsMap.TryGetValue(uniqueKey.KeyName, out var value)
				&& value is not null) {
				value.Add(propertyValue);
				continue;
			}

			keyNameToPathsMap[uniqueKey.KeyName] = [propertyValue];

		}

		if (keyNameToPathsMap.Count == 0) {
			return null;
		}

		var policy = new UniqueKeyPolicy();

		foreach (var keyNameToPaths in keyNameToPathsMap) {

			var key = new UniqueKey();

			foreach (var path in keyNameToPaths.Value) {
				key.Paths.Add(path);
			}

			policy.UniqueKeys.Add(key);

		}

		return policy;

	}

}