namespace Cirreum.Persistence;

/// <summary>
/// Specifies whether time-to-live is enabled on a Cosmos container.
/// </summary>
public enum CosmosTimeToLiveMode {

	/// <summary>
	/// Time-to-live is not enabled. Items do not expire.
	/// </summary>
	Off,

	/// <summary>
	/// Time-to-live is enabled with no container default. Only items that carry their own
	/// time-to-live expire.
	/// </summary>
	Enabled,

	/// <summary>
	/// Time-to-live is enabled with a container default, applied to items that carry no
	/// time-to-live of their own.
	/// </summary>
	EnabledWithDefault

}
