using A5Soft.DAL.Core.MicroOrm.Core;
using System;
using System.Linq.Expressions;

namespace A5Soft.DAL.Core.MicroOrm
{
    /// <summary>
    /// A basic class for description of how a business object property (field) is persisted in a database
    /// using auto converters for primitive types.
    /// </summary>
    /// <typeparam name="TClass">a type of the business object that the field belongs to</typeparam>
    /// <typeparam name="TProperty">a type of the underlying field value</typeparam>
    public class FieldMap<TClass, TProperty> : OrmFieldMapBase<TClass> where TClass : class
    {
        private Func<TClass, TProperty> _getter;
        private Action<TClass, ILightDataReader, int> _readerLoader;
        private Action<TClass, LightDataRow, int> _rowLoader;


        /// <summary>
        /// Creates a new DB Map for a property.
        /// </summary>
        /// <param name="propertyExpression">property getter expression</param>
        /// <param name="dbFieldName">a name of the database field (if the value is not an aggregate query result)</param>
        /// <param name="persistenceType">type of the field persistence</param>
        /// <param name="updateScope">an update scope that updates the property value in database.
        /// Update scopes are application defined enums that convert nicely to int, e.g. Financial, Depreciation etc.
        /// If no scope is assigned the field value is updated for every scope.</param>
        public FieldMap(Expression<Func<TClass, TProperty>> propertyExpression, string dbFieldName = "",
            FieldPersistenceType persistenceType = FieldPersistenceType.Read, int? updateScope = null)
            : base(dbFieldName, propertyExpression.GetPropInfo().Name, persistenceType, updateScope)
        {
            if (null == propertyExpression) throw new ArgumentNullException(nameof(propertyExpression));

            var propInfo = propertyExpression.GetPropInfo();

            // throws if there is no field either
            if (null == propInfo.GetSetMethod(true)) _ = ColumnLoader.GetField(propInfo);

            // throws if the type is not supported
            _ = ColumnGetter<ILightDataReader, TProperty>.Method;

            // compiled on the first use, so that e.g. a read only entity doesn't pay for the getters
            _getter = instance => (_getter = propertyExpression.Compile())(instance);
            _readerLoader = (instance, reader, index) => (_readerLoader =
                ColumnLoader.Compile<TClass, ILightDataReader, TProperty>(propInfo))(instance, reader, index);
            _rowLoader = (instance, row, index) => (_rowLoader =
                ColumnLoader.Compile<TClass, LightDataRow, TProperty>(propInfo))(instance, row, index);
        }


        internal override Type ValueType => typeof(TProperty);

        internal override SqlParam GetParam(TClass instance)
        {
            return SqlParam.Create(DbFieldName, _getter(instance));
        }

        internal override SqlParam GetParamForValue(object value)
        {
            return SqlParam.Create(DbFieldName, (TProperty)value);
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
