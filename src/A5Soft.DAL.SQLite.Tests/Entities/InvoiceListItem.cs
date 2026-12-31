using System;
using System.Collections.Generic;

namespace A5Soft.DAL.SQLite.Test.Entities
{
    public class InvoiceListItem
    {
        public Guid Id { get; set; }

        public string Number { get; set; }

        public List<InvoiceLineListItem> Lines { get; set; }
    }
}
