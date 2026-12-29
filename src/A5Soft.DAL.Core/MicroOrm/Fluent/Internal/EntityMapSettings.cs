using System;
using System.Collections.Generic;
using System.Linq.Expressions;

namespace A5Soft.DAL.Core.MicroOrm.Fluent.Internal
{
    /// <summary>
    /// Everything that was described by an <see cref="EntityMapBuilder{T}"/>. All the builders of one chain share it.
    /// </summary>
    internal sealed class EntityMapSettings<T> where T : class
    {
        public string TableName { get; set; }

        public string ParentIdFieldName { get; set; }

        public string FetchQueryToken { get; set; }

        public string FetchByParentIdQueryToken { get; set; }

        public string FetchAllQueryToken { get; set; }

        public string InitQueryToken { get; set; }

        public bool ScopeIsFlag { get; set; }

        /// <summary>
        /// Gets methods that create the maps, one for every part of the chain.
        /// </summary>
        public List<Action<EntityMaps<T>>> Parts { get; } = new List<Action<EntityMaps<T>>>();


        /// <summary>
        /// Creates the maps. Not done before, because only then the chain is complete.
        /// </summary>
        public EntityMaps<T> CreateMaps()
        {
            var result = new EntityMaps<T>();
            foreach (var createMap in Parts) createMap(result);

            if (null == result.Identity) throw new InvalidOperationException($"{typeof(T).FullName} is mapped without a key.");

            return result;
        }

        /// <summary>
        /// Creates a method that creates an instance; the constructor could be protected.
        /// </summary>
        public static Func<T> CreateFactory() => Expression.Lambda<Func<T>>(Expression.New(typeof(T))).Compile();
    }
}
