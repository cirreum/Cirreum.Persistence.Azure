namespace Cirreum.Persistence;

using Cirreum.Persistence.Internal.Resolvers;

/// <summary>
/// The time-to-live setting of a Cosmos container.
/// </summary>
public readonly record struct CosmosTimeToLive {

	private CosmosTimeToLive(CosmosTimeToLiveMode mode, int? defaultSeconds) {
		this.Mode = mode;
		this.DefaultSeconds = defaultSeconds;
	}

	/// <summary>
	/// Gets the setting for a container with time-to-live not enabled.
	/// </summary>
	public static CosmosTimeToLive Off => default;

	/// <summary>
	/// Gets the setting for a container with time-to-live enabled and no container default.
	/// </summary>
	public static CosmosTimeToLive Enabled { get; } = new(CosmosTimeToLiveMode.Enabled, null);

	/// <summary>
	/// Creates the setting for a container with time-to-live enabled and a container default.
	/// </summary>
	/// <param name="seconds">The container default, in seconds.</param>
	/// <exception cref="ArgumentOutOfRangeException">
	/// <paramref name="seconds"/> is less than one.
	/// </exception>
	public static CosmosTimeToLive EnabledWithDefault(int seconds) {
		ArgumentOutOfRangeException.ThrowIfNegativeOrZero(seconds);
		return new(CosmosTimeToLiveMode.EnabledWithDefault, seconds);
	}

	/// <summary>
	/// Gets whether time-to-live is enabled, and whether the container has a default.
	/// </summary>
	public CosmosTimeToLiveMode Mode { get; }

	/// <summary>
	/// Gets the container default, in seconds; <see langword="null"/> unless
	/// <see cref="Mode"/> is <see cref="CosmosTimeToLiveMode.EnabledWithDefault"/>.
	/// </summary>
	public int? DefaultSeconds { get; }

	/// <summary>
	/// The value Cosmos stores for this setting: no value, -1, or the default in seconds.
	/// </summary>
	internal int? ToContainerValue() =>
		this.Mode switch {
			CosmosTimeToLiveMode.Off => null,
			CosmosTimeToLiveMode.Enabled => DefaultTimeToLiveResolver.EnabledWithoutDefault,
			_ => this.DefaultSeconds
		};

	internal static CosmosTimeToLive FromContainerValue(int? value) =>
		value switch {
			null => Off,
			DefaultTimeToLiveResolver.EnabledWithoutDefault => Enabled,
			_ => EnabledWithDefault(value.Value)
		};

}
