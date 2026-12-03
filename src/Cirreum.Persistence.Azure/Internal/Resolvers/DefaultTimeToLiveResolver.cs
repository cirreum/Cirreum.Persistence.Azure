namespace Cirreum.Persistence.Internal.Resolvers;

internal static class DefaultTimeToLiveResolver {

	/// <summary>
	/// Time-to-live is enabled and entities expire only when they carry their own value.
	/// </summary>
	public const int EnabledWithoutDefault = -1;

	public static int? GetDefaultTimeToLive<TEntity>() where TEntity : IEntity =>
		GetDefaultTimeToLive(typeof(TEntity));

	/// <summary>
	/// Resolves the container default time-to-live, in seconds, for an entity type:
	/// the <see cref="DefaultTimeToLiveAttribute"/> value when declared; otherwise
	/// <see cref="EnabledWithoutDefault"/> for an <see cref="ITimeToLiveEntity"/>;
	/// otherwise <see langword="null"/> (time-to-live is not enabled).
	/// </summary>
	public static int? GetDefaultTimeToLive(Type itemType) {

		if (Attribute.GetCustomAttribute(itemType, typeof(DefaultTimeToLiveAttribute))
			is DefaultTimeToLiveAttribute attribute) {
			return (int)attribute.Value.TotalSeconds;
		}

		return typeof(ITimeToLiveEntity).IsAssignableFrom(itemType)
			? EnabledWithoutDefault
			: null;

	}

}
