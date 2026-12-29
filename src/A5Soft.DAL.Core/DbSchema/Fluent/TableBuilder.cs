using System;
using System.Linq;

namespace A5Soft.DAL.Core.DbSchema.Fluent
{
    /// <summary>
    /// Describes a database table, see <see cref="SchemaFactory.Table"/>. It only fills a <see cref="TableSchema"/>.
    /// </summary>
    public class TableBuilder
    {
        internal TableBuilder(TableSchema table)
        {
            Table = table;
        }


        internal TableSchema Table { get; }


        /// <summary>
        /// Describes a field. The next method has to be the type of the field.
        /// </summary>
        /// <param name="name">a name of the field</param>
        public FieldTypeBuilder Field(string name)
        {
            if (name.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(name));
            if (Table.Fields.Any(f => f.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException($"{Table.Name}.{name} is described twice.");

            return new FieldTypeBuilder(Table, name);
        }
    }
}
