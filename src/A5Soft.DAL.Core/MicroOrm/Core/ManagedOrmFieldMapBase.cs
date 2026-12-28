using System;

namespace A5Soft.DAL.Core.MicroOrm.Core
{
    /// <summary>
    /// a base class for description of how a business object property (field) is persisted in a database;
    /// concrete implementations per field type should be added to a business type as a static field
    /// </summary>
    /// <typeparam name="T">a type of the business object that the field belongs to</typeparam>
    /// <typeparam name="C">a type of the underlying field value</typeparam>
    public abstract class ManagedOrmFieldMapBase<T, C> : OrmFieldMapBase<T> where T : class
    {
        protected ManagedOrmFieldMapBase(string dbFieldName, string propName,
            FieldPersistenceType persistenceType, Action<T, C> valueSetter,
            Func<T, C> valueGetter, int? updateScope)
            : base(dbFieldName, propName, persistenceType, updateScope)
        {
            if ((persistenceType & (FieldPersistenceType.Insert | FieldPersistenceType.Update)) != 0
                && null == valueGetter) throw new ArgumentNullException(nameof(valueGetter),
                $"{typeof(T).Name}.{propName} is mapped for saving, but has no getter.");
            if ((persistenceType & (FieldPersistenceType.Read | FieldPersistenceType.Init)) != 0
                && null == valueSetter) throw new ArgumentNullException(nameof(valueSetter),
                $"{typeof(T).Name}.{propName} is mapped for loading, but has no setter.");

            ValueGetter = valueGetter;
            ValueSetter = valueSetter;
        }


        /// <summary>
        /// Gets a method to get a value of the mapped field for a class instance.
        /// </summary>
        protected Func<T, C> ValueGetter { get; }

        /// <summary>
        /// Gets a method to set a value of the mapped field for a class instance.
        /// </summary>
        protected Action<T, C> ValueSetter { get; }


        internal override Type ValueType => typeof(C);

        internal override SqlParam GetParam(T instance)
        {
            return CreateParam(ValueGetter(instance));
        }

        internal override SqlParam GetParamForValue(object value)
        {
            if (!(value is C) && (null != value || null != default(C))) throw new ArgumentException(
                $"{typeof(T).Name}.{PropName} is saved as {(Nullable.GetUnderlyingType(typeof(C)) ?? typeof(C)).Name},"
                + $" but its new value is {value?.GetType().Name ?? "null"}.");

            return CreateParam((C)value);
        }

        /// <summary>
        /// Creates a parameter for a value; override if the value has to be changed before it is saved.
        /// </summary>
        /// <param name="value">a value of the property</param>
        internal virtual SqlParam CreateParam(C value)
        {
            return SqlParam.Create(DbFieldName, value);
        }
    }
}
