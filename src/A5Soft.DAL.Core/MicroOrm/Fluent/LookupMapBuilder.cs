using A5Soft.DAL.Core.MicroOrm.Core;
using A5Soft.DAL.Core.MicroOrm.Fluent.Internal;
using System;

namespace A5Soft.DAL.Core.MicroOrm.Fluent
{
    /// <summary>
    /// Describes a map of a lookup, see <see cref="EntityMapBuilder{T}.Lookup{TLookup}"/>.
    /// </summary>
    /// <typeparam name="T">a type of the business object that is described</typeparam>
    public sealed class LookupMapBuilder<T> : EntityMapBuilder<T> where T : class
    {
        private readonly Func<string, FieldPersistenceType, int?, OrmLookupFieldMapBase<T>> _mapFactory;
        private string _dbFieldName = string.Empty;
        private FieldPersistenceType? _persistenceType;
        private int? _updateScope;
        private bool _required;
        private string _alias;


        internal LookupMapBuilder(EntityMapSettings<T> settings,
            Func<string, FieldPersistenceType, int?, OrmLookupFieldMapBase<T>> mapFactory) : base(settings)
        {
            _mapFactory = mapFactory;
        }


        /// <summary>
        /// Sets the database column. Without it the lookup is only loaded from a query.
        /// </summary>
        /// <param name="dbFieldName">a name of the database field</param>
        public LookupMapBuilder<T> ForDatabaseColumn(string dbFieldName)
        {
            // otherwise the lookup would silently never be saved
            if (dbFieldName.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(dbFieldName),
                $"A lookup of {typeof(T).Name} needs a name of the database field.");

            _dbFieldName = dbFieldName;
            return this;
        }

        /// <summary>
        /// Sets the name of the query result column if it is not the name of the property.
        /// </summary>
        /// <param name="alias">an alias of the column</param>
        public LookupMapBuilder<T> WithAlias(string alias)
        {
            if (alias.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(alias));

            _alias = alias.Trim();
            return this;
        }

        /// <summary>
        /// Sets when the lookup is loaded and saved. By default it is always loaded, and saved if it has a database column.
        /// </summary>
        /// <param name="persistenceType">type of the field persistence</param>
        public LookupMapBuilder<T> WithPersistence(FieldPersistenceType persistenceType)
        {
            _persistenceType = persistenceType;
            return this;
        }

        /// <summary>
        /// Only updates the lookup if this scope is updated.
        /// </summary>
        /// <param name="updateScope">an update scope, i.e. an enum of the application</param>
        public LookupMapBuilder<T> InUpdateScope(int updateScope)
        {
            _updateScope = updateScope;
            return this;
        }

        /// <summary>
        /// A NULL is an error, both when the lookup is loaded and when it is saved.
        /// </summary>
        public LookupMapBuilder<T> Required()
        {
            _required = true;
            return this;
        }


        internal void CreateMap(EntityMaps<T> maps)
        {
            var result = _mapFactory(_dbFieldName, _persistenceType
                ?? (_dbFieldName.IsNullOrWhiteSpace() ? FieldPersistenceType.Read : FieldPersistenceType.CRUD), _updateScope);

            result.Required = _required;
            if (null != _alias) result.Alias = _alias;
            maps.LookupFields.Add(result);
        }
    }
}
