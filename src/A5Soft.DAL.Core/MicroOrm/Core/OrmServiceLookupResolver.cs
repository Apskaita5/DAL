using System;
using System.Threading;
using System.Threading.Tasks;

namespace A5Soft.DAL.Core.MicroOrm.Core
{
    /// <summary>
    /// Wrapper for <see cref="ILookupResolver"/> and <see cref="IOrmService"/> to simplify calls.
    /// </summary>
    /// <remarks>The lookups are fetched outside of the current transaction, i.e. on another connection, because the resolver
    /// caches them, i.e. should not see changes that could be rolled back.</remarks>
    public class OrmServiceLookupResolver
    {
        private readonly IOrmService _service;
        private readonly ILookupResolver _resolver;

        public OrmServiceLookupResolver(IOrmService service, ILookupResolver resolver)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _resolver = resolver;
        }


        public async Task<TLookup> FetchLookupAsync<TLookup>(uint? id, CancellationToken ct = default)
            where TLookup : class
        {
            if (null == _resolver) throw new InvalidOperationException("Lookup resolver is not injected.");

            if (!id.HasValue) return null;

            return await _service.Agent.FetchOutsideTransactionAsync(
                () => _resolver.FetchLookupAsync<TLookup>(_service, id.Value, ct))
                .ConfigureAwait(false);
        }

        public async Task<TLookup> FetchLookupAsync<TLookup>(ulong? id, CancellationToken ct = default)
            where TLookup : class
        {
            if (null == _resolver) throw new InvalidOperationException("Lookup resolver is not injected.");

            if (!id.HasValue) return null;

            return await _service.Agent.FetchOutsideTransactionAsync(
                () => _resolver.FetchLookupAsync<TLookup>(_service, id.Value, ct))
                .ConfigureAwait(false);
        }

        public async Task<TLookup> FetchLookupAsync<TLookup>(Guid? id, CancellationToken ct = default)
            where TLookup : class
        {
            if (null == _resolver) throw new InvalidOperationException("Lookup resolver is not injected.");

            if (!id.HasValue) return null;

            return await _service.Agent.FetchOutsideTransactionAsync(
                () => _resolver.FetchLookupAsync<TLookup>(_service, id.Value, ct))
                .ConfigureAwait(false);
        }

        public async Task<TLookup> FetchLookupAsync<TLookup>(string id, CancellationToken ct = default)
            where TLookup : class
        {
            if (null == _resolver) throw new InvalidOperationException("Lookup resolver is not injected.");

            if (string.IsNullOrWhiteSpace(id)) return null;

            return await _service.Agent.FetchOutsideTransactionAsync(
                () => _resolver.FetchLookupAsync<TLookup>(_service, id, ct))
                .ConfigureAwait(false);
        }
    }
}
