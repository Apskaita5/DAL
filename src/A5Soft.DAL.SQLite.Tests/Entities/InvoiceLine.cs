namespace A5Soft.DAL.SQLite.Test.Entities
{
    public class InvoiceLine
    {
        public int? Id { get; set; }

        public string Description { get; set; }

        public decimal Amount { get; set; }

        public bool IsDirty { get; set; }
    }
}
