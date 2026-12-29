using System;
using System.Collections.Generic;
using A5Soft.DAL.Core;
using A5Soft.DAL.Core.MicroOrm;
using A5Soft.DAL.Core.MicroOrm.Core;

namespace A5Soft.DAL.SQLite
{
    /// <summary>
    /// SQLite implementation of micro ORM.
    /// </summary>
    public class SqliteOrmService : OrmServiceBase
    {
        /// <summary>
        /// Creates a new micro ORM for SQLite implementation.
        /// </summary>
        /// <param name="agent">an SQLite agent to use for ORM service</param>
        /// <param name="customPocoMaps">custom (type) maps for POCO business classes
        /// that are defined in a different class</param>
        /// <param name="lookupResolver">a resolver for lookup values</param>
        public SqliteOrmService(SqliteAgent agent, Dictionary<Type, Type> customPocoMaps,
            ILookupResolver lookupResolver)
            : base(agent, customPocoMaps, lookupResolver) { }


        /// <inheritdoc />
        public override string SqlImplementationId => SqliteAgent.ImplementationId;

        /// <summary>
        /// Quoted, because a property could be named as a reserved word, e.g. Order.
        /// </summary>
        protected override string GetAlias(string propName) => $"`{propName}`";
    }
}
