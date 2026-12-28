using A5Soft.DAL.Core.MicroOrm.Core;
using System;
using System.Linq.Expressions;
using System.Reflection;

namespace A5Soft.DAL.Core.MicroOrm
{
    /// <summary>
    /// A basic class for description of how a business object property (field) is persisted in a database
    /// using auto converters for primitive types and provided property value converter.
    /// </summary>
    /// <typeparam name="TClass">a type of the business object that the field belongs to</typeparam>
    /// <typeparam name="TProperty">a type of the property</typeparam>
    /// <typeparam name="TDatabase">a type of the value in the database</typeparam>
    public class FieldMapWithConverter<TClass, TProperty, TDatabase> : OrmFieldMapBase<TClass> where TClass : class
    {
        // resolved by the compiler, because both Convert methods look the same
        // when the types of the property and the database value are the same
        private static readonly MethodInfo _fromDatabaseMethod = ((MethodCallExpression)
            ((Expression<Func<IDbValueConverter<TProperty, TDatabase>, TDatabase, TProperty>>)
                ((converter, value) => converter.Convert(value))).Body).Method;

        private readonly IDbValueConverter<TProperty, TDatabase> _converter;
        private Func<TClass, TProperty> _getter;
        private Action<TClass, ILightDataReader, int> _readerLoader;
        private Action<TClass, LightDataRow, int> _rowLoader;


        /// <summary>
        /// Creates a new DB Map for a property.
        /// </summary>
        /// <param name="propertyExpression">property getter expression</param>
        /// <param name="converter">a converter to use for the property value &lt;-&gt; database value conversions</param>
        /// <param name="dbFieldName">a name of the database field (if the value is not an aggregate query result)</param>
        /// <param name="persistenceType">type of the field persistence</param>
        /// <param name="updateScope">an update scope that updates the property value in database.
        /// Update scopes are application defined enums that convert nicely to int, e.g. Financial, Depreciation etc.
        /// If no scope is assigned the field value is updated for every scope.</param>
        public FieldMapWithConverter(Expression<Func<TClass, TProperty>> propertyExpression,
            IDbValueConverter<TProperty, TDatabase> converter, string dbFieldName = "",
            FieldPersistenceType persistenceType = FieldPersistenceType.Read, int? updateScope = null)
            : base(dbFieldName, propertyExpression.GetPropInfo().Name, persistenceType, updateScope)
        {
            if (null == propertyExpression) throw new ArgumentNullException(nameof(propertyExpression));
            _converter = converter ?? throw new ArgumentNullException(nameof(converter));

            var propInfo = propertyExpression.GetPropInfo();

            // throws if there is no field either
            if (null == propInfo.GetSetMethod(true)) _ = ColumnLoader.GetField(propInfo);

            // throws if the type is not supported
            _ = ColumnGetter<ILightDataReader, TDatabase>.Method;

            Expression FromDatabase(Expression value) => Expression.Call(Expression.Constant(converter,
                typeof(IDbValueConverter<TProperty, TDatabase>)), _fromDatabaseMethod, value);

            // compiled on the first use, so that e.g. a read only entity doesn't pay for the getters
            _getter = instance => (_getter = propertyExpression.Compile())(instance);
            _readerLoader = (instance, reader, index) => (_readerLoader =
                ColumnLoader.Compile<TClass, ILightDataReader, TDatabase>(propInfo, FromDatabase))(instance, reader, index);
            _rowLoader = (instance, row, index) => (_rowLoader =
                ColumnLoader.Compile<TClass, LightDataRow, TDatabase>(propInfo, FromDatabase))(instance, row, index);
        }


        internal override Type ValueType => typeof(TDatabase);

        internal override SqlParam GetParam(TClass instance)
        {
            return SqlParam.Create(DbFieldName, _converter.Convert(_getter(instance)));
        }

        internal override SqlParam GetParamForValue(object value)
        {
            return SqlParam.Create(DbFieldName, _converter.Convert((TProperty)value));
        }

        internal override void SetValue(TClass instance, LightDataRow row, int index)
        {
            _rowLoader(instance, row, index);
        }

        internal override void SetValue(TClass instance, ILightDataReader reader, int index)
        {
            _readerLoader(instance, reader, index);
        }
    }
}
