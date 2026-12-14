namespace Cirreum.Persistence.Internal;

using System.Collections.Concurrent;

/// <summary>
/// Records the container settings declared by the first entity type resolved for each
/// container, and rejects a later entity type that declares different settings for it.
/// </summary>
internal sealed class ContainerDefinitionRegistry {

	public static ContainerDefinitionRegistry Shared { get; } = new();

	private readonly ConcurrentDictionary<(string ServiceKey, string ContainerId), (Type EntityType, ContainerDefinition Definition)> _declared = new();

	/// <exception cref="InvalidOperationException">
	/// Another entity type already declared different settings for the same container.
	/// </exception>
	public void EnsureAgreement(string serviceKey, Type entityType, ContainerDefinition definition) {

		var first = this._declared.GetOrAdd(
			(serviceKey, definition.ContainerId),
			_ => (entityType, definition));

		if (first.EntityType == entityType) {
			return;
		}

		var differences = definition.DifferencesFrom(first.Definition);
		if (differences.Count == 0) {
			return;
		}

		throw new InvalidOperationException(
			DescribeConflict(entityType, first.EntityType, definition.ContainerId, serviceKey, differences));

	}

	public static string DescribeConflict(
		Type entityType,
		Type firstEntityType,
		string containerId,
		string? serviceKey,
		IReadOnlyList<string> differences) {

		var scope = serviceKey is null ? "" : $" (service key '{serviceKey}')";

		return
			$"Entities '{entityType.FullName}' and '{firstEntityType.FullName}' both use container " +
			$"'{containerId}'{scope} but declare different container settings: " +
			$"{string.Join("; ", differences)}. A container has one set of settings, applied when it is created. " +
			"Declare them once, for example on a shared base record that both entities derive from.";

	}

}
