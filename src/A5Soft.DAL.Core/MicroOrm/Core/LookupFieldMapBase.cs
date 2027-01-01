using System;
using System.Threading.Tasks;

namespace A5Soft.DAL.Core.MicroOrm.Core
{
    /// <summary>
    /// Loads and saves a lookup; the concrete maps only know how to fetch a lookup by an id of their type.
    /// </summary>
    /// <typeparam name="TEntity">type of the entity that the field belongs to</typeparam>
    /// <typeparam name="TLookup">type of the lookup for the field</typeparam>
    /// <typeparam name="TId">type of the lookup id, i.e. a type that can be null</typeparam>
    public abstract class LookupFieldMapBase<TEntity, TLookup, TId> : OrmLookupFieldMapBase<TEntity>
        where TEntity : class
        where TLookup : class
    {
        private readonly Func<TEntity, TId> _idGetter;
        private readonly Action<TEntity, TLookup> _valueSetter;


        /// <summary>
        /// create a new description how a business object property (field) is persisted in a database;
        /// </summary>
        /// <param name="dbFieldName">a name of the database table field that the lookup id is persisted in</param>
        /// <param name="propName">a name of the the property that the lookup is managed by</param>
        /// <param name="valueSetter">a method to set the lookup</param>
        /// <param name="idGetter">a method to get an id of the current lookup (null if the lookup is not saved)</param>
        /// <param name="persistenceType">a value indicating how the lookup is persisted in the database</param>
        /// <param name="updateScope">an update scope that updates the lookup in database (null for every scope)</param>
        protected LookupFieldMapBase(string dbFieldName, string propName, Action<TEntity, TLookup> valueSetter,
            Func<TEntity, TId> idGetter, FieldPersistenceType persistenceType, int? updateScope)
            : base(dbFieldName, propName, persistenceType, updateScope)
        {
            _valueSetter = valueSetter ?? throw new ArgumentNullException(nameof(valueSetter));
            _idGetter = idGetter;
        }


        /// <summary>
        /// Fetches the lookup (null for a null id).
        /// </summary>
        /// <param name="id">an id of the lookup</param>
        /// <param name="resolver">lookup resolver for fetching lookups</param>
        internal abstract Task<TLookup> FetchLookupAsync(TId id, OrmServiceLookupResolver resolver);


        internal override SqlParam GetParam(TEntity instance)
        {
            try
            {
                return SqlParam.Create(DbFieldName, CheckId(_idGetter(instance)));
            }
            catch (NullReferenceException ex)
            {
                throw new InvalidOperationException($"Failed to get {typeof(TEntity).Name}.{PropName} from its map, because"
                    + " something in the getter is null. Use e.g. x.Client?.Id instead of x.Client.Id.", ex);
            }
        }

        internal override async Task SetValueAsync(TEntity instance, LightDataRow row, OrmServiceLookupResolver resolver)
        {
            var id = ColumnGetter<LightDataRow, TId>.Delegate(row, row.GetExistingOrdinal(Alias));

            _valueSetter(instance, await FetchExistingLookupAsync(CheckId(id), resolver)
                .ConfigureAwait(false));
        }

        internal override async Task SetValueAsync(TEntity instance, ILightDataReader reader, OrmServiceLookupResolver resolver)
        {
            var id = ColumnGetter<ILightDataReader, TId>.Delegate(reader, reader.GetOrdinal(Alias));

            _valueSetter(instance, await FetchExistingLookupAsync(CheckId(id), resolver)
                .ConfigureAwait(false));
        }

        private async Task<TLookup> FetchExistingLookupAsync(TId id, OrmServiceLookupResolver resolver)
        {
            if (null == resolver) throw new ArgumentNullException(nameof(resolver));

            var result = await FetchLookupAsync(id, resolver)
                .ConfigureAwait(false);

            if (Required && null == result) throw new InvalidOperationException(
                $"{typeof(TEntity).Name}.{PropName} is required, but the lookup resolver did not find {id}.");

            return result;
        }

        /// <summary>
        /// An empty text is not an id, i.e. it is the same as null.
        /// </summary>
        private TId CheckId(TId id)
        {
            if (null != id && !(id is string text && text.IsNullOrWhiteSpace())
                && !(id is ulong longValue && longValue < 1)
                && !(id is uint intValue && intValue < 1)
                && !(id is Guid guidValue && guidValue == Guid.Empty)) return id;

            if (Required) throw new InvalidOperationException(
                $"{typeof(TEntity).Name}.{PropName} is required, but it does not have a value.");

            return default;
        }
    }
}
