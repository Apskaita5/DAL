using System;

namespace A5Soft.DAL.SQLite.Test.Entities
{
    public class ClientLookup
    {
        protected ClientLookup() { }

        public Guid? Id { get; protected set; }

        public string Name { get; protected set; }
    }
}
