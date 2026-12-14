namespace Cirreum.Persistence.Internal;

using Azure.Core.Serialization;
using Microsoft.Azure.Cosmos;
using System.IO;
using System.Reflection;
using System.Text.Json;

/// <summary>
/// Serializes documents with System.Text.Json and names members for LINQ translation by the
/// same rules, so a query refers to a property by the name it is stored under.
/// </summary>
internal class CosmosSystemTextJsonSerializer(JsonSerializerOptions jsonSerializerOptions) : CosmosLinqSerializer {

	private readonly JsonObjectSerializer systemTextJsonSerializer = new JsonObjectSerializer(jsonSerializerOptions);

	public override T FromStream<T>(Stream stream) {

		using (stream) {

			if (stream.CanSeek && stream.Length == 0) {
				return default!;
			}

			if (typeof(Stream).IsAssignableFrom(typeof(T))) {
				return (T)(object)stream;
			}

			return (T)this.systemTextJsonSerializer.Deserialize(stream, typeof(T), default)!;

		}

	}

	public override Stream ToStream<T>(T input) {
		var streamPayload = new MemoryStream();
		this.systemTextJsonSerializer.Serialize(streamPayload, input, typeof(T), default);
		streamPayload.Position = 0;
		return streamPayload;
	}

	/// <exception cref="InvalidOperationException">
	/// <paramref name="memberInfo"/> is never stored, so a query cannot refer to it.
	/// </exception>
	public override string? SerializeMemberName(MemberInfo memberInfo) {

		// A query on a member that is never stored matches nothing. Reject it.
		if (StoredPropertyName.IsNeverStored(memberInfo)) {
			var hint = memberInfo.Name == nameof(IAuditableEntity.ModifiedOn)
				&& typeof(IAuditableEntity).IsAssignableFrom(memberInfo.DeclaringType)
					? $" Query {nameof(IAuditableEntity.ModifiedOnRaw)} (Unix time in seconds) instead."
					: "";
			throw new InvalidOperationException(
				$"'{memberInfo.DeclaringType?.Name}.{memberInfo.Name}' is not stored in the document " +
				$"([JsonIgnore]) and cannot be used in a query.{hint}");
		}

		return StoredPropertyName.Resolve(memberInfo, jsonSerializerOptions.PropertyNamingPolicy ?? AsWritten);

	}

	private static readonly JsonNamingPolicy AsWritten = new AsWrittenNamingPolicy();

	private sealed class AsWrittenNamingPolicy : JsonNamingPolicy {
		public override string ConvertName(string name) => name;
	}

}