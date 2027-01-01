using System;

namespace A5Soft.DAL.Core.MicroOrm.Core
{
    /// <summary>
    /// a base class for description of how a business object property (field) is persisted in a database;
    /// concrete implementations per field type should be added to a business type as a static field
    /// </summary>
    /// <typeparam name="T">a type of the business object that the field belongs to</typeparam>
    public abstract class OrmFieldMapBase<T> where T : class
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
        protected OrmFieldMapBase(string dbFieldName, string propName, FieldPersistenceType persistenceType,
            int? updateScope)
        {
            if ((persistenceType & (FieldPersistenceType.Insert | FieldPersistenceType.Update)) != 0
                && dbFieldName.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(dbFieldName),
                $"{typeof(T).Name}.{propName} is mapped for saving, but has no column name.");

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
        /// Gets or sets a value indicating whether a NULL is an error when the value is loaded or saved.
        /// </summary>
        internal bool Required { get; set; }

        #endregion

        #region Internal Mapping Methods

        /// <summary>
        /// Gets an <see cref="SqlParam">SQL query parameter</see> where DB field name is used as a parameter name
        /// </summary>
        /// <param name="instance">an instance of business object to get a value parameter for</param>
        internal abstract SqlParam GetParam(T instance);

        /// <summary>
        /// Gets a parameter to save the value of the property.
        /// </summary>
        /// <param name="instance">an instance of business object to get a value parameter for</param>
        internal SqlParam GetParamToSave(T instance)
        {
            try
            {
                return CheckRequired(GetParam(instance));
            }
            catch (NullReferenceException ex)
            {
                throw new InvalidOperationException($"Failed to get {typeof(T).Name}.{PropName} from its map, because something"
                    + " in the getter is null. Use e.g. x.Address?.City instead of x.Address.City.", ex);
            }
        }

        /// <summary>
        /// Gets a parameter for a new value of the property.
        /// </summary>
        /// <param name="value">a value of the property</param>
        internal abstract SqlParam GetParamForValue(object value);

        /// <summary>
        /// Checks a parameter before it is saved; an empty text is the same as NULL.
        /// </summary>
        /// <param name="param">a parameter that was created by this map</param>
        internal SqlParam CheckRequired(SqlParam param)
        {
            if (Required && (param.Value.IsNullOrDbNull() || param.Value as string == string.Empty))
                throw new InvalidOperationException(
                    $"{typeof(T).Name}.{PropName} is required, but it does not have a value.");

            return param;
        }

        /// <summary>
        /// Sets an instance field value from the query result.
        /// </summary>
        /// <param name="instance">an instance of business object to set the field value for</param>
        /// <param name="row">row that contains query data</param>
        internal void LoadValue(T instance, LightDataRow row)
        {
            var index = row.GetExistingOrdinal(Alias);
            if (ValueType == typeof(string)) EnsureTextColumn(row.Table.Columns[index].DataType, PropName);
            if (Required && row.IsNull(index)) throw new InvalidOperationException(
                $"{typeof(T).Name}.{PropName} is required, but it does not have a value.");

            try
            {
                SetValue(instance, row, index);
            }
            catch (FormatException ex)
            {
                throw new FormatException($"Failed to load {typeof(T).Name}.{PropName}. {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Sets an instance field value from the query result.
        /// </summary>
        /// <param name="instance">an instance of business object to set the field value for</param>
        /// <param name="reader">query result set reader</param>
        internal void LoadValue(T instance, ILightDataReader reader)
        {
            LoadValue(instance, reader, GetColumn(reader));
        }

        /// <summary>
        /// Sets an instance field value from the query result.
        /// </summary>
        /// <param name="instance">an instance of business object to set the field value for</param>
        /// <param name="reader">query result set reader</param>
        /// <param name="index">index of the column that contains the value, see <see cref="GetColumn"/></param>
        internal void LoadValue(T instance, ILightDataReader reader, int index)
        {
            if (Required && reader.GetValue(index).IsNullOrDbNull()) throw new InvalidOperationException(
                $"{typeof(T).Name}.{PropName} is required, but it does not have a value.");
            try
            {
                SetValue(instance, reader, index);
            }
            catch (FormatException ex)
            {
                throw new FormatException($"Failed to load {typeof(T).Name}.{PropName}. {ex.Message}", ex);
            }
        }

        /// <summary>
        /// Gets an index of the column that contains the field value.
        /// </summary>
        /// <param name="reader">query result set reader</param>
        /// <exception cref="InvalidOperationException">The column type does not match the property type.</exception>
        internal int GetColumn(ILightDataReader reader)
        {
            var result = reader.GetOrdinal(Alias);
            if (ValueType == typeof(string)) EnsureTextColumn(reader.GetFieldType(result), PropName);
            return result;
        }

        /// <summary>
        /// Converts a column value and sets it as an instance field value.
        /// </summary>
        /// <param name="instance">an instance of business object to set the field value for</param>
        /// <param name="row">row that contains query data</param>
        /// <param name="index">index of the column that contains the value</param>
        internal abstract void SetValue(T instance, LightDataRow row, int index);

        /// <summary>
        /// Converts a column value and sets it as an instance field value.
        /// </summary>
        /// <param name="instance">an instance of business object to set the field value for</param>
        /// <param name="reader">query result set reader</param>
        /// <param name="index">index of the column that contains the value</param>
        internal abstract void SetValue(T instance, ILightDataReader reader, int index);

        /// <summary>
        /// Gets a type that the column value is read as.
        /// </summary>
        internal abstract Type ValueType { get; }

        /// <summary>
        /// Ensures that a text property is not mapped to a column of a different type. The other types do not
        /// need a check, because they fail to convert a wrong value, whereas any value has a text form.
        /// </summary>
        /// <param name="columnType">a type of the column</param>
        /// <param name="propName">a name of the property that the column is mapped to</param>
        /// <exception cref="InvalidOperationException">The column type does not match the property type.</exception>
        internal static void EnsureTextColumn(Type columnType, string propName)
        {
            // MySqlConnector returns CHAR(36) as Guid and some of the calculated texts as byte[];
            // type of a calculated SQLite column is unknown if the value in the first row is null
            if (null == columnType || columnType == typeof(string) || columnType == typeof(char)
                || columnType == typeof(Guid) || columnType == typeof(byte[])
                || columnType == typeof(object) || columnType == typeof(DBNull)) return;

            throw new InvalidOperationException(
                $"{typeof(T).Name}.{propName} is mapped as String, but its column is {columnType.Name}.");
        }

        /// <summary>
        /// Gets a database field name and an associated property name.
        /// Use it to format select query in db_field_name AS PropertyName style.
        /// </summary>
        internal (string DbFieldName, string PropName) GetSelectField()
        {
            if (DbFieldName.IsNullOrWhiteSpace()) throw new InvalidOperationException(
                $"Database field name is not set for the property {PropName} in class {typeof(T).FullName}.");
            return (DbFieldName, Alias);
        }

        #endregion
    }
}
