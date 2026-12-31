using A5Soft.DAL.Core;
using A5Soft.DAL.Core.MicroOrm;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace A5Soft.DAL.SQLite.Test.Infrastructure
{
    /// <summary>
    /// Fetches a lookup from the database whenever it is needed.
    /// </summary>
    public sealed class ClientLookupResolver : ILookupResolver
    {
        public Task<IEnumerable<TLookup>> FetchLookupsAsync<TLookup>(IOrmService service, CancellationToken ct = default)
            where TLookup : class => throw new NotSupportedException();

        public Task<TLookup> FetchLookupAsync<TLookup>(IOrmService service, Guid id, CancellationToken ct = default)
            where TLookup : class => service.FetchEntityAsync<TLookup>(id, ct);

        public Task<TLookup> FetchLookupAsync<TLookup>(IOrmService service, uint id, CancellationToken ct = default)
            where TLookup : class => throw new NotSupportedException();

        public Task<TLookup> FetchLookupAsync<TLookup>(IOrmService service, ulong id, CancellationToken ct = default)
            where TLookup : class => throw new NotSupportedException();

        public Task<TLookup> FetchLookupAsync<TLookup>(IOrmService service, string id, CancellationToken ct = default)
            where TLookup : class => throw new NotSupportedException();
    }
}
