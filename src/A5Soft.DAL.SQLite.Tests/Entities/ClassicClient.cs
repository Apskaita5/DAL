using System;
using System.Collections.Generic;

namespace A5Soft.DAL.SQLite.Test.Entities
{
    /// <summary>
    /// A business object with a map class instead of a fluent map.
    /// </summary>
    public class ClassicClient
    {
        public Guid? Id { get; set; }

        public string Name { get; set; }

        public decimal Balance { get; set; }

        public DateTime InsertedAt { get; set; }

        public string InsertedBy { get; set; }

        public DateTime UpdatedAt { get; set; }

        public string UpdatedBy { get; set; }

        public List<ClassicAddress> Addresses { get; set; } = new List<ClassicAddress>();

        public List<ClassicAddress> DeletedAddresses { get; set; } = new List<ClassicAddress>();
    }
}
