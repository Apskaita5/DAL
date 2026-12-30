using System;
using System.Threading.Tasks;

namespace A5Soft.DAL.Core.MicroOrm.Core
{
    /// <summary>
    /// a base class for description of how a business object property (field) containing a lookup is persisted in a database;
    /// concrete implementations per field type should be added to a business type as a static field
    /// </summary>
    /// <typeparam name="TEntity">a type of the business object that the field belongs to</typeparam>
    public abstract class OrmLookupFieldMapBase<TEntity> where TEntity : class
    {
        /// <summary>
        /// create a new description how a business object property (field) is persisted in a database;
        /// </summary>
        /// <param name="dbFieldName">a name of the database table field that the property value is persisted in
        /// (required if persistence type includes insert or update;
        /// however, ORM will not be able to generate a select query, if the database field name is not specified)</param>
        /// <param name="propName">a name of the the property that the value is managed by; match LightDataColumn name 
        /// that is returned on business object field (required)</param>
        /// <param name="persistenceType">a value indicating how a field value is persisted in the database</param>
        /// <param name="updateScope">an update scope that updates the property value in database.
        /// Update scopes are application defined enums that convert nicely to int, e.g. Financial, Depreciation etc.
        /// If no scope is assigned the field value is updated for every scope.</param>
        protected OrmLookupFieldMapBase(string dbFieldName, string propName, FieldPersistenceType persistenceType,
            int? updateScope)
        {
            if ((persistenceType & (FieldPersistenceType.Insert | FieldPersistenceType.Update)) != 0
                && dbFieldName.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(dbFieldName),
                $"{typeof(TEntity).Name}.{propName} is mapped for saving, but has no column name.");

            if (propName.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(propName));

            DbFieldName = dbFieldName?.Trim() ?? string.Empty;
            PropName = propName.Trim();
            Alias = PropName;
            PersistenceType = persistenceType;
            UpdateScope = updateScope;
        }

        #region Properties

        /// <summary>
        /// a name of the database table field that the property value is persisted in
        /// </summary>
        /// <remarks>Only required (relevant) for insertable or updateable fields</remarks>
        public string DbFieldName { get; }

        /// <summary>
        /// a name of the the property that the value is managed by; match LightDataColumn name
        /// that is returned on business object fetch
        /// </summary>
        public string PropName { get; }

        /// <summary>
        /// a value indicating how a field value is persisted in the database
        /// </summary>
        public FieldPersistenceType PersistenceType { get; }

        /// <summary>
        /// an update scope that updates the property value in database
        /// Update scopes are application defined enums that convert nicely to int, e.g. Financial, Depreciation etc.
        /// If no scope is assigned the field value is updated for every scope.
        /// If multiple scope combinations are used, the enum should be defined as [Flags].
        /// in that case: (a) a field should only be assigned to a single scope;
        /// (b) a bitwise check is used: (fieldScope &amp; requestedScope) != 0;
        /// (c) <see cref="OrmIdentityMapBase{T}.ScopeIsFlag"/> should be set to true.
        /// </summary>
        public int? UpdateScope { get; }

        /// <summary>
        /// Gets or sets a name of the query result column that contains the value; the name of the property by default.
        /// </summary>
        internal string Alias { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether a NULL is an error when the lookup is loaded or saved.
        /// </summary>
        internal bool Required { get; set; }

        #endregion

        #region Internal Mapping Methods

        /// <summary>
        /// Gets an <see cref="SqlParam">SQL query parameter</see> where DB field name is used as a parameter name
        /// </summary>
        /// <param name="instance">an instance of business object to get a value parameter for</param>
        internal abstract SqlParam GetParam(TEntity instance);

        /// <summary>
        /// Sets an instance field value from the query result.
        /// </summary>
        /// <param name="instance">an instance of business object to set the field value for</param>
        /// <param name="row">row that contains query data</param>
        /// <param name="resolver">lookup resolver for fetching lookups</param>
        internal abstract Task SetValueAsync(TEntity instance, LightDataRow row, OrmServiceLookupResolver resolver);

        /// <summary>
        /// Reads the lookup id from the current row and gets a method that fetches the lookup and sets it.
        /// The method should be called after the reader is closed, because it could need the connection for a query.
        /// </summary>
        /// <param name="instance">an instance of business object to set the field value for</param>
        /// <param name="reader">query result set reader</param>
        /// <param name="resolver">lookup resolver for fetching lookups</param>
        internal abstract Func<Task> ReadLookup(TEntity instance, ILightDataReader reader, OrmServiceLookupResolver resolver);

        /// <summary>
        /// Gets a database field name and an associated property name.
        /// Use it to format select query in db_field_name AS PropertyName style.
        /// </summary>
        internal (string DbFieldName, string PropName) GetSelectField()
        {
            if (DbFieldName.IsNullOrWhiteSpace()) throw new InvalidOperationException(
                $"Database field name is not set for the property {PropName} in class {typeof(TEntity).FullName}.");
            return (DbFieldName, Alias);
        }

        #endregion
    }
}
