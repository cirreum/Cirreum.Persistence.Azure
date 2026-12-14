namespace Cirreum.Persistence;

/// <summary>
/// One path of a composite index.
/// </summary>
/// <param name="Path">The property path.</param>
/// <param name="Order">The sort order of the path within the index.</param>
public sealed record CosmosCompositePath(string Path, Cirreum.Persistence.CompositePathSortOrder Order);
