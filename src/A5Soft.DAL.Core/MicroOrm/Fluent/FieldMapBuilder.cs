using A5Soft.DAL.Core.MicroOrm.Core;
using A5Soft.DAL.Core.MicroOrm.Fluent.Internal;
using System;
using System.Linq.Expressions;
using System.Reflection;

namespace A5Soft.DAL.Core.MicroOrm.Fluent
{
    /// <summary>
    /// Describes a field map, see <see cref="EntityMapBuilder{T}.Field{TProperty}"/>.
    /// </summary>
    /// <typeparam name="T">a type of the business object that is described</typeparam>
    /// <typeparam name="TProperty">a type of the property</typeparam>
    public sealed class FieldMapBuilder<T, TProperty> : EntityMapBuilder<T> where T : class
    {
        private readonly Expression<Func<T, TProperty>> _property;
        private object _converter;
        private string _dbFieldName = string.Empty;
        private FieldPersistenceType? _persistenceType;
        private int? _updateScope;
        private bool _required;
        private string _alias;


        internal FieldMapBuilder(EntityMapSettings<T> settings, Expression<Func<T, TProperty>> property) : base(settings)
        {
            _property = property ?? throw new ArgumentNullException(nameof(property));
        }


        /// <summary>
        /// Changes the value, but not its type, e.g. v => v.Date.
        /// </summary>
        /// <param name="convert">changes the value before it is saved and after it is loaded</param>
        public FieldMapBuilder<T, TProperty> WithConverter(Func<TProperty, TProperty> convert)
        {
            _converter = new LambdaConverter<TProperty, TProperty>(convert, convert);
            return this;
        }

        /// <summary>
        /// Converts the value to another type.
        /// </summary>
        /// <typeparam name="TDatabase">a type of the value in the database</typeparam>
        /// <param name="save">converts the value of the property to the value in the database</param>
        /// <param name="load">converts the value in the database to the value of the property</param>
        public FieldMapBuilder<T, TProperty> WithConverter<TDatabase>(Func<TProperty, TDatabase> save, Func<TDatabase, TProperty> load)
        {
            _converter = new LambdaConverter<TProperty, TDatabase>(save, load);
            return this;
        }

        /// <summary>
        /// Uses a converter instead of the one that is found by the type of the property.
        /// </summary>
        /// <typeparam name="TConverter">a type of the converter, i.e.
        /// <see cref="IDbValueConverter{TProperty, TDatabase}"/></typeparam>
        public FieldMapBuilder<T, TProperty> WithConverter<TConverter>() where TConverter : IDbValueConverter<TProperty>, new()
        {
            _converter = new TConverter();
            return this;
        }

        /// <summary>
        /// Uses a converter instead of the one that is found by the type of the property.
        /// </summary>
        /// <typeparam name="TDatabase">a type of the value in the database</typeparam>
        /// <param name="converter">a converter</param>
        public FieldMapBuilder<T, TProperty> WithConverter<TDatabase>(IDbValueConverter<TProperty, TDatabase> converter)
        {
            _converter = converter ?? throw new ArgumentNullException(nameof(converter));
            return this;
        }

        /// <summary>
        /// Sets the database column. Without it the value is only loaded from a query.
        /// </summary>
        /// <param name="dbFieldName">a name of the database field</param>
        public FieldMapBuilder<T, TProperty> ForDatabaseColumn(string dbFieldName)
        {
            // otherwise the value would silently never be saved
            if (dbFieldName.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(dbFieldName),
                $"{typeof(T).Name}.{_property.GetPropInfo().Name} needs a name of the database field.");

            _dbFieldName = dbFieldName;
            return this;
        }

        /// <summary>
        /// Sets the name of the query result column if it is not the name of the property.
        /// </summary>
        /// <param name="alias">an alias of the column</param>
        public FieldMapBuilder<T, TProperty> WithAlias(string alias)
        {
            if (alias.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(alias));

            _alias = alias.Trim();
            return this;
        }

        /// <summary>
        /// Sets when the value is loaded and saved. By default it is always loaded, and saved if it has a database column.
        /// </summary>
        /// <param name="persistenceType">type of the field persistence</param>
        public FieldMapBuilder<T, TProperty> WithPersistence(FieldPersistenceType persistenceType)
        {
            _persistenceType = persistenceType;
            return this;
        }

        /// <summary>
        /// Only updates the value if this scope is updated.
        /// </summary>
        /// <param name="updateScope">an update scope, i.e. an enum of the application</param>
        public FieldMapBuilder<T, TProperty> InUpdateScope(int updateScope)
        {
            _updateScope = updateScope;
            return this;
        }

        /// <summary>
        /// A NULL is an error, both when the value is loaded and when it is saved. An empty text cannot be saved either.
        /// </summary>
        public FieldMapBuilder<T, TProperty> Required()
        {
            _required = true;
            return this;
        }


        internal void CreateMap(EntityMaps<T> maps)
        {
            var propInfo = _property.GetPropInfo();
            var persistenceType = _persistenceType
                ?? (_dbFieldName.IsNullOrWhiteSpace() ? FieldPersistenceType.Read : FieldPersistenceType.CRUD);
            var converter = _converter ?? DbValueConverters.Create(typeof(TProperty));
            OrmFieldMapBase<T> result;

            if (null != converter)
            {
                // the type in the database is only known by the converter
                var mapType = typeof(FieldMapWithConverter<,,>).MakeGenericType(typeof(T), typeof(TProperty),
                    DbValueConverters.GetDatabaseType(converter, typeof(TProperty)));
                result = (OrmFieldMapBase<T>)Activator.CreateInstance(mapType, BindingFlags.Instance
                    | BindingFlags.Public | BindingFlags.CreateInstance | BindingFlags.DoNotWrapExceptions, null,
                    new object[] { _property, converter, _dbFieldName, persistenceType, _updateScope }, null);
            }
            else if (_property is Expression<Func<T, string>> text)
            {
                // the getter is only used if the whole business object is saved
                var isSaved = (persistenceType & (FieldPersistenceType.Insert | FieldPersistenceType.Update)) != 0;
                result = new FieldMapString<T>(_dbFieldName, propInfo.Name, ColumnLoader.CompileSetter<T, string>(propInfo),
                    isSaved ? text.Compile() : null, persistenceType, _updateScope);
            }
            else if (ColumnGetter<ILightDataReader, TProperty>.IsSupported)
            {
                result = new FieldMap<T, TProperty>(_property, _dbFieldName, persistenceType, _updateScope);
            }
            else
            {
                throw new InvalidOperationException($"{typeof(T).Name}.{propInfo.Name} needs a converter, because"
                    + $" {typeof(TProperty).FullName} cannot be read from a database.");
            }

            result.Required = _required;
            if (null != _alias) result.Alias = _alias;
            maps.Fields.Add(result);
        }
    }
}
