namespace Cirreum.Persistence;

/// <summary>
/// A spatial index on one path.
/// </summary>
/// <param name="Path">The property path.</param>
/// <param name="Types">The spatial types indexed at the path.</param>
public sealed record CosmosSpatialIndex(string Path, IReadOnlyList<Cirreum.Persistence.SpatialType> Types);
