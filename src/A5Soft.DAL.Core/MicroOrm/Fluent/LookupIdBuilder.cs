using A5Soft.DAL.Core.MicroOrm.Core;
using A5Soft.DAL.Core.MicroOrm.Fluent.Internal;
using System;
using System.Linq.Expressions;

namespace A5Soft.DAL.Core.MicroOrm.Fluent
{
    /// <summary>
    /// The first part of a lookup, see <see cref="EntityMapBuilder{T}.Lookup{TLookup}"/>. The type of the id selects
    /// the field map, therefore the chain can only go on with WithId.
    /// </summary>
    /// <typeparam name="T">a type of the business object that is described</typeparam>
    /// <typeparam name="TLookup">a type of the lookup</typeparam>
    public sealed class LookupIdBuilder<T, TLookup> where T : class where TLookup : class
    {
        private readonly EntityMapSettings<T> _settings;
        private readonly string _propName;
        private readonly Action<T, TLookup> _setter;


        internal LookupIdBuilder(EntityMapSettings<T> settings, Expression<Func<T, TLookup>> property)
        {
            var propInfo = property.GetPropInfo();

            _settings = settings;
            _propName = propInfo.Name;
            _setter = ColumnLoader.CompileSetter<T, TLookup>(propInfo);
        }


        /// <summary>
        /// Sets a method that gets an id of the lookup, see <see cref="LookupFieldMapGuid{TEntity, TLookup}"/>.
        /// </summary>
        /// <param name="idGetter">a method to get an id of the current lookup, e.g. x => x.Court?.Id</param>
        public LookupMapBuilder<T> WithId(Func<T, Guid?> idGetter)
        {
            if (null == idGetter) throw new ArgumentNullException(nameof(idGetter));

            return AddMap((column, persistenceType, updateScope) => new LookupFieldMapGuid<T, TLookup>(column,
                _propName, _setter, idGetter, persistenceType, updateScope));
        }

        /// <summary>
        /// Sets a method that gets an id of the lookup, see <see cref="LookupFieldMapUInt32{TEntity, TLookup}"/>.
        /// </summary>
        /// <param name="idGetter">a method to get an id of the current lookup, e.g. x => x.Court?.Id</param>
        public LookupMapBuilder<T> WithId(Func<T, uint?> idGetter)
        {
            if (null == idGetter) throw new ArgumentNullException(nameof(idGetter));

            return AddMap((column, persistenceType, updateScope) => new LookupFieldMapUInt32<T, TLookup>(column,
                _propName, _setter, idGetter, persistenceType, updateScope));
        }

        /// <summary>
        /// Sets a method that gets an id of the lookup, see <see cref="LookupFieldMapUInt64{TEntity, TLookup}"/>.
        /// </summary>
        /// <param name="idGetter">a method to get an id of the current lookup, e.g. x => x.Court?.Id</param>
        public LookupMapBuilder<T> WithId(Func<T, ulong?> idGetter)
        {
            if (null == idGetter) throw new ArgumentNullException(nameof(idGetter));

            return AddMap((column, persistenceType, updateScope) => new LookupFieldMapUInt64<T, TLookup>(column,
                _propName, _setter, idGetter, persistenceType, updateScope));
        }

        /// <summary>
        /// Sets a method that gets an id of the lookup, see <see cref="LookupFieldMapString{TEntity, TLookup}"/>.
        /// </summary>
        /// <param name="idGetter">a method to get an id of the current lookup, e.g. x => x.Court?.Id</param>
        public LookupMapBuilder<T> WithId(Func<T, string> idGetter)
        {
            if (null == idGetter) throw new ArgumentNullException(nameof(idGetter));

            return AddMap((column, persistenceType, updateScope) => new LookupFieldMapString<T, TLookup>(column,
                _propName, _setter, idGetter, persistenceType, updateScope));
        }

        private LookupMapBuilder<T> AddMap(Func<string, FieldPersistenceType, int?, OrmLookupFieldMapBase<T>> mapFactory)
        {
            var result = new LookupMapBuilder<T>(_settings, mapFactory);
            _settings.Parts.Add(result.CreateMap);
            return result;
        }
    }
}
