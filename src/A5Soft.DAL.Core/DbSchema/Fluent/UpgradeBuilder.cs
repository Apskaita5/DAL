using A5Soft.DAL.Core.MicroOrm;
using System;
using System.Collections.Generic;
using System.Linq;

namespace A5Soft.DAL.Core.DbSchema.Fluent
{
    /// <summary>
    /// Collects the changes of one version in their order, see <see cref="DbUpgrade"/>. Every change only calls the engine
    /// for its statements, and updates the known structure for the next change.
    /// </summary>
    /// <remarks>All the statements of a version are created before the first one is executed. Therefore a wrong name
    /// is found before anything is changed. For the same reason a table that is created by <see cref="ExecuteSql"/>
    /// is only known in the next version.</remarks>
    public sealed class UpgradeBuilder
    {
        private readonly List<Action<SchemaManagerBase, Schema, List<string>>> _changes
            = new List<Action<SchemaManagerBase, Schema, List<string>>>();


        internal UpgradeBuilder(Action<UpgradeBuilder> describe)
        {
            describe(this);
        }


        /// <summary>
        /// Creates a table. Describe it as it is in this version, i.e. do not use the current description
        /// of the table. Create the tables that it references first.
        /// </summary>
        /// <param name="tableName">a name of the table</param>
        /// <param name="describe">describes the fields</param>
        public UpgradeBuilder CreateTable(string tableName, Action<TableBuilder> describe)
        {
            if (null == describe) throw new ArgumentNullException(nameof(describe));

            var builder = SchemaFactory.Table(tableName);
            describe(builder);
            var table = builder.Table;
            CheckErrors(table.GetDataErrorsString());

            return Add((manager, schema, statements) =>
            {
                CheckNewTable(schema, table.Name);
                statements.AddRange(manager.GetCreateTableStatements(table));
                schema.Tables.Add(table);
                foreach (var field in table.Fields) CheckNewIndex(schema, field);
            });
        }

        /// <summary>
        /// Drops a table with all its data.
        /// </summary>
        /// <param name="tableName">a name of the table</param>
        public UpgradeBuilder DropTable(string tableName)
        {
            return Add((manager, schema, statements) =>
            {
                var table = FindTable(schema, tableName);
                CheckNotReferenced(schema.Tables.Where(t => t != table), table.Name);
                statements.AddRange(manager.GetDropTableStatements(table));
                schema.Tables.Remove(table);
            });
        }

        /// <summary>
        /// Renames a table. The foreign keys to it stay valid.
        /// </summary>
        /// <param name="tableName">a name of the table</param>
        /// <param name="newName">a new name of the table</param>
        public UpgradeBuilder RenameTable(string tableName, string newName)
        {
            if (newName.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(newName));

            return Add((manager, schema, statements) =>
            {
                var table = FindTable(schema, tableName);
                CheckNewTable(schema, newName);
                statements.AddRange(manager.GetRenameTableStatements(table, newName.Trim()));
                foreach (var field in GetReferences(schema.Tables, table.Name).ToList()) field.RefTable = newName;
                table.Name = newName;
            });
        }

        /// <summary>
        /// Adds a field. If it cannot be null, the existing rows get an empty value, e.g. 0 or an empty text. Therefore a field
        /// with a foreign key or a unique index has to be nullable; if necessary, set the values by <see cref="ExecuteSql"/>
        /// and make it not nullable by <see cref="AlterField"/>.
        /// </summary>
        /// <param name="tableName">a name of the table</param>
        /// <param name="fieldName">a name of the field</param>
        /// <param name="describe">describes the field, e.g. f => f.VarChar(50).Nullable()</param>
        public UpgradeBuilder AddField(string tableName, string fieldName, Func<FieldTypeBuilder, FieldBuilder> describe)
        {
            var newField = DescribeField(tableName, fieldName, describe);
            // the database only refuses it if the table has rows, i.e. most likely not until the upgrade of a customer
            if (newField.NotNull && (newField.IndexType == IndexType.ForeignKey || newField.IndexType == IndexType.Unique))
                throw new InvalidOperationException($"{tableName}.{fieldName}: a new field with a foreign key or a unique index"
                    + " has to be Nullable, because all the existing rows get the same value. Set the values by ExecuteSql,"
                    + " then use AlterField.");

            return Add((manager, schema, statements) =>
            {
                var table = FindTable(schema, tableName);
                CheckNewField(table, newField.Name);
                statements.AddRange(manager.GetAddFieldStatements(table, newField));
                table.Fields.Add(newField);
                CheckNewIndex(schema, newField);
            });
        }

        /// <summary>
        /// Changes the type and the options of a field. Describe it completely, but without its index,
        /// which stays as it is. If the existing values could be invalid, e.g. nulls in a field that cannot be null any more,
        /// change them first by <see cref="ExecuteSql"/>, otherwise the upgrade fails for the databases that have them.
        /// </summary>
        /// <param name="tableName">a name of the table</param>
        /// <param name="fieldName">a name of the field</param>
        /// <param name="describe">describes the field, e.g. f => f.VarChar(100)</param>
        public UpgradeBuilder AlterField(string tableName, string fieldName, Func<FieldTypeBuilder, FieldBuilder> describe)
        {
            var newField = DescribeField(tableName, fieldName, describe);
            if (newField.IndexType != IndexType.None) throw new InvalidOperationException(
                $"{tableName}.{fieldName}: AlterField does not change an index, use DropIndex and AddIndex.");

            return Add((manager, schema, statements) =>
            {
                var table = FindTable(schema, tableName);
                var field = FindField(table, fieldName);
                newField.IndexType = field.IndexType;
                newField.IndexName = field.IndexName;
                newField.RefTable = field.RefTable;
                newField.RefField = field.RefField;
                newField.OnDeleteForeignKey = field.OnDeleteForeignKey;
                newField.OnUpdateForeignKey = field.OnUpdateForeignKey;
                CheckErrors(newField.GetForeignKeyError(schema.Tables));
                statements.AddRange(manager.GetAlterFieldStatements(table, field, newField));
                table.Fields[table.Fields.IndexOf(field)] = newField;
            });
        }

        /// <summary>
        /// Drops a field with its data and its index.
        /// </summary>
        /// <param name="tableName">a name of the table</param>
        /// <param name="fieldName">a name of the field</param>
        public UpgradeBuilder DropField(string tableName, string fieldName)
        {
            return Add((manager, schema, statements) =>
            {
                var table = FindTable(schema, tableName);
                var field = FindField(table, fieldName);
                CheckNotReferenced(schema.Tables, table.Name, field.Name);
                statements.AddRange(manager.GetDropFieldStatements(table, field));
                table.Fields.Remove(field);
            });
        }

        /// <summary>
        /// Renames a field. Its index and the foreign keys to it stay valid.
        /// </summary>
        /// <param name="tableName">a name of the table</param>
        /// <param name="fieldName">a name of the field</param>
        /// <param name="newName">a new name of the field</param>
        public UpgradeBuilder RenameField(string tableName, string fieldName, string newName)
        {
            if (newName.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(newName));

            return Add((manager, schema, statements) =>
            {
                var table = FindTable(schema, tableName);
                var field = FindField(table, fieldName);
                CheckNewField(table, newName);
                statements.AddRange(manager.GetRenameFieldStatements(table, field, newName.Trim()));
                foreach (var reference in GetReferences(schema.Tables, table.Name, field.Name).ToList())
                    reference.RefField = newName;
                field.Name = newName;
            });
        }

        /// <summary>
        /// Adds an index to a field.
        /// </summary>
        /// <param name="tableName">a name of the table</param>
        /// <param name="fieldName">a name of the field</param>
        /// <param name="indexName">a name of the index; table_field_idx by default</param>
        public UpgradeBuilder AddIndex(string tableName, string fieldName, string indexName = null)
            => AddIndex(tableName, fieldName, f => f.Index(indexName));

        /// <summary>
        /// Adds a unique index to a field. The upgrade fails for the databases that have the same value twice; if it is possible,
        /// change the values first by <see cref="ExecuteSql"/>.
        /// </summary>
        /// <param name="tableName">a name of the table</param>
        /// <param name="fieldName">a name of the field</param>
        /// <param name="indexName">a name of the index; table_field_idx by default</param>
        public UpgradeBuilder AddUniqueIndex(string tableName, string fieldName, string indexName = null)
            => AddIndex(tableName, fieldName, f => f.UniqueIndex(indexName));

        /// <summary>
        /// Makes a foreign key of a field, see <see cref="FieldBuilder.ForeignKey"/>. The upgrade fails for the databases that
        /// have values without a referenced row; if it is possible, change them first by <see cref="ExecuteSql"/>.
        /// </summary>
        /// <param name="tableName">a name of the table</param>
        /// <param name="fieldName">a name of the field</param>
        /// <param name="refTable">a name of the referenced table</param>
        /// <param name="refField">a name of the referenced field</param>
        /// <param name="onDelete">what happens when the referenced row is deleted</param>
        /// <param name="onUpdate">what happens when the key of the referenced row is changed</param>
        /// <param name="indexName">a name of the foreign key; table_field_fk by default</param>
        public UpgradeBuilder AddForeignKey(string tableName, string fieldName, string refTable, string refField,
            ForeignKeyActionType onDelete = ForeignKeyActionType.Restrict,
            ForeignKeyActionType onUpdate = ForeignKeyActionType.Cascade, string indexName = null)
            => AddIndex(tableName, fieldName, f => f.ForeignKey(refTable, refField, onDelete, onUpdate, indexName));

        /// <summary>
        /// Drops the index or the foreign key of a field. The primary key cannot be dropped.
        /// </summary>
        /// <param name="tableName">a name of the table</param>
        /// <param name="fieldName">a name of the field</param>
        public UpgradeBuilder DropIndex(string tableName, string fieldName)
        {
            return Add((manager, schema, statements) =>
            {
                var table = FindTable(schema, tableName);
                var field = FindField(table, fieldName);
                if (field.IndexType == IndexType.None || field.IndexType == IndexType.Primary)
                    throw new InvalidOperationException($"{table.Name}.{field.Name} does not have an index to drop.");
                statements.AddRange(manager.GetDropIndexStatements(table, field));
                field.IndexType = field.IndexType == IndexType.ForeignPrimary ? IndexType.Primary : IndexType.None;
            });
        }

        /// <summary>
        /// Executes a statement of the SQL dictionary, i.e. every engine has its own text. It cannot have parameters.
        /// Do not add fields of the MySql types BIT, SET, YEAR or a spatial one, because the DAL does not know them, i.e.
        /// could not read the structure for the next upgrade.
        /// </summary>
        /// <param name="token">a token of the statement</param>
        public UpgradeBuilder ExecuteSql(string token)
        {
            if (token.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(token));

            return Add((manager, schema, statements) => statements.Add(manager.GetSqlStatement(token)));
        }

        #region Private helpers

        /// <summary>
        /// Gets the statements of all the changes.
        /// </summary>
        /// <param name="manager">a schema manager of the engine</param>
        /// <param name="schema">an actual structure of the database; it is changed by the method</param>
        internal List<string> GetStatements(SchemaManagerBase manager, Schema schema)
        {
            var result = new List<string>();
            foreach (var change in _changes) change(manager, schema, result);
            return result;
        }

        private UpgradeBuilder Add(Action<SchemaManagerBase, Schema, List<string>> change)
        {
            _changes.Add(change);
            return this;
        }

        private UpgradeBuilder AddIndex(string tableName, string fieldName, Action<FieldBuilder> describe)
        {
            return Add((manager, schema, statements) =>
            {
                var table = FindTable(schema, tableName);
                var field = FindField(table, fieldName);
                var newField = field.GetCopy();
                describe(new FieldBuilder(table, newField));
                CheckErrors(newField.GetDataErrorsString());
                statements.AddRange(manager.GetAddIndexStatements(table, newField));
                table.Fields[table.Fields.IndexOf(field)] = newField;
                CheckNewIndex(schema, newField);
            });
        }

        private static FieldSchema DescribeField(string tableName, string fieldName,
            Func<FieldTypeBuilder, FieldBuilder> describe)
        {
            if (null == describe) throw new ArgumentNullException(nameof(describe));

            var builder = SchemaFactory.Table(tableName);
            describe(builder.Field(fieldName));
            CheckErrors(builder.Table.GetDataErrorsString());

            return builder.Table.Fields.Count == 1 ? builder.Table.Fields[0] : throw new InvalidOperationException(
                $"{tableName}.{fieldName}: describe one field at a time.");
        }

        private static TableSchema FindTable(Schema schema, string tableName)
            => schema.Tables.FirstOrDefault(t => t.Name.EqualsByConvention(tableName))
                ?? throw new InvalidOperationException($"There is no table {tableName}.");

        private static FieldSchema FindField(TableSchema table, string fieldName)
            => table.Fields.FirstOrDefault(f => f.Name.EqualsByConvention(fieldName))
                ?? throw new InvalidOperationException($"There is no field {table.Name}.{fieldName}.");

        private static void CheckNewTable(Schema schema, string tableName)
        {
            if (tableName.EqualsByConvention(SchemaManagerBase.VersionTableName)) throw new InvalidOperationException(
                $"The name {tableName} is reserved.");
            if (schema.Tables.Any(t => t.Name.EqualsByConvention(tableName))) throw new InvalidOperationException(
                $"Table {tableName} already exists.");
        }

        private static void CheckNewField(TableSchema table, string fieldName)
        {
            if (table.Fields.Any(f => f.Name.EqualsByConvention(fieldName))) throw new InvalidOperationException(
                $"Field {table.Name}.{fieldName} already exists.");
        }

        private static void CheckNewIndex(Schema schema, FieldSchema newField)
        {
            if (newField.IndexType == IndexType.None || newField.IndexType == IndexType.Primary) return;

            CheckErrors(newField.GetForeignKeyError(schema.Tables));

            if (schema.Tables.SelectMany(t => t.Fields).Any(f => f != newField && f.IndexType != IndexType.None
                && f.IndexType != IndexType.Primary && f.IndexName.EqualsByConvention(newField.IndexName)))
                throw new InvalidOperationException($"Index {newField.IndexName} already exists, set another name.");
        }

        private static void CheckNotReferenced(IEnumerable<TableSchema> tables, string refTable, string refField = null)
        {
            var reference = GetReferences(tables, refTable, refField).FirstOrDefault();
            if (null != reference) throw new InvalidOperationException(
                $"{refTable} is referenced by the foreign key {reference.IndexName}, drop it first.");
        }

        private static IEnumerable<FieldSchema> GetReferences(IEnumerable<TableSchema> tables, string refTable,
            string refField = null)
        {
            return tables.SelectMany(t => t.Fields).Where(f =>
                (f.IndexType == IndexType.ForeignKey || f.IndexType == IndexType.ForeignPrimary)
                && f.RefTable.EqualsByConvention(refTable)
                && (null == refField || f.RefField.EqualsByConvention(refField)));
        }

        private static void CheckErrors(string errors)
        {
            if (!errors.IsNullOrWhiteSpace()) throw new InvalidOperationException(errors);
        }

        #endregion
    }
}
