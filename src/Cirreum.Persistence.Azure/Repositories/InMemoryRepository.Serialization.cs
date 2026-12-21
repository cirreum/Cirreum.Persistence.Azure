namespace Cirreum.Persistence;

using System.Text.Json;
using System.Text.Json.Nodes;

// Serialized with System.Text.Json, as the Cosmos repository is, so [JsonPropertyName] and the
// "_etag" and "_ts" system properties read back the same way.
sealed partial class InMemoryRepository<TEntity> {

	private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

	private static string SerializeItem(
	   TEntity item,
	   string? etag = null,
	   long? ts = null) {

		ArgumentNullException.ThrowIfNull(item);

		var json = JsonSerializer.SerializeToNode(item, item.GetType(), SerializerOptions)!.AsObject();
		if (etag != null) {
			json["_etag"] = etag;
		}
		if (ts.HasValue) {
			json["_ts"] = ts.Value;
		}
		return json.ToJsonString(SerializerOptions);

	}

	internal TEntity DeserializeItem(string jsonItem) =>
		JsonSerializer.Deserialize<TEntity>(jsonItem, SerializerOptions)!;

	internal static TDeserializeTo DeserializeItem<TDeserializeTo>(string jsonItem) =>
		JsonSerializer.Deserialize<TDeserializeTo>(jsonItem, SerializerOptions)!;

}
