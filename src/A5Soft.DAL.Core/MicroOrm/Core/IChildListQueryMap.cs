using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace A5Soft.DAL.Core.MicroOrm.Core
{
    /// <summary>
    /// An interface for child lists that are loaded for all the parents by one query.
    /// </summary>
    /// <typeparam name="TParent">a type of parent entity</typeparam>
    public interface IChildListQueryMap<TParent> where TParent : class
    {
        /// <summary>
        /// Loads the child lists of all the parents.
        /// </summary>
        /// <param name="parents">parent instances to load the child lists for</param>
        /// <param name="parentQueryToken">a token of the custom query that fetched the parents; null for the main query</param>
        /// <param name="parameters">parameters of the query that fetched the parents (if any)</param>
        /// <param name="service">a MicroOrm service instance to use for loading child data</param>
        /// <param name="ct">a cancellation token</param>
        Task LoadChildListsAsync(List<TParent> parents, string parentQueryToken, SqlParam[] parameters,
            IOrmService service, CancellationToken ct);
    }
}
