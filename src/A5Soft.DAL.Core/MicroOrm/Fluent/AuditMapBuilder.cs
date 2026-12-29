using A5Soft.DAL.Core.MicroOrm.Core;
using A5Soft.DAL.Core.MicroOrm.Fluent.Internal;
using System;

namespace A5Soft.DAL.Core.MicroOrm.Fluent
{
    /// <summary>
    /// Describes a map of an audit field, e.g. <see cref="EntityMapBuilder{T}.InsertedAt"/>.
    /// </summary>
    /// <typeparam name="T">a type of the business object that is described</typeparam>
    public sealed class AuditMapBuilder<T> : EntityMapBuilder<T> where T : class
    {
        private readonly Func<string, OrmFieldMapBase<T>> _mapFactory;
        private string _dbFieldName;


        internal AuditMapBuilder(EntityMapSettings<T> settings, Func<string, OrmFieldMapBase<T>> mapFactory) : base(settings)
        {
            _mapFactory = mapFactory;
        }


        /// <summary>
        /// Sets the database column.
        /// </summary>
        /// <param name="dbFieldName">a name of the database field</param>
        public AuditMapBuilder<T> ForDatabaseColumn(string dbFieldName)
        {
            _dbFieldName = dbFieldName;
            return this;
        }


        internal void CreateMap(EntityMaps<T> maps)
        {
            maps.Fields.Add(_mapFactory(_dbFieldName));
        }
    }
}
