using A5Soft.DAL.Core.MicroOrm.Fluent;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace A5Soft.DAL.Core.MicroOrm.Core
{
    /// <summary>
    /// Describes how a business entity (identity plus fields) is persisted in a database table.
    /// </summary>
    /// <typeparam name="T">a type of the business object that is described</typeparam>
    /// <remarks>Only meant for use by <see cref="SqlAgentBase"/> implementations.</remarks>
    public sealed class OrmEntityMap<T> where T : class
    {
        private readonly string[] _paramNameCandidates = new string[]
            { "AA", "AB", "AC", "AD", "CD", "currentKey", "currentId" };

        private readonly OrmIdentityMapBase<T> _identity;
        private readonly List<OrmFieldMapBase<T>> _fields;
        private readonly List<OrmLookupFieldMapBase<T>> _lookupFields;
        private readonly List<IChildMap<T>> _children;
        private readonly List<IChildListQueryMap<T>> _childListQueries;
        private readonly Action<T> _afterLoad;
        private readonly OrmFieldMapBase<T>[] _readFields;
        private readonly OrmFieldMapBase<T>[] _initFields;
        private readonly OrmLookupFieldMapBase<T>[] _readLookupFields;
        private readonly OrmLookupFieldMapBase<T>[] _initLookupFields;
        private readonly int[] _updateScopes;
        private readonly FieldMapInsertedAt<T> _insertedAt;
        private readonly FieldMapInsertedBy<T> _insertedBy;
        private readonly FieldMapUpdatedAt<T> _updatedAt;
        private readonly FieldMapUpdatedBy<T> _updatedBy;


        /// <summary>
        /// Creates a new mapping description for a type of business object.
        /// </summary>
        /// <param name="mapType">a type of the class that defines a database map (if not the same as T)</param>
        public OrmEntityMap(Type mapType)
        {
            var staticFieldsInfo = GetStaticFields(mapType);

            var builderFieldInfo = staticFieldsInfo.FirstOrDefault(f => f.FieldType == typeof(EntityMapBuilder<T>));
            if (null != builderFieldInfo)
            {
                var maps = ((EntityMapBuilder<T>)GetMap(builderFieldInfo)).Settings.CreateMaps();

                _identity = maps.Identity;
                _fields = maps.Fields;
                _lookupFields = maps.LookupFields;
                _children = maps.Children;
                _childListQueries = maps.ChildListQueries;
                _afterLoad = maps.AfterLoad;

                // a forgotten property would silently keep its default value
                var unmapped = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                    .Select(p => p.Name)
                    .Except(_fields.Select(f => f.PropName))
                    .Except(_lookupFields.Select(f => f.PropName))
                    .Except(maps.OtherProperties).ToList();
                if (unmapped.Count > 0) throw new InvalidOperationException(
                    $"{typeof(T).FullName} has properties that are neither mapped nor ignored: {string.Join(", ", unmapped)}.");
            }
            else
            {
                var identityFieldInfo = staticFieldsInfo.FirstOrDefault(f =>
                typeof(OrmIdentityMapBase<T>).IsAssignableFrom(f.FieldType));
                if (null == identityFieldInfo) throw new NotSupportedException(
                    $"Type {typeof(T).FullName} does not support micro ORM functionality, because {(mapType ?? typeof(T)).FullName}"
                    + " has neither an EntityMapBuilder nor an identity map for it. If its map is in another class,"
                    + " add the class to the custom maps of the ORM service.");

                _identity = (OrmIdentityMapBase<T>)GetMap(identityFieldInfo);

                _fields = staticFieldsInfo.Where(f => typeof(OrmFieldMapBase<T>).IsAssignableFrom(f.FieldType))
                    .Select(f => (OrmFieldMapBase<T>)GetMap(f)).ToList();
                _lookupFields = staticFieldsInfo.Where(f => typeof(OrmLookupFieldMapBase<T>).IsAssignableFrom(f.FieldType))
                    .Select(f => (OrmLookupFieldMapBase<T>)GetMap(f)).ToList();
                _children = staticFieldsInfo.Where(f => typeof(IChildMap<T>).IsAssignableFrom(f.FieldType))
                    .Select(f => (IChildMap<T>)GetMap(f)).ToList();
                _childListQueries = staticFieldsInfo.Where(f => typeof(IChildListQueryMap<T>).IsAssignableFrom(f.FieldType))
                   .Select(f => (IChildListQueryMap<T>)GetMap(f)).ToList();
            }

            if (_fields.Count < 1 && _lookupFields.Count < 1) throw new NotSupportedException(
                $"Type {typeof(T).FullName} has no micro ORM field mappings.");

            _readFields = _fields.Where(f => f.PersistenceType.HasFlag(FieldPersistenceType.Read)).ToArray();
            _initFields = _fields.Where(f => f.PersistenceType.HasFlag(FieldPersistenceType.Init)).ToArray();
            _readLookupFields = _lookupFields.Where(f => f.PersistenceType.HasFlag(FieldPersistenceType.Read)).ToArray();
            _initLookupFields = _lookupFields.Where(f => f.PersistenceType.HasFlag(FieldPersistenceType.Init)).ToArray();

            // e.g. a copied map with the nameof of another property would silently load the value of the other column; but two
            // properties of a query result can have the same column, see FieldMapBuilder.WithAlias, and the key can also be a field
            var copied = _readFields.Select(f => (f.PropName, f.Alias, f.DbFieldName))
                .Concat(_readLookupFields.Select(f => (f.PropName, f.Alias, f.DbFieldName)))
                .Append((PropName: string.Empty, Alias: _identity.PrimaryKeyPropName, DbFieldName: _identity.PrimaryKeyFieldName))
                .Where(f => f.Alias.Length > 0)
                .GroupBy(f => f.Alias, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault(g => g.Any(f => f.DbFieldName.Length < 1 && g.Count(o => o.PropName == f.PropName) > 1)
                    || g.Select(f => f.DbFieldName).Where(c => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1);
            if (null != copied) throw new InvalidOperationException($"{typeof(T).FullName}: {copied.Key} is mapped"
                + $" {copied.Count()} times. One of the maps is most likely a copy with the name of the wrong property.");

            _updateScopes = _fields.Select(f => f.UpdateScope).Concat(_lookupFields.Select(f => f.UpdateScope))
                .Concat(_children.Select(c => c.UpdateScope)).Append(_identity.PrimaryKeyUpdateScope)
                .Where(s => s.HasValue).Select(s => s.Value).Distinct().ToArray();

            // (0 & scope) is always 0
            if (_identity.ScopeIsFlag && _updateScopes.Contains(0))
                throw new InvalidOperationException($"{typeof(T).FullName}: a field or a child with the update scope 0 would"
                    + " never be updated, because the scopes are flags. Use 1, 2, 4 etc.");

            _insertedAt = _fields.FirstOrDefault(f => f.GetType() == typeof(FieldMapInsertedAt<T>)) as FieldMapInsertedAt<T>;
            _insertedBy = _fields.FirstOrDefault(f => f.GetType() == typeof(FieldMapInsertedBy<T>)) as FieldMapInsertedBy<T>;
            _updatedAt = _fields.FirstOrDefault(f => f.GetType() == typeof(FieldMapUpdatedAt<T>)) as FieldMapUpdatedAt<T>;
            _updatedBy = _fields.FirstOrDefault(f => f.GetType() == typeof(FieldMapUpdatedBy<T>)) as FieldMapUpdatedBy<T>;

            _updateStatements = new ConcurrentDictionary<int, string>(Environment.ProcessorCount * 2, 10);

            if (_identity.PrimaryKeyAutoIncrement || !_identity.PrimaryKeyUpdatable)
            {
                PrimaryKeyUpdateWhereParamName = _identity.PrimaryKeyFieldName;
            }
            else
            {
                PrimaryKeyUpdateWhereParamName = null;
                for (int i = 0; i < _paramNameCandidates.Length; i++)
                {
                    if (!_fields.Any(f => f.DbFieldName.EqualsByConvention(_paramNameCandidates[i]))
                        && !_lookupFields.Any(f => f.DbFieldName.EqualsByConvention(_paramNameCandidates[i])))
                    {
                        PrimaryKeyUpdateWhereParamName = _paramNameCandidates[i];
                        break;
                    }
                }
                if (PrimaryKeyUpdateWhereParamName.IsNullOrWhiteSpace()) throw new NotSupportedException(
                    "Failed to resolve UPDATE statement WHERE clause parameter name.");
            }
        }


        #region Info Props        

        /// <summary>
        /// Gets a name of the database table that the business object is persisted in.
        /// </summary>
        public string TableName => _identity.TableName;

        /// <summary>
        /// Gets a name of the database table field that persists business object parent id value.
        /// Used only for select by parent id functionality.
        /// </summary>
        public string ParentIdFieldName => _identity.ParentIdFieldName;

        /// <summary>
        /// Gets a primary key field name.
        /// </summary>
        public string PrimaryKeyFieldName => _identity.PrimaryKeyFieldName;

        /// <summary>
        /// Gets a name of the primary key parameter for inserts and updates.
        /// </summary>
        public string PrimaryKeyParamName => _identity.PrimaryKeyPropName;

        /// <summary>
        /// Gets a name of the primary key reference parameter for update statement WHERE clause.
        /// </summary>
        public string PrimaryKeyUpdateWhereParamName { get; }

        /// <summary>
        /// Gets a value indicating whether a new primary key is autogenerated by the database.
        /// </summary>
        public bool PrimaryKeyAutoIncrement => _identity.PrimaryKeyAutoIncrement;

        /// <summary>
        /// Gets a value indicating whether a primary key value could be updated manually by user.
        /// </summary>
        public bool PrimaryKeyUpdatable => !_identity.PrimaryKeyAutoIncrement && _identity.PrimaryKeyUpdatable;

        /// <summary>
        /// Gets a value indicating whether the business object is a query result,
        /// i.e. does not have a table and a primary key.
        /// </summary>
        internal bool IsQueryResult => _identity is IdentityMapQueryResult<T>;

        /// <summary>
        /// Gets a fetch query token if custom query should be used.
        /// </summary>
        public string FetchQueryToken => _identity.FetchQueryToken;

        /// <summary>
        /// Gets a fetch by parent id query token if a custom query should be used.
        /// </summary>
        public string FetchByParentIdQueryToken => _identity.FetchByParentIdQueryToken;

        /// <summary>
        /// Gets a fetch all (table) query token if a custom query should be used.
        /// </summary>
        public string FetchAllQueryToken => _identity.FetchAllQueryToken;

        /// <summary>
        /// Gets an init query token to fetch initial values for a new business object (if init required).
        /// </summary>
        public string InitQueryToken => _identity.InitQueryToken;

        #endregion

        #region SqlAgent Managed Props And Methods

        private string _selectQuery;
        private string _selectByParentIdQuery;
        private string _selectByNullParentIdQuery;
        private string _selectAllQuery;
        private readonly ConcurrentDictionary<string, string> _insertStatements =
            new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private string _deleteStatement;
        private readonly ConcurrentDictionary<int, string> _updateStatements;
        private string _defaultUpdateStatement;

        /// <summary>
        /// Gets or sets a select query used to fetch object's field values by its primary key.
        /// </summary>
        /// <param name="selectQueryFactory">a factory method to create a select by primary key query</param>
        public string GetOrAddSelectQuery(Func<OrmEntityMap<T>, string> selectQueryFactory)
        {
            if (null == selectQueryFactory) throw new ArgumentNullException(nameof(selectQueryFactory));
            if (_selectQuery.IsNullOrWhiteSpace()) _selectQuery = selectQueryFactory(this);
            return _selectQuery;
        }

        /// <summary>
        /// Gets or sets a select query used to fetch object's field values by its parent id.
        /// </summary>
        /// <param name="selectByParentIdQueryFactory">a factory method to create a select by parent id query</param>
        public string GetOrAddSelectByParentIdQuery(Func<OrmEntityMap<T>, string> selectByParentIdQueryFactory)
        {
            if (null == selectByParentIdQueryFactory) throw new ArgumentNullException(nameof(selectByParentIdQueryFactory));

            if (_selectByParentIdQuery.IsNullOrWhiteSpace())
                _selectByParentIdQuery = selectByParentIdQueryFactory(this);

            return _selectByParentIdQuery;
        }

        /// <summary>
        /// Gets or sets a select query used to fetch object's field values by its parent id when the parent id is null.
        /// </summary>
        /// <param name="selectByNullParentIdQueryFactory">a factory method to create a select by parent id query when the parent id is null</param>
        public string GetOrAddSelectByNullParentIdQuery(Func<OrmEntityMap<T>, string> selectByNullParentIdQueryFactory)
        {
            if (null == selectByNullParentIdQueryFactory) throw new ArgumentNullException(nameof(selectByNullParentIdQueryFactory));

            if (_selectByNullParentIdQuery.IsNullOrWhiteSpace())
                _selectByNullParentIdQuery = selectByNullParentIdQueryFactory(this);

            return _selectByNullParentIdQuery;
        }

        /// <summary>
        /// Gets or sets a select query used to fetch object field values for all of the objects of type T in the database.
        /// </summary>
        /// <param name="selectAllQueryFactory">a factory method to create a select all query</param>
        public string GetOrAddSelectAllQuery(Func<OrmEntityMap<T>, string> selectAllQueryFactory)
        {
            if (null == selectAllQueryFactory) throw new ArgumentNullException(nameof(selectAllQueryFactory));

            if (_selectAllQuery.IsNullOrWhiteSpace()) _selectAllQuery = selectAllQueryFactory(this);

            return _selectAllQuery;
        }

        /// <summary>
        /// Gets or sets an insert statement used to insert object's field values into the database.
        /// </summary>
        /// <param name="insertStatementFactory">a factory method to create an insert statement</param>
        public string GetOrAddInsertStatement(Func<OrmEntityMap<T>, SqlParam[], string> insertStatementFactory,
            SqlParam[] extraParameters)
        {
            if (null == insertStatementFactory) throw new ArgumentNullException(nameof(insertStatementFactory));
            if (true == extraParameters?.Contains(null)) throw new ArgumentNullException(nameof(extraParameters));

            // names of the extra parameters are a part of the statement
            var key = null == extraParameters ? string.Empty
                : string.Join(",", extraParameters.Select(p => p.Name.Trim()));

            return _insertStatements.GetOrAdd(key, _ =>
            {
                CheckColumns(GetFieldsForInsert()
                    .Concat((extraParameters ?? Array.Empty<SqlParam>()).Select(p => p.Name.Trim())));
                return insertStatementFactory(this, extraParameters);
            });
        }

        /// <summary>
        /// Checks that every column is only saved once, otherwise the message of the database would not say what is wrong.
        /// </summary>
        private static void CheckColumns(IEnumerable<string> columns)
        {
            var duplicate = columns.GroupBy(c => c, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault(g => g.Count() > 1);
            if (null != duplicate) throw new InvalidOperationException(
                $"Column {duplicate.Key} of {typeof(T).FullName} is saved twice, i.e. it is mapped by two fields"
                + " or it is a field and an extra parameter (e.g. the parent id, which should not be mapped as a field).");
        }

        /// <summary>
        /// Gets or sets a delete statement used to delete object from the database.
        /// </summary>
        /// <param name="deleteStatementFactory">a factory method to create a delete statement</param>
        public string GetOrAddDeleteStatement(Func<OrmEntityMap<T>, string> deleteStatementFactory)
        {
            if (null == deleteStatementFactory) throw new ArgumentNullException(nameof(deleteStatementFactory));

            if (_deleteStatement.IsNullOrWhiteSpace()) _deleteStatement = deleteStatementFactory(this);

            return _deleteStatement;
        }

        /// <summary>
        /// Gets an update statement for given scopes. If there is no update statement for given scopes,
        /// adds a statement using the given update statement factory method.
        /// </summary>
        /// <param name="scope">a <see cref="OrmFieldMapBase{T}.UpdateScope">scope</see> of the update operation</param>
        /// <param name="updateStatementFactory">a method to create a new update statement</param>
        public string GetOrAddUpdateStatement(int? scope, Func<OrmEntityMap<T>, int?, string> updateStatementFactory)
        {
            if (null == updateStatementFactory) throw new ArgumentNullException(nameof(updateStatementFactory));
            if (!scope.HasValue)
            {
                if (_defaultUpdateStatement.IsNullOrWhiteSpace())
                {
                    CheckColumns(GetFieldsForUpdate(null));
                    _defaultUpdateStatement = updateStatementFactory(this, null);
                }
                return _defaultUpdateStatement;
            }
            return _updateStatements.GetOrAdd(scope.Value, _ =>
            {
                CheckColumns(GetFieldsForUpdate(scope));
                return updateStatementFactory(this, scope);
            });
        }
        #endregion

        #region Mapping Methods

        //SELECT

        /// <summary>
        /// Gets a collection of database field name and associated property name pairs for trivial select operation.
        /// Use it to format select query in db_field_name AS PropertyName style.
        /// </summary>
        public (string DbFieldName, string PropName)[] GetFieldsForSelect()
        {
            var result = new List<(string DbFieldName, string PropName)>()
                { _identity.GetPrimaryKeySelectField() };
            result.AddRange(_fields.Where(f => f.PersistenceType.HasFlag(FieldPersistenceType.Read))
                .Select(f => f.GetSelectField()));
            result.AddRange(_lookupFields.Where(f => f.PersistenceType.HasFlag(FieldPersistenceType.Read))
                .Select(f => f.GetSelectField()));
            return result.ToArray();
        }

        //INSERT

        /// <summary>
        /// Gets a collection of database table fields for insert operation.
        /// </summary>
        public string[] GetFieldsForInsert()
        {
            var result = _fields.Where(f => f.PersistenceType.HasFlag(FieldPersistenceType.Insert)).
                Select(f => f.DbFieldName).ToList();
            result.AddRange(_lookupFields.Where(f => f.PersistenceType.HasFlag(FieldPersistenceType.Insert)).
                Select(f => f.DbFieldName).ToList());
            if (!_identity.PrimaryKeyAutoIncrement) result.Add(_identity.PrimaryKeyFieldName);
            return result.ToArray();
        }

        /// <summary>
        /// Gets a collection of <see cref="SqlParam">SqlParams</see> for insert statement.
        /// </summary>
        /// <param name="instance">an instance of the business object to get the param values for</param>
        public SqlParam[] GetParamsForInsert(T instance, SqlParam[] extraParameters = null)
        {
            if (null == instance) throw new ArgumentNullException(nameof(instance));

            var result = _fields.Where(f => f.PersistenceType.HasFlag(FieldPersistenceType.Insert)).
                Select(f => f.GetParamToSave(instance)).ToList();
            result.AddRange(_lookupFields.Where(f => f.PersistenceType.HasFlag(FieldPersistenceType.Insert)).
                Select(f => f.GetParam(instance)).ToList());
            if (!_identity.PrimaryKeyAutoIncrement) result.Add(_identity.GetPrimaryKeyParamForInsert(instance));
            if (null != extraParameters) result.AddRange(extraParameters);

            return result.ToArray();
        }

        /// <summary>
        /// Sets standard audit fields before inserting the entity data into the database.
        /// </summary>
        /// <param name="instance">an instance of a business object to set the audit data for</param>
        /// <param name="userId">a user description to set in the InsertedBy field</param>
        public void SetAuditFieldsForInsert(T instance, string userId)
        {
            if (null !=_insertedBy && userId.IsNullOrWhiteSpace())
                throw new ArgumentNullException(nameof(userId));

            // the fields of the last update are set even if the entity only has these
            if (null != _insertedAt) _insertedAt.InitValue(instance, _updatedAt);
            else _updatedAt?.InitValue(instance);

            if (null != _insertedBy) _insertedBy.InitValue(instance, userId, _updatedBy);
            else if (!userId.IsNullOrWhiteSpace()) _updatedBy?.InitValue(instance, userId);
        }

        /// <summary>
        /// Lets the identity map create a primary key before the insert, see
        /// <see cref="OrmIdentityMapBase{T}.InitPrimaryKey"/>.
        /// </summary>
        /// <param name="instance">an instance of the business object that will be inserted</param>
        /// <param name="agent">an agent that will insert the instance</param>
        internal void InitPrimaryKey(T instance, ISqlAgent agent)
        {
            _identity.InitPrimaryKey(instance, agent);
        }

        /// <summary>
        /// Sets a new primary key that was returned by the database after insert.
        /// </summary>
        /// <param name="instance">an instance of the business object to set the primary key for</param>
        /// <param name="newPrimaryKey">new primary key value</param>
        internal void SetPrimaryKeyAutoIncrementValue(T instance, long newPrimaryKey)
        {
            if (_identity.PrimaryKeyAutoIncrement)
                _identity.SetPrimaryKeyAutoIncrementValue(instance, newPrimaryKey);
            else
                throw new InvalidOperationException($"Primary key for entity of type {typeof(T).FullName} is not autoincremented.");
        }

        //UPDATE       

        /// <summary>
        /// Gets a collection of database table fields for update operation of a particular scope.
        /// </summary>
        /// <param name="scope">a <see cref="OrmFieldMapBase{T}.UpdateScope">scope</see> of the update operation;
        /// use null for full update</param>
        public string[] GetFieldsForUpdate(int? scope)
        {
            var result = new List<string>();

            if (_identity.PrimaryKeyIsInUpdateScope(scope))
                result.Add(_identity.PrimaryKeyFieldName);

            result.AddRange(_fields.Where(f =>
                    f.PersistenceType.HasFlag(FieldPersistenceType.Update)
                    && f.UpdateScope.IsInUpdateScope(scope, _identity.ScopeIsFlag))
                .Select(f => f.DbFieldName));
            result.AddRange(_lookupFields.Where(f =>
                f.PersistenceType.HasFlag(FieldPersistenceType.Update)
                && f.UpdateScope.IsInUpdateScope(scope, _identity.ScopeIsFlag))
                    .Select(f => f.DbFieldName));

            return result.ToArray();
        }

        /// <summary>
        /// Checks that an update scope is not a combination of scopes, unless the map says that they are flags. Otherwise only
        /// the fields without a scope would be saved, e.g. those of the last update, and it would look like a success.
        /// </summary>
        /// <param name="scope">a requested update scope</param>
        internal void CheckUpdateScope(int? scope)
        {
            // a child gets the scope of its parent
            if (null == scope || _identity.ScopeIsFlag || _updateScopes.Contains(scope.Value)
                || !ParentIdFieldName.IsNullOrWhiteSpace()) return;

            var parts = _updateScopes.Where(s => (s & scope) == s && s != 0).ToList();
            if (parts.Count > 1 && parts.Aggregate((r, s) => r | s) == scope) throw new ArgumentException(
                $"{scope} is a combination of the update scopes {string.Join(", ", parts)} of {typeof(T).FullName},"
                + " but its map does not say that the scopes are flags.", nameof(scope));
        }

        /// <summary>
        /// Gets a value indicating whether there is anything to update within the scope.
        /// </summary>
        /// <param name="scope">a <see cref="OrmFieldMapBase{T}.UpdateScope">scope</see> of the update operation;
        /// use null for full update</param>
        internal bool HasFieldsForUpdate(int? scope)
        {
            return GetFieldsForUpdate(scope).Length > 0;
        }

        /// <summary>
        /// Gets a collection of <see cref="SqlParam">SqlParams</see> for update statement.
        /// </summary>
        /// <param name="instance">an instance of the business object to get the params for</param>
        /// <param name="scope">a <see cref="OrmFieldMapBase{T}.UpdateScope">scope</see> of the update operation;
        /// use null for full update</param>
        public SqlParam[] GetParamsForUpdate(T instance, int? scope)
        {
            if (null == instance) throw new ArgumentNullException(nameof(instance));

            var result = new List<SqlParam>();

            if (_identity.PrimaryKeyIsInUpdateScope(scope))
                result.Add(_identity.GetPrimaryKeyParamForUpdateSet(instance));

            result.AddRange(_fields.Where(f => f.PersistenceType.HasFlag(FieldPersistenceType.Update)
                    && f.UpdateScope.IsInUpdateScope(scope, _identity.ScopeIsFlag))
                .Select(f => f.GetParamToSave(instance)));
            result.AddRange(_lookupFields.Where(f => f.PersistenceType.HasFlag(FieldPersistenceType.Update)
                    && f.UpdateScope.IsInUpdateScope(scope, _identity.ScopeIsFlag))
                .Select(f => f.GetParam(instance)));

            result.Add(_identity.GetPrimaryKeyParamForUpdateWhere(instance, PrimaryKeyUpdateWhereParamName));

            return result.ToArray();
        }

        /// <summary>
        /// Gets a parameter for a primary key value that is passed to the ORM service. A value of a wrong type is
        /// an exception, because the database would simply not find the object, e.g. by a text instead of a Guid.
        /// </summary>
        /// <param name="primaryKey">a primary key value</param>
        internal SqlParam GetPrimaryKeyParam(object primaryKey)
        {
            if (primaryKey.IsNullOrDbNull()) throw new ArgumentNullException(nameof(primaryKey));

            if ((_identity is IdentityMapParentGuid<T> || _identity is IdentityMapChildGuid<T>) && !(primaryKey is Guid))
                throw new ArgumentException($"The primary key of {typeof(T).FullName} is a Guid,"
                    + $" not {primaryKey.GetType().Name}.", nameof(primaryKey));

            return SqlParam.Create(PrimaryKeyFieldName, primaryKey);
        }

        /// <summary>
        /// Gets a parameter for a new value of one property; its name is the name of the database field.
        /// </summary>
        /// <param name="propName">a name of the property</param>
        /// <param name="value">a new value</param>
        internal SqlParam GetParamForValue(string propName, object value)
        {
            var field = _fields.FirstOrDefault(f => f.PropName == propName
            && f.DbFieldName != string.Empty)
                ?? throw new ArgumentException(
                    $"{typeof(T).Name}.{propName} does not have a field map with a database field.", nameof(propName));

            return field.CheckRequired(field.GetParamForValue(value));
        }

        /// <summary>
        /// Sets standard audit fields before updating the entity data in the database.
        /// </summary>
        /// <param name="instance">an instance of a business object to set the audit data for</param>
        /// <param name="userId">a user description to set in the UpdatedBy field</param>
        public void SetAuditFieldsForUpdate(T instance, string userId)
        {
            if (null != _updatedBy && userId.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(userId));

            _updatedAt?.InitValue(instance);
            _updatedBy?.InitValue(instance, userId);
        }

        //DELETE

        /// <summary>
        /// Gets a collection of <see cref="SqlParam">SqlParams</see> for delete statement,
        /// i.e. single param for primary key in array.
        /// </summary>
        /// <param name="instance">an instance of the business object to get the params for</param>
        public SqlParam[] GetParamsForDelete(T instance)
        {
            if (null == instance) throw new ArgumentNullException(nameof(instance));
            return new SqlParam[] { _identity.GetPrimaryKeyParamForUpdateWhere(instance, _identity.PrimaryKeyFieldName) };
        }

        /// <summary>
        /// Gets a value indicating whether the <paramref name="instance"/> has a primary key set.
        /// </summary>
        /// <param name="instance">an instance of the business object to check the primary key for</param>
        /// <returns>a value indicating whether the <paramref name="instance"/> has a primary key set</returns>
        public bool HasPrimaryKey(T instance)
        {
            if (null == instance) throw new ArgumentNullException(nameof(instance));
            return _identity.HasPrimaryKey(instance);
        }

        /// <summary>
        /// Sets current (original) primary key value to null after it has been deleted from the database.
        /// </summary>
        /// <param name="instance">an instance of business object to clear the primary key value for</param>
        public void DeletePrimaryKey(T instance)
        {
            if (null == instance) throw new ArgumentNullException(nameof(instance));

            _identity.DeletePrimaryKey(instance);
        }

        //LOAD

        /// <summary>
        /// Creates a new instance of business object.
        /// </summary>
        public T CreateUninitializedInstance() => _identity.CreateInstance();

        /// <summary>
        /// Creates a new instance of business object and fills it with the data from database.
        /// </summary>
        public async Task<T> LoadInstanceAsync(LightDataRow row, OrmServiceLookupResolver lookupResolver)
        {
            if (null == row) throw new ArgumentNullException(nameof(row));

            var result = _identity.CreateInstance();
            await LoadValuesAsync(result, row, lookupResolver)
                .ConfigureAwait(false);
            return result;
        }

        /// <summary>
        /// Loads a business object field values using data fetched from the database.
        /// </summary>
        /// <param name="instance">an instance of business object to load the values for</param>
        /// <param name="row">data fetched from the database by an autogenerated fetch query or
        /// a query defined by <see cref="FetchQueryToken"/></param>
        public async Task LoadValuesAsync(T instance, LightDataRow row, OrmServiceLookupResolver lookupResolver)
        {
            if (null == instance) throw new ArgumentNullException(nameof(instance));
            if (null == row) throw new ArgumentNullException(nameof(row));

            if (!_identity.PrimaryKeyPropName.IsNullOrWhiteSpace())
                _identity.LoadPrimaryKeyValue(instance, row);
            foreach (var f in _readFields) f.LoadValue(instance, row);
            foreach (var f in _readLookupFields)
                await f.SetValueAsync(instance, row, lookupResolver)
                    .ConfigureAwait(false);
        }

        /// <summary>
        /// Creates a new instance of business object and fills it with the data from database.
        /// </summary>
        public async Task<T> LoadInstanceAsync(ILightDataReader reader, OrmServiceLookupResolver lookupResolver)
        {
            if (null == reader) throw new ArgumentNullException(nameof(reader));

            var result = _identity.CreateInstance();
            await LoadValuesAsync(result, reader, lookupResolver)
                .ConfigureAwait(false);
            return result;
        }

        /// <summary>
        /// Loads a business object field values using data fetched from the database.
        /// </summary>
        /// <param name="instance">an instance of business object to load the values for</param>
        /// <param name="reader">reader for data fetched from the database by an autogenerated fetch query or
        /// a query defined by <see cref="FetchQueryToken"/></param>
        public Task LoadValuesAsync(T instance, ILightDataReader reader, OrmServiceLookupResolver lookupResolver)
        {
            if (null == instance) throw new ArgumentNullException(nameof(instance));
            if (null == reader) throw new ArgumentNullException(nameof(reader));

            return LoadValuesAsync(instance, reader, GetReadColumns(reader), lookupResolver);
        }

        /// <summary>
        /// Loads a business object field values using data fetched from the database.
        /// </summary>
        /// <param name="instance">an instance of business object to load the values for</param>
        /// <param name="reader">data fetched from the database</param>
        /// <param name="columns">columns of the fields, see <see cref="GetReadColumns"/></param>
        /// <param name="lookupResolver">a resolver for lookup values</param>
        internal async Task LoadValuesAsync(T instance, ILightDataReader reader, int[] columns,
            OrmServiceLookupResolver lookupResolver)
        {
            if (!_identity.PrimaryKeyPropName.IsNullOrWhiteSpace())
                _identity.LoadPrimaryKeyValue(instance, reader);
            for (int i = 0; i < _readFields.Length; i++) _readFields[i].LoadValue(instance, reader, columns[i]);
            foreach (var f in _readLookupFields)
                await f.SetValueAsync(instance, reader, lookupResolver)
                    .ConfigureAwait(false);
        }

        /// <summary>
        /// Finds the columns of the readable fields in the query result.
        /// </summary>
        /// <param name="reader">data fetched from the database</param>
        /// <remarks>The columns are the same for all the rows, therefore it is enough to find them once.</remarks>
        internal int[] GetReadColumns(ILightDataReader reader)
        {
            return Array.ConvertAll(_readFields, f => f.GetColumn(reader));
        }

        /// <summary>
        /// Loads business objects from all the rows of a query result and closes the reader.
        /// </summary>
        /// <param name="reader">data fetched from the database</param>
        /// <param name="lookupResolver">a resolver for lookup values</param>
        /// <param name="ct">a cancellation token (if any)</param>
        internal async Task<List<T>> LoadListAsync(ILightDataReader reader, OrmServiceLookupResolver lookupResolver,
            CancellationToken ct)
        {
            if (null == reader) throw new ArgumentNullException(nameof(reader));

            var result = new List<T>();

            try
            {
                int[] columns = null;

                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    // the same for all the rows
                    if (null == columns) columns = GetReadColumns(reader);

                    var item = _identity.CreateInstance();
                    await LoadValuesAsync(item, reader, columns, lookupResolver)
                        .ConfigureAwait(false);
                    result.Add(item);
                }
            }
            finally
            {
                await reader.CloseAsync().ConfigureAwait(false);
            }

            return result;
        }

        /// <summary>
        /// Loads business objects from all the rows of a query result, groups them by the key of their parent
        /// and closes the reader.
        /// </summary>
        /// <typeparam name="TKey">a type of the parent key, e.g. Guid</typeparam>
        /// <param name="reader">data fetched from the database</param>
        /// <param name="parentKeyName">a name of the column that contains the parent key; the column is not a part of
        /// this map</param>
        /// <param name="lookupResolver">a resolver for lookup values</param>
        /// <param name="ct">a cancellation token (if any)</param>
        internal async Task<Dictionary<TKey, List<T>>> LoadListsByParentAsync<TKey>(ILightDataReader reader,
            string parentKeyName, OrmServiceLookupResolver lookupResolver, CancellationToken ct)
        {
            if (null == reader) throw new ArgumentNullException(nameof(reader));

            var result = new Dictionary<TKey, List<T>>();

            try
            {
                var readParentKey = ColumnGetter<ILightDataReader, TKey>.Delegate;
                var parentKeyColumn = -1;
                int[] columns = null;

                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    // the same for all the rows
                    if (null == columns)
                    {
                        columns = GetReadColumns(reader);
                        parentKeyColumn = reader.GetOrdinal(parentKeyName);
                    }

                    var item = _identity.CreateInstance();
                    await LoadValuesAsync(item, reader, columns, lookupResolver)
                        .ConfigureAwait(false);

                    var parentKey = readParentKey(reader, parentKeyColumn);
                    if (null == parentKey) throw new InvalidOperationException(
                        $"{typeof(T).FullName} does not have a parent, because its column {parentKeyName} is null.");
                    if (!result.TryGetValue(parentKey, out var siblings))
                    {
                        siblings = new List<T>();
                        result.Add(parentKey, siblings);
                    }
                    siblings.Add(item);
                    AfterLoad(item);
                }
            }
            finally
            {
                await reader.CloseAsync().ConfigureAwait(false);
            }

            return result;
        }

        /// <summary>
        /// Creates a new instance of business object and initializes it with the data from database.
        /// </summary>
        public async Task<T> InitInstanceAsync(LightDataRow row, OrmServiceLookupResolver lookupResolver)
        {
            if (null == row) throw new ArgumentNullException(nameof(row));

            var result = _identity.CreateInstance();
            await InitValuesAsync(result, row, lookupResolver)
                .ConfigureAwait(false);
            return result;
        }

        /// <summary>
        /// Initializes a business object field values using data fetched from the database.
        /// </summary>
        /// <param name="instance">an instance of business object to initialize the values for</param>
        /// <param name="row">data fetched from the database by a query defined by <see cref="InitQueryToken"/></param>
        public async Task InitValuesAsync(T instance, LightDataRow row, OrmServiceLookupResolver lookupResolver)
        {
            if (null == instance) throw new ArgumentNullException(nameof(instance));
            if (null == row) throw new ArgumentNullException(nameof(row));

            foreach (var f in _initFields) f.LoadValue(instance, row);
            foreach (var f in _initLookupFields)
                await f.SetValueAsync(instance, row, lookupResolver)
                    .ConfigureAwait(false);
        }

        /// <summary>
        /// Creates a new instance of business object and initializes it with the data from database.
        /// </summary>
        public async Task<T> InitInstanceAsync(ILightDataReader reader, OrmServiceLookupResolver lookupResolver)
        {
            if (null == reader) throw new ArgumentNullException(nameof(reader));

            var result = _identity.CreateInstance();
            await InitValuesAsync(result, reader, lookupResolver)
                .ConfigureAwait(false);
            return result;
        }

        /// <summary>
        /// Initializes a business object field values using data fetched from the database.
        /// </summary>
        /// <param name="instance">an instance of business object to initialize the values for</param>
        /// <param name="reader">reader for the data fetched from the database
        /// by a query defined by <see cref="InitQueryToken"/></param>
        public async Task InitValuesAsync(T instance, ILightDataReader reader, OrmServiceLookupResolver lookupResolver)
        {
            if (null == instance) throw new ArgumentNullException(nameof(instance));
            if (null == reader) throw new ArgumentNullException(nameof(reader));

            foreach (var f in _initFields) f.LoadValue(instance, reader);
            foreach (var f in _initLookupFields)
                await f.SetValueAsync(instance, reader, lookupResolver)
                    .ConfigureAwait(false);
        }

        // CHILD FIELDS

        /// <summary>
        /// Loads child fields data from a database using MicroOrm service specified.
        /// </summary>
        /// <param name="instance">a parent instance to load the child fields for</param>
        /// <param name="service">a MicroOrm service to use for loading data</param>
        /// <param name="ct">a cancellation token (if any)</param>
        public async Task LoadChildren(T instance, IOrmService service, CancellationToken ct = default)
        {
            if (null == instance) throw new ArgumentNullException(nameof(instance));
            if (null == service) throw new ArgumentNullException(nameof(service));

            var primaryKey = _identity.GetPrimaryKey(instance);
            foreach (var child in _children)
            {
                await child.LoadChildAsync(instance, primaryKey, service, ct)
                    .ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Loads child fields data of all the instances from a database using MicroOrm service specified.
        /// </summary>
        /// <param name="instances">parent instances to load the child fields for</param>
        /// <param name="service">a MicroOrm service to use for loading data</param>
        /// <param name="ct">a cancellation token (if any)</param>
        internal async Task LoadChildren(List<T> instances, IOrmService service, CancellationToken ct)
        {
            if (_children.Count < 1) return;

            foreach (var instance in instances)
            {
                await LoadChildren(instance, service, ct)
                    .ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Loads the child lists of all the instances using one query per child list.
        /// </summary>
        /// <param name="instances">parent instances to load the child lists for</param>
        /// <param name="parentQueryToken">a token of the custom query that fetched the parents; null for the main query</param>
        /// <param name="parameters">parameters of the query that fetched the parents (if any)</param>
        /// <param name="service">a MicroOrm service to use for loading data</param>
        /// <param name="ct">a cancellation token (if any)</param>
        internal async Task LoadChildListsAsync(List<T> instances, string parentQueryToken, SqlParam[] parameters,
            IOrmService service, CancellationToken ct)
        {
            foreach (var childList in _childListQueries)
            {
                await childList.LoadChildListsAsync(instances, parentQueryToken, parameters, service, ct)
                    .ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Calls the method of the map for an instance that is completely loaded (if there is one).
        /// </summary>
        /// <param name="instance">a loaded instance</param>
        internal void AfterLoad(T instance) => _afterLoad?.Invoke(instance);

        /// <summary>
        /// Calls the method of the map for instances that are completely loaded (if there is one).
        /// </summary>
        /// <param name="instances">loaded instances</param>
        internal void AfterLoad(List<T> instances)
        {
            if (null != _afterLoad) instances.ForEach(_afterLoad);
        }

        /// <summary>
        /// Saves (inserts, updates or deletes) child fields (child entities) data to a database.
        /// </summary>
        /// <param name="instance">a parent instance to save the child fields for</param>
        /// <param name="userId">a user identifier (e.g. email) for audit field UpdatedBy
        /// (only applicable if the child entity implements standard audit fields)</param>
        /// <param name="scope">a scope of the update operation; a business objects can define
        /// different update scopes (different collections of properties) as an ENUM
        /// which nicely converts into int.</param>
        /// <param name="service">a MicroOrm service to use for saving data</param>
        public async Task SaveChildrenAsync(T instance, string userId, int? scope, IOrmService service)
        {
            if (null == instance) throw new ArgumentNullException(nameof(instance));

            var primaryKey = _identity.GetPrimaryKey(instance);
            foreach (var child in _children)
            {
                await child.SaveChildAsync(instance, primaryKey, userId, scope,
                    _identity.ScopeIsFlag, service).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Gets a value indicating whether the entity has any child fields.
        /// </summary>
        public bool HasChildren => _children.Count > 0;

        #endregion

        /// <summary>
        /// Updates current (original) primary key value after it has been updated or inserted in database,
        /// i.e. primary key (updated) value -> current primary key value.
        /// (only applicable for non autoincrement primary key)
        /// </summary>
        /// <param name="instance"></param>
        public void UpdatePrimaryKey(T instance)
        {
            if (null == instance) throw new ArgumentNullException(nameof(instance));

            if (!_identity.PrimaryKeyAutoIncrement)
                _identity.UpdatePrimaryKey(instance);
            else
                throw new InvalidOperationException($"Primary key for entity of type {typeof(T).FullName} is autoincremented (cannot be updated).");
        }


        private static object GetMap(FieldInfo field)
        {
            return field.GetValue(null) ?? throw new InvalidOperationException(
                $"{field.DeclaringType.FullName}.{field.Name} is null. A map is created by a static initializer.");
        }

        private static IEnumerable<FieldInfo> GetStaticFields(Type mapType)
        {
            var fields = new List<FieldInfo>();

            var currentType = mapType ?? typeof(T);

            while (currentType != null)
            {
                // child maps are executed in the order of declaration,
                // which is not guaranteed by the GetFields method before .NET 7
                fields.AddRange(currentType.GetFields(BindingFlags.NonPublic
                    | BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
                    .OrderBy(f => f.MetadataToken));
                currentType = currentType.GetTypeInfo().BaseType;
            }

            return fields;
        }
    }
}
