using A5Soft.DAL.Core.MicroOrm;
using A5Soft.DAL.Core.MicroOrm.Core;
using System;
using System.Collections.Generic;

namespace A5Soft.DAL.MySql
{
    /// <summary>
    /// MySql implementation of micro ORM.
    /// </summary>
    public class MySqlOrmService : OrmServiceBase
    {
        /// <summary>
        /// Creates a new micro ORM for MySql implementation.
        /// </summary>
        /// <param name="agent">a MySql agent to use for ORM service</param>
        /// <param name="customPocoMaps">custom (type) maps for POCO business classes
        /// that are defined in a different class</param>
        /// <param name="lookupResolver">a resolver for lookup values</param>
        public MySqlOrmService(MySqlAgent agent, Dictionary<Type, Type> customPocoMaps,
            ILookupResolver lookupResolver)
            : base(agent, customPocoMaps, lookupResolver) { }


        /// <inheritdoc />
        public override string SqlImplementationId => MySqlAgent.ImplementationId;

        /// <summary>
        /// Quoted, because a property could be named as a reserved word, e.g. Order.
        /// </summary>
        protected override string GetAlias(string propName) => $"`{propName}`";
    }
}
