namespace Cirreum.Persistence.Internal;

using Microsoft.Azure.Cosmos;

internal static class FeedIteratorExtensions {

	/// <summary>
	/// Reads pages until one holds an item or there are no more. Cosmos can return an empty page while
	/// more results remain, so one page does not decide that nothing matches.
	/// </summary>
	public static async Task<(bool Found, T? Item, double Charge)> ReadFirstAsync<T>(
		this FeedIterator<T> iterator,
		CancellationToken cancellationToken) {

		var charge = 0.0;
		while (iterator.HasMoreResults) {
			var page = await iterator.ReadNextAsync(cancellationToken).ConfigureAwait(false);
			charge += page.RequestCharge;
			foreach (var item in page) {
				return (true, item, charge);
			}
		}
		return (false, default, charge);

	}

}
