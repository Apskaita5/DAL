using System;

namespace A5Soft.DAL.MySql.Test.Entities
{
    public class ClientLookup
    {
        protected ClientLookup() { }

        public Guid? Id { get; protected set; }

        public string Name { get; protected set; }
    }
}
