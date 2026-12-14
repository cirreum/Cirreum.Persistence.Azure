namespace Cirreum.Persistence.Internal;

using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Resolves the name a member is stored under in a document. Every operation that names a
/// stored property (queries, patch paths, index and unique-key paths) resolves it here.
/// </summary>
internal static class StoredPropertyName {

	/// <returns>
	/// The <see cref="JsonPropertyNameAttribute"/> name when present; otherwise the member
	/// name converted by <paramref name="namingPolicy"/>. <see langword="null"/> for an extension-data member, which has no name of its own.
	/// </returns>
	public static string? Resolve(MemberInfo member, JsonNamingPolicy namingPolicy) {

		if (member.GetCustomAttribute<JsonExtensionDataAttribute>(inherit: true) is not null) {
			return null;
		}

		if (member.GetCustomAttribute<JsonPropertyNameAttribute>(inherit: true) is { } attribute) {
			return attribute.Name;
		}

		return namingPolicy.ConvertName(member.Name);

	}

	/// <summary>
	/// Determines whether <paramref name="member"/> is never written to a document.
	/// </summary>
	public static bool IsNeverStored(MemberInfo member) =>
		member.GetCustomAttribute<JsonIgnoreAttribute>(inherit: true)
			is { Condition: JsonIgnoreCondition.Always };

	/// <summary>
	/// Resolves the stored name of the property named <paramref name="propertyName"/> on
	/// <paramref name="entityType"/>.
	/// </summary>
	public static string Resolve(Type entityType, string propertyName, JsonNamingPolicy namingPolicy) =>
		entityType.GetProperty(propertyName) is { } property
			? Resolve(property, namingPolicy) ?? namingPolicy.ConvertName(propertyName)
			: namingPolicy.ConvertName(propertyName);

}
