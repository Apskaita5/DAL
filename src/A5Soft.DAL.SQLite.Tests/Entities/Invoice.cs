using System;
using System.Collections.Generic;

namespace A5Soft.DAL.SQLite.Test.Entities
{
    public class Invoice
    {
        public Guid? Id { get; set; }

        public string Number { get; set; }

        public ClientLookup Client { get; set; }

        public InvoiceNote Note { get; set; }

        public List<InvoiceLine> Lines { get; set; } = new List<InvoiceLine>();

        public List<InvoiceLine> DeletedLines { get; set; } = new List<InvoiceLine>();


        public static Invoice Create(string number, params string[] lines)
        {
            var result = new Invoice { Number = number };
            foreach (var line in lines) result.Lines.Add(new InvoiceLine { Description = line, Amount = 1.5m });
            return result;
        }
    }
}
