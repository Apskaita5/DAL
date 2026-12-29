using A5Soft.DAL.Core.MicroOrm.Core;
using A5Soft.DAL.Core.MicroOrm.Fluent.Internal;
using System;
using System.Collections.Generic;
using System.Linq.Expressions;

namespace A5Soft.DAL.Core.MicroOrm.Fluent
{
    /// <summary>
    /// Describes a list of children, see <see cref="EntityMapBuilder{T}.Children{TChild}"/>. It is either saved with its parent
    /// (<see cref="ChildListMap{TParent, TChild}"/>) or loaded by one query for all the parents
    /// (<see cref="ChildListQueryMap{TParent, TChild, TKey}"/>).
    /// </summary>
    /// <typeparam name="T">a type of the business object that is described</typeparam>
    /// <typeparam name="TChild">a type of the children</typeparam>
    public sealed class ChildListMapBuilder<T, TChild> : EntityMapBuilder<T> where T : class where TChild : class
    {
        private readonly Expression<Func<T, IEnumerable<TChild>>> _property;
        private readonly List<(string ParentQueryToken, string QueryToken)> _queryTokens
            = new List<(string ParentQueryToken, string QueryToken)>();
        private Func<Action<T, List<TChild>>, IChildListQueryMap<T>> _queryMapFactory;
        private Func<TChild, bool> _isNew;
        private Func<TChild, bool> _isDirty;
        private Expression<Func<T, List<TChild>>> _deletedProperty;
        private FieldPersistenceType? _persistenceType;
        private int? _updateScope;


        internal ChildListMapBuilder(EntityMapSettings<T> settings, Expression<Func<T, IEnumerable<TChild>>> property)
            : base(settings)
        {
            _property = property ?? throw new ArgumentNullException(nameof(property));
        }


        /// <summary>
        /// Saves the children with their parent.
        /// </summary>
        /// <param name="isNew">a method to get a value indicating whether a child is new</param>
        /// <param name="isDirty">a method to get a value indicating whether a child has to be updated</param>
        public ChildListMapBuilder<T, TChild> SavedWithParent(Func<TChild, bool> isNew, Func<TChild, bool> isDirty)
        {
            _isNew = isNew ?? throw new ArgumentNullException(nameof(isNew));
            _isDirty = isDirty ?? throw new ArgumentNullException(nameof(isDirty));
            return this;
        }

        /// <summary>
        /// Sets the property with the deleted children.
        /// </summary>
        /// <param name="deletedProperty">property getter expression</param>
        public ChildListMapBuilder<T, TChild> DeletedIn(Expression<Func<T, List<TChild>>> deletedProperty)
        {
            _deletedProperty = deletedProperty ?? throw new ArgumentNullException(nameof(deletedProperty));
            return this;
        }

        /// <summary>
        /// Sets how the children of a query find their parent.
        /// </summary>
        /// <typeparam name="TKey">a type of the parent key, e.g. Guid</typeparam>
        /// <param name="parentKeyName">a name of the query result column that contains the parent key</param>
        /// <param name="parentKeyGetter">a method to get the key of a parent; if it is null, the list is empty</param>
        public ChildListMapBuilder<T, TChild> WithParentKey<TKey>(string parentKeyName, Func<T, TKey> parentKeyGetter)
        {
            _queryMapFactory = setter => new ChildListQueryMap<T, TChild, TKey>(parentKeyName, parentKeyGetter, setter,
                _queryTokens.ToArray());
            return this;
        }

        /// <summary>
        /// Sets the query of the children for the main query of the parents.
        /// </summary>
        /// <param name="queryToken">a token of the query that returns the children of all the parents</param>
        public ChildListMapBuilder<T, TChild> FromQuery(string queryToken)
        {
            _queryTokens.Add((null, queryToken ?? throw new ArgumentNullException(nameof(queryToken))));
            return this;
        }

        /// <summary>
        /// Sets the query of the children for a custom query of the parents.
        /// </summary>
        /// <param name="parentQueryToken">a token of the query that returns the parents; null for the main query</param>
        /// <param name="queryToken">a token of the query that returns the children of all the parents; null if the
        /// parents of this query have no children on purpose, i.e. the property keeps its initial value</param>
        public ChildListMapBuilder<T, TChild> FromQuery(string parentQueryToken, string queryToken)
        {
            _queryTokens.Add((parentQueryToken, queryToken));
            return this;
        }

        /// <summary>
        /// Sets when the children are loaded and saved; CRUD by default.
        /// </summary>
        /// <param name="persistenceType">type of the field persistence</param>
        public ChildListMapBuilder<T, TChild> WithPersistence(FieldPersistenceType persistenceType)
        {
            _persistenceType = persistenceType;
            return this;
        }

        /// <summary>
        /// Only updates the children if this scope is updated.
        /// </summary>
        /// <param name="updateScope">an update scope, i.e. an enum of the application</param>
        public ChildListMapBuilder<T, TChild> InUpdateScope(int updateScope)
        {
            _updateScope = updateScope;
            return this;
        }


        internal void CreateMap(EntityMaps<T> maps)
        {
            var propInfo = _property.GetPropInfo();
            var setter = ColumnLoader.CompileSetter<T, List<TChild>>(propInfo);

            if ((null == _isNew) == (null == _queryMapFactory) || (null == _queryMapFactory) != (_queryTokens.Count < 1))
                throw new InvalidOperationException($"{typeof(T).Name}.{propInfo.Name} needs either SavedWithParent"
                    + " or WithParentKey and FromQuery.");

            if (null != _queryMapFactory)
            {
                maps.ChildListQueries.Add(_queryMapFactory(setter));
            }
            else
            {
                // before the children, because a new child could be the same as a deleted one
                if (null != _deletedProperty)
                {
                    var deletedPropName = _deletedProperty.GetPropInfo().Name;
                    maps.Children.Add(new DeletedChildListMap<T, TChild>(deletedPropName, _deletedProperty.Compile(),
                        _updateScope));
                    maps.OtherProperties.Add(deletedPropName);
                }

                var getter = Expression.Lambda<Func<T, List<TChild>>>(
                    Expression.Convert(_property.Body, typeof(List<TChild>)), _property.Parameters).Compile();
                maps.Children.Add(new ChildListMap<T, TChild>(propInfo.Name, getter, setter, _isNew, _isDirty,
                    _persistenceType ?? FieldPersistenceType.CRUD, _updateScope));
            }

            maps.OtherProperties.Add(propInfo.Name);
        }
    }
}
