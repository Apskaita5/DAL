using A5Soft.DAL.Core.MicroOrm.Core;
using System;
using System.Collections.Generic;

namespace A5Soft.DAL.Core.MicroOrm.Fluent.Internal
{
    /// <summary>
    /// The maps that were created by an <see cref="EntityMapBuilder{T}"/>.
    /// </summary>
    internal sealed class EntityMaps<T> where T : class
    {
        public OrmIdentityMapBase<T> Identity { get; set; }

        public List<OrmFieldMapBase<T>> Fields { get; } = new List<OrmFieldMapBase<T>>();

        public List<OrmLookupFieldMapBase<T>> LookupFields { get; } = new List<OrmLookupFieldMapBase<T>>();

        public List<IChildMap<T>> Children { get; } = new List<IChildMap<T>>();

        public List<IChildListQueryMap<T>> ChildListQueries { get; } = new List<IChildListQueryMap<T>>();

        /// <summary>
        /// Gets names of the primary key, the children and the ignored properties, i.e. of all the properties
        /// that do not have a field map.
        /// </summary>
        public List<string> OtherProperties { get; } = new List<string>();

        /// <summary>
        /// Gets or sets a method that is called when an instance is completely loaded (if any).
        /// </summary>
        public Action<T> AfterLoad { get; set; }
    }
}
