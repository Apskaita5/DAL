using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace A5Soft.DAL.Core.MicroOrm
{
    /// <summary>
    /// A lookup service for ORM sevice injection.
    /// </summary>
    /// <remarks>
    /// <para>If FetchLookupAsync returns null for an id that exists, e.g. because the cache is not up to date, the property
    /// becomes null and is saved as NULL the next time, i.e. the reference is lost. Therefore fetch the list from
    /// the database again before returning null, and make the lookups that cannot be null Required.</para>
    /// <para>The ORM calls FetchLookupAsync while it reads the rows of the object, i.e. while it holds a connection.
    /// If the lookups are not cached, the service uses another connection, and the connection pool is limited. Therefore
    /// an implementation should lock per lookup type (only one caller fetches the list, the others wait and then use
    /// the cache) and limit the number of all the fetches at once, e.g. to 3, by SemaphoreSlim. Take the lock of the type
    /// first. If the map of a lookup has lookups itself, their fetch should not count, otherwise the outer fetches could take
    /// all the places and wait forever. Lookups that refer to each other, or to their own type, would also wait forever:
    /// map the id instead. Always wait with a timeout.</para>
    /// <para>The callers that wait still hold their connections, i.e. the pool should be larger than the number of objects
    /// that are loaded at once, see the remarks of MySqlAgent. It is best to fetch the lists before they are needed,
    /// e.g. when the app starts.</para>
    /// <para>The fetches do not take part in the current transaction, i.e. they only see committed data. Clear the cache
    /// after the transaction is committed, not within it, and do not let a fetch that has started before that cache
    /// its old list. An object with a new lookup can only be loaded after that.</para>
    /// <para>The ORM does not pass the cancellation token of its caller, because a list is fetched for everybody who waits
    /// for it.</para>
    /// </remarks>
    public interface ILookupResolver
    {
        /// <summary>
        /// Fetches a lookups of type <typeparamref name="TLookup"/>.
        /// </summary>
        /// <param name="service">ORM service to use for fetching lookup list</param>
        /// <param name="ct">cancellation token (if any)</param>
        /// <returns>lookups of type <typeparamref name="TLookup"/></returns>
        Task<IEnumerable<TLookup>> FetchLookupsAsync<TLookup>(IOrmService service, CancellationToken ct = default)
            where TLookup : class;

        /// <summary>
        /// Fetches a lookup instance (of type TLookup), which is identified by the id from the database.
        /// </summary>
        /// <param name="service">ORM service to use for fetching lookup list</param>
        /// <param name="id">identifier of the lookup to fetch</param>
        /// <param name="ct">An optional CancellationToken</param>
        /// <typeparam name="TLookup">The type of lookup to fetch, which must be a class</typeparam>
        /// <returns>a lookup identified by <paramref name="id"/> or null if no such lookup</returns>
        Task<TLookup> FetchLookupAsync<TLookup>(IOrmService service, Guid id, CancellationToken ct = default)
                    where TLookup : class;

        /// <summary>
        /// Fetches a lookup instance (of type TLookup), which is identified by the id from the database.
        /// </summary>
        /// <param name="service">ORM service to use for fetching lookup list</param>
        /// <param name="id">identifier of the lookup to fetch</param>
        /// <param name="ct">An optional CancellationToken</param>
        /// <typeparam name="TLookup">The type of lookup to fetch, which must be a class</typeparam>
        /// <returns>a lookup identified by <paramref name="id"/> or null if no such lookup</returns>
        Task<TLookup> FetchLookupAsync<TLookup>(IOrmService service, uint id, CancellationToken ct = default)
            where TLookup : class;

        /// <summary>
        /// Fetches a lookup instance (of type TLookup), which is identified by the id from the database.
        /// </summary>
        /// <param name="service">ORM service to use for fetching lookup list</param>
        /// <param name="id">identifier of the lookup to fetch</param>
        /// <param name="ct">An optional CancellationToken</param>
        /// <typeparam name="TLookup">The type of lookup to fetch, which must be a class</typeparam>
        /// <returns>a lookup identified by <paramref name="id"/> or null if no such lookup</returns>
        Task<TLookup> FetchLookupAsync<TLookup>(IOrmService service, ulong id, CancellationToken ct = default)
            where TLookup : class;

        /// <summary>
        /// Fetches a lookup instance (of type TLookup), which is identified by the id from the database.
        /// </summary>
        /// <param name="service">ORM service to use for fetching lookup list</param>
        /// <param name="id">identifier of the lookup to fetch</param>
        /// <param name="ct">An optional CancellationToken</param>
        /// <typeparam name="TLookup">The type of lookup to fetch, which must be a class</typeparam>
        /// <returns>a lookup identified by <paramref name="id"/> or null if no such lookup</returns>
        Task<TLookup> FetchLookupAsync<TLookup>(IOrmService service, string id, CancellationToken ct = default)
            where TLookup : class;
    }
}
