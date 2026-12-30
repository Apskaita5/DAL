using A5Soft.DAL.Core.MicroOrm.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace A5Soft.DAL.Core.MicroOrm
{
    /// <summary>
    /// represents a child list that is loaded for all the parents by one query, whereas <see cref="ChildListMap{TParent, TChild}"/>
    /// needs a query per parent; it is used by <see cref="IOrmService.QueryAsync{T}"/>,
    /// <see cref="IOrmService.FetchAllEntitiesAsync{T}"/> and (if the query is in the pairs)
    /// <see cref="IOrmService.CustomQueryAsync{T}"/>; the children are never saved;
    /// should be added to a business type as a static field
    /// </summary>
    /// <typeparam name="TParent">type of parent class</typeparam>
    /// <typeparam name="TChild">type of child class</typeparam>
    /// <typeparam name="TKey">type of the parent key, e.g. Guid</typeparam>
    public sealed class ChildListQueryMap<TParent, TChild, TKey> : IChildListQueryMap<TParent>
        where TParent : class where TChild : class
    {
        private readonly (string ParentQueryToken, string QueryToken)[] _queryTokens;
        private readonly string _parentKeyName;
        private readonly Func<TParent, TKey> _parentKeyGetter;
        private readonly Action<TParent, List<TChild>> _valueSetter;


        /// <summary>
        /// Creates a new instance of child list map.
        /// </summary>
        /// <param name="queryToken">a token of the query that returns the children of all the parents;
        /// it gets the same parameters as the query of the parents</param>
        /// <param name="parentKeyName">a name of the query result column that contains the parent key;
        /// the column does not have to be mapped by the child</param>
        /// <param name="parentKeyGetter">a method to get the key of a parent; if it is null, the list is empty</param>
        /// <param name="valueSetter">a method to set the child list of a parent</param>
        public ChildListQueryMap(string queryToken, string parentKeyName, Func<TParent, TKey> parentKeyGetter,
            Action<TParent, List<TChild>> valueSetter)
            : this(parentKeyName, parentKeyGetter, valueSetter,
                (null, queryToken ?? throw new ArgumentNullException(nameof(queryToken))))
        { }

        /// <summary>
        /// Creates a new instance of child list map for a class that is loaded by several queries.
        /// </summary>
        /// <param name="parentKeyName">a name of the query result column that contains the parent key;
        /// the column does not have to be mapped by the child</param>
        /// <param name="parentKeyGetter">a method to get the key of a parent; if it is null, the list is empty</param>
        /// <param name="valueSetter">a method to set the child list of a parent</param>
        /// <param name="queryTokens">pairs of a query of the parents and the query of their children, which gets
        /// the same parameters; null instead of the first token for the main query; null instead of the second token
        /// for a query without children, i.e. the property keeps its initial value</param>
        public ChildListQueryMap(string parentKeyName, Func<TParent, TKey> parentKeyGetter,
            Action<TParent, List<TChild>> valueSetter, params (string ParentQueryToken, string QueryToken)[] queryTokens)
        {
            if (parentKeyName.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(parentKeyName));
            if (null == queryTokens || queryTokens.Length < 1 ||
                queryTokens.Any(t => null != t.QueryToken && t.QueryToken.IsNullOrWhiteSpace()))
                throw new ArgumentNullException(nameof(queryTokens));
            if (queryTokens.GroupBy(t => t.ParentQueryToken)
                .Any(g => g.Count() > 1)) throw new ArgumentException(
                "There are two queries of children for the same query of parents.", nameof(queryTokens));

            _queryTokens = queryTokens;
            _parentKeyName = parentKeyName;
            _parentKeyGetter = parentKeyGetter ?? throw new ArgumentNullException(nameof(parentKeyGetter));
            _valueSetter = valueSetter ?? throw new ArgumentNullException(nameof(valueSetter));
        }


        /// <inheritdoc cref="IChildListQueryMap{TParent}.LoadChildListsAsync"/>
        public async Task LoadChildListsAsync(List<TParent> parents, string parentQueryToken, SqlParam[] parameters,
            IOrmService service, CancellationToken ct)
        {
            if (null == parents) throw new ArgumentNullException(nameof(parents));
            if (null == service) throw new ArgumentNullException(nameof(service));

            // the query of the parents is not in the pairs; checked first, so that it does not depend on the data
            if (!_queryTokens.Any(t => t.ParentQueryToken == parentQueryToken)) throw new InvalidOperationException(
                $"Unknown parent query token {parentQueryToken ?? "(main query)"} for child list of {typeof(TChild).FullName}.");

            var queryToken = _queryTokens.First(t => t.ParentQueryToken == parentQueryToken).QueryToken;

            // nothing to load for, or no children on purpose
            if (parents.Count < 1 || null == queryToken) return;

            var children = await service.QueryChildrenAsync<TChild, TKey>(queryToken, _parentKeyName, parameters, ct)
                .ConfigureAwait(false);

            foreach (var parent in parents)
            {
                var parentKey = _parentKeyGetter(parent);

                if (null != parentKey && children.TryGetValue(parentKey, out var childList))
                    _valueSetter(parent, childList);
                else
                    _valueSetter(parent, new List<TChild>());
            }
        }
    }
}
