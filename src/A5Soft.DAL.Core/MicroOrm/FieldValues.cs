using A5Soft.DAL.Core.MicroOrm.Core;
using System;
using System.Collections.Generic;
using System.Linq.Expressions;

namespace A5Soft.DAL.Core.MicroOrm
{
    /// <summary>
    /// New values of some of the properties of a business object, see IOrmService.UpdateFieldsAsync.
    /// </summary>
    /// <typeparam name="T">a type of the business object</typeparam>
    public sealed class FieldValues<T> where T : class
    {
        private readonly OrmEntityMap<T> _map;


        internal FieldValues(OrmEntityMap<T> map)
        {
            _map = map;
        }


        internal List<SqlParam> Params { get; } = new List<SqlParam>();


        /// <summary>
        /// Sets a new value of a property.
        /// </summary>
        /// <typeparam name="TProperty">a type of the property</typeparam>
        /// <param name="property">property getter expression</param>
        /// <param name="value">a new value</param>
        public FieldValues<T> Set<TProperty>(Expression<Func<T, TProperty>> property, TProperty value)
        {
            Params.Add(_map.GetParamForValue(property.GetPropInfo().Name, value));
            return this;
        }
    }
}
