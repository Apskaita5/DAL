using A5Soft.DAL.Core.MicroOrm.Core;
using System;
using System.Threading.Tasks;

namespace A5Soft.DAL.Core.MicroOrm
{
    /// <summary>
    /// A field map for a lookup with a string primary key.
    /// </summary>
    /// <typeparam name="TEntity">type of the entity that the field belongs to</typeparam>
    /// <typeparam name="TLookup">type of the lookup for the field</typeparam>
    public class LookupFieldMapString<TEntity, TLookup> : LookupFieldMapBase<TEntity, TLookup, string>
        where TEntity : class
        where TLookup : class
    {
        /// <summary>
        /// for editable field
        /// </summary>
        /// <param name="dbFieldName">a name of the database table field that the property value is persisted in</param>
        /// <param name="propName">a name of the property that the value is managed by; match LightDataColumn name
        /// that is returned on business object field</param>
        /// <param name="valueSetter">a function to set a current value of the field; the value is stored in the column
        /// with a name specified in the PropName property</param>
        /// <param name="valueGetter">a function to get an id of the current lookup</param>
        /// <param name="persistenceType">a value indicating how a field value is persisted in the database</param>
        /// <param name="updateScope">an update scope that updates the property value in database.
        /// Update scopes are application defined enums that convert nicely to int, e.g. Financial, Depreciation etc.
        /// If no scope is assigned the field value is updated for every scope.</param>
        public LookupFieldMapString(string dbFieldName, string propName, Action<TEntity, TLookup> valueSetter,
            Func<TEntity, string> valueGetter, FieldPersistenceType persistenceType, int? updateScope = null)
            : base(dbFieldName, propName, valueSetter, valueGetter ?? throw new ArgumentNullException(nameof(valueGetter)),
                persistenceType, updateScope) { }

        /// <summary>
        /// for readonly field
        /// </summary>
        /// <param name="dbFieldName">a name of the database table field that the property value is persisted in</param>
        /// <param name="propName">a name of the property that the value is managed by; match LightDataColumn name
        /// that is returned on business object field</param>
        /// <param name="valueSetter">a function to set a current (loaded from DB) value of the field</param>
        /// <param name="isInitializable">a value indicating whether the property value should be set (initialized)
        /// from the init query result</param>
        public LookupFieldMapString(string dbFieldName, string propName, Action<TEntity, TLookup> valueSetter,
            bool isInitializable = false)
            : base(dbFieldName, propName, valueSetter, null, isInitializable
                ? FieldPersistenceType.Read | FieldPersistenceType.Init : FieldPersistenceType.Read, null) { }

        /// <summary>
        /// for readonly aggregate field (that does not have a column in the parent table)
        /// </summary>
        /// <param name="propName">a name of the property that the value is managed by; match LightDataColumn name
        /// that is returned on business object field</param>
        /// <param name="valueSetter">a function to set a current (loaded from DB) value of the field</param>
        /// <param name="isInitializable">a value indicating whether the property value should be set (initialized)
        /// from the init query result</param>
        public LookupFieldMapString(string propName, Action<TEntity, TLookup> valueSetter, bool isInitializable = false)
            : this(string.Empty, propName, valueSetter, isInitializable) { }


        internal override Task<TLookup> FetchLookupAsync(string id, OrmServiceLookupResolver resolver)
            => resolver.FetchLookupAsync<TLookup>(id);
    }
}
