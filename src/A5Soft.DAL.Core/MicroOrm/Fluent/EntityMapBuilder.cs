using A5Soft.DAL.Core.MicroOrm.Core;
using A5Soft.DAL.Core.MicroOrm.Fluent.Internal;
using System;
using System.Collections.Generic;
using System.Linq.Expressions;

namespace A5Soft.DAL.Core.MicroOrm.Fluent
{
    /// <summary>
    /// Describes all the maps of one business object, see <see cref="MapFactory"/>.
    /// </summary>
    /// <typeparam name="T">a type of the business object that is described</typeparam>
    /// <remarks>A property can have a setter of any visibility or no setter, but a field with its name,
    /// e.g. _name for Name.</remarks>
    public class EntityMapBuilder<T> where T : class
    {
        internal EntityMapBuilder(EntityMapSettings<T> settings)
        {
            Settings = settings;
        }


        internal EntityMapSettings<T> Settings { get; }


        /// <summary>
        /// Describes the primary key. The type of the identity map depends on the type of the key.
        /// </summary>
        /// <typeparam name="TProperty">a type of the property</typeparam>
        /// <param name="property">property getter expression</param>
        public KeyMapBuilder<T, TProperty> Key<TProperty>(Expression<Func<T, TProperty>> property)
        {
            var result = new KeyMapBuilder<T, TProperty>(Settings, property);
            Settings.Parts.Add(result.CreateMap);
            return result;
        }

        /// <summary>
        /// Describes a field.
        /// </summary>
        /// <typeparam name="TProperty">a type of the property</typeparam>
        /// <param name="property">property getter expression</param>
        public FieldMapBuilder<T, TProperty> Field<TProperty>(Expression<Func<T, TProperty>> property)
        {
            var result = new FieldMapBuilder<T, TProperty>(Settings, property);
            Settings.Parts.Add(result.CreateMap);
            return result;
        }

        /// <summary>
        /// Adds a field map that was created without the builder, e.g. if its alias is not the name of the property.
        /// </summary>
        /// <param name="fieldMap">a field map to add</param>
        public EntityMapBuilder<T> Field(OrmFieldMapBase<T> fieldMap)
        {
            if (null == fieldMap) throw new ArgumentNullException(nameof(fieldMap));

            Settings.Parts.Add(maps => maps.Fields.Add(fieldMap));
            return this;
        }

        /// <summary>
        /// Describes a <see cref="FieldMapInsertedAt{T}"/>.
        /// </summary>
        /// <param name="property">property getter expression</param>
        public AuditMapBuilder<T> InsertedAt(Expression<Func<T, DateTime>> property)
        {
            var propInfo = property.GetPropInfo();
            var result = new AuditMapBuilder<T>(Settings, column => new FieldMapInsertedAt<T>(column, propInfo.Name,
                ColumnLoader.CompileSetter<T, DateTime>(propInfo), property.Compile()));
            Settings.Parts.Add(result.CreateMap);
            return result;
        }

        /// <summary>
        /// Describes a <see cref="FieldMapInsertedBy{T}"/>.
        /// </summary>
        /// <param name="property">property getter expression</param>
        public AuditMapBuilder<T> InsertedBy(Expression<Func<T, string>> property)
        {
            var propInfo = property.GetPropInfo();
            var result = new AuditMapBuilder<T>(Settings, column => new FieldMapInsertedBy<T>(column, propInfo.Name,
                ColumnLoader.CompileSetter<T, string>(propInfo), property.Compile()));
            Settings.Parts.Add(result.CreateMap);
            return result;
        }

        /// <summary>
        /// Describes a <see cref="FieldMapUpdatedAt{T}"/>.
        /// </summary>
        /// <param name="property">property getter expression</param>
        public AuditMapBuilder<T> UpdatedAt(Expression<Func<T, DateTime>> property)
        {
            var propInfo = property.GetPropInfo();
            var result = new AuditMapBuilder<T>(Settings, column => new FieldMapUpdatedAt<T>(column, propInfo.Name,
                ColumnLoader.CompileSetter<T, DateTime>(propInfo), property.Compile()));
            Settings.Parts.Add(result.CreateMap);
            return result;
        }

        /// <summary>
        /// Describes a <see cref="FieldMapUpdatedBy{T}"/>.
        /// </summary>
        /// <param name="property">property getter expression</param>
        public AuditMapBuilder<T> UpdatedBy(Expression<Func<T, string>> property)
        {
            var propInfo = property.GetPropInfo();
            var result = new AuditMapBuilder<T>(Settings, column => new FieldMapUpdatedBy<T>(column, propInfo.Name,
                ColumnLoader.CompileSetter<T, string>(propInfo), property.Compile()));
            Settings.Parts.Add(result.CreateMap);
            return result;
        }

        /// <summary>
        /// Describes a lookup. The next method has to be WithId.
        /// </summary>
        /// <typeparam name="TLookup">a type of the lookup</typeparam>
        /// <param name="property">property getter expression</param>
        public LookupIdBuilder<T, TLookup> Lookup<TLookup>(Expression<Func<T, TLookup>> property) where TLookup : class
        {
            return new LookupIdBuilder<T, TLookup>(Settings, property);
        }

        /// <summary>
        /// Describes a list of children.
        /// </summary>
        /// <typeparam name="TChild">a type of the children</typeparam>
        /// <param name="property">property getter expression</param>
        public ChildListMapBuilder<T, TChild> Children<TChild>(Expression<Func<T, IEnumerable<TChild>>> property)
            where TChild : class
        {
            var result = new ChildListMapBuilder<T, TChild>(Settings, property);
            Settings.Parts.Add(result.CreateMap);
            return result;
        }

        /// <summary>
        /// Describes a single child.
        /// </summary>
        /// <typeparam name="TChild">a type of the child</typeparam>
        /// <param name="property">property getter expression</param>
        public ChildMapBuilder<T, TChild> Child<TChild>(Expression<Func<T, TChild>> property) where TChild : class
        {
            var result = new ChildMapBuilder<T, TChild>(Settings, property);
            Settings.Parts.Add(result.CreateMap);
            return result;
        }

        /// <summary>
        /// Names a property that is not mapped. A property that is neither mapped nor ignored is an error,
        /// because it would silently keep its default value.
        /// </summary>
        /// <typeparam name="TProperty">a type of the property</typeparam>
        /// <param name="property">property getter expression</param>
        public EntityMapBuilder<T> Ignore<TProperty>(Expression<Func<T, TProperty>> property)
        {
            var propName = property.GetPropInfo().Name;
            Settings.Parts.Add(maps => maps.OtherProperties.Add(propName));
            return this;
        }

        /// <summary>
        /// Calls a method for every loaded instance, e.g. to calculate totals. It is called last, i.e. after the fields,
        /// the lookups and the children are loaded.
        /// </summary>
        /// <param name="afterLoad">a method to call</param>
        public EntityMapBuilder<T> AfterLoad(Action<T> afterLoad)
        {
            if (null == afterLoad) throw new ArgumentNullException(nameof(afterLoad));

            Settings.Parts.Add(maps => maps.AfterLoad += afterLoad);
            return this;
        }

        /// <summary>
        /// Sets a custom query that fetches one business object.
        /// </summary>
        /// <param name="queryToken">a token of the query</param>
        public EntityMapBuilder<T> WithFetchQuery(string queryToken)
        {
            Settings.FetchQueryToken = queryToken;
            return this;
        }

        /// <summary>
        /// Sets a custom query that fetches the children of one parent.
        /// </summary>
        /// <param name="queryToken">a token of the query</param>
        public EntityMapBuilder<T> WithFetchByParentQuery(string queryToken)
        {
            Settings.FetchByParentIdQueryToken = queryToken;
            return this;
        }

        /// <summary>
        /// Sets a custom query that fetches all the business objects.
        /// </summary>
        /// <param name="queryToken">a token of the query</param>
        public EntityMapBuilder<T> WithFetchAllQuery(string queryToken)
        {
            Settings.FetchAllQueryToken = queryToken;
            return this;
        }

        /// <summary>
        /// Sets a query that initializes a new business object.
        /// </summary>
        /// <param name="queryToken">a token of the query</param>
        public EntityMapBuilder<T> WithInitQuery(string queryToken)
        {
            Settings.InitQueryToken = queryToken;
            return this;
        }

        /// <summary>
        /// The update scopes are bit flags, i.e. several of them can be combined.
        /// </summary>
        public EntityMapBuilder<T> WithFlagScopes()
        {
            Settings.ScopeIsFlag = true;
            return this;
        }
    }
}
