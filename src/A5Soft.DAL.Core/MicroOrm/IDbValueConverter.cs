namespace A5Soft.DAL.Core.MicroOrm
{
    /// <summary>
    /// The base of <see cref="IDbValueConverter{TProperty, TDatabase}"/>, which is the interface to implement.
    /// It lets the compiler check a converter without naming the type in the database.
    /// </summary>
    /// <typeparam name="TProperty">type of the property value</typeparam>
    public interface IDbValueConverter<TProperty> { }

    /// <summary>
    /// Implement to provide conversions to/from database value.
    /// </summary>
    /// <typeparam name="TProperty">type of the property value</typeparam>
    /// <typeparam name="TDatabase">type of the property in the database</typeparam>
    public interface IDbValueConverter<TProperty, TDatabase> : IDbValueConverter<TProperty>
    {
        /// <summary>
        /// Converts database value (type) to the property value (type).
        /// </summary>
        /// <param name="value">value in the database; null for a NULL, if TDatabase can be null, otherwise a NULL is an error</param>
        /// <returns>property value for the database value</returns>
        TProperty Convert(TDatabase value);

        /// <summary>
        /// Converts property value (type) to the database value (type).
        /// </summary>
        /// <param name="value">value of the property; null if the property is null</param>
        /// <returns>database value for the property value</returns>
        TDatabase Convert(TProperty value);
    }
}
