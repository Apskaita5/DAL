using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using A5Soft.DAL.Core;
using A5Soft.DAL.Core.DbSchema;
using A5Soft.DAL.Core.MicroOrm;
using Microsoft.Data.Sqlite;

namespace A5Soft.DAL.SQLite
{
    /// <summary>
    /// Manages SQLite database schema (creates, drops, extracts schema, checks for errors against gauge schema,
    /// upgrades by code, clones database)
    /// </summary>
    public class SqliteSchemaManager : SchemaManagerBase
    {
        /// <summary>
        /// Creates a new SQLite database schema manager.
        /// </summary>
        /// <param name="agent">an SQLite agent to use for schema management</param>
        public SqliteSchemaManager(SqliteAgent agent) : base(agent) { }


        /// <summary>
        /// Gets an id of the concrete SQL implementation, i.e. sqlite.
        /// The id is used to check for SqlAgent implementation mismatch.
        /// </summary>
        public override string SqlImplementationId => SqliteAgent.ImplementationId;

        /// <inheritdoc />
        /// <remarks>There is only one type for the decimals, the texts, the binary data and the generated keys.</remarks>
        protected override bool IsActualSchemaComplete => false;

        #region Create And Drop Database

        /// <summary>
        /// Gets an SQL script to create a database for the dbSchema specified.
        /// </summary>
        /// <param name="schema">the database schema to get the create database script for</param>
        public override string GetCreateDatabaseSql(Schema schema)
        {
            CheckSchema(schema);

            return string.Join(Environment.NewLine, schema.GetTablesInCreateOrder().SelectMany(GetCreateTableStatements));
        }

        /// <summary>
        /// Creates a new database.
        /// </summary>
        /// <param name="schema">a DbSchema to use for the new database</param>
        /// <exception cref="ArgumentException">Database schema should contain at least one table.</exception>
        /// <exception cref="InvalidOperationException">The file already contains tables.</exception>
        public override async Task CreateDatabaseAsync(Schema schema)
        {
            CheckSchema(schema);
            // otherwise the tables would be added to a database of another app, if the path is wrong
            if (await Agent.DatabaseExistsAsync().ConfigureAwait(false)
                && !await Agent.DatabaseEmptyAsync().ConfigureAwait(false)) throw new InvalidOperationException(
                $"Database {Agent.CurrentDatabase} already exists.");

            await ExecuteUpgradeAsync(schema.GetTablesInCreateOrder().SelectMany(GetCreateTableStatements).ToArray())
                .ConfigureAwait(false);
        }

        /// <inheritdoc />
        public override async Task InitDatabaseAsync(Schema schema)
        {
            CheckSchema(schema);

            if (!await Agent.DatabaseExistsAsync().ConfigureAwait(false)
                || await Agent.DatabaseEmptyAsync().ConfigureAwait(false))
            {
                await CreateDatabaseAsync(schema).ConfigureAwait(false);
                return;
            }

            var errors = await GetDbSchemaErrorsAsync(schema).ConfigureAwait(false);
            var statements = errors.Where(e => e.IsRepairable).SelectMany(e => e.SqlStatementsToRepair).ToArray();
            if (statements.Length > 0) await ExecuteUpgradeAsync(statements).ConfigureAwait(false);
        }

        /// <summary>
        /// Drops (deletes) the database specified.
        /// </summary>
        /// <exception cref="InvalidOperationException">Cannot drop database while transaction is in progress.</exception>
        /// <exception cref="IOException">The specified file is in use.</exception>
        /// <exception cref="UnauthorizedAccessException">The caller does not have the required permission
        /// or the path specified a read-only file.</exception>
        public override Task DropDatabaseAsync()
        {
            CheckNoTransaction("drop a database");

            // otherwise the file is in use
            SqliteConnection.ClearAllPools();

            var path = Agent.CurrentDatabase.Trim();
            foreach (var file in new[] { path, path + "-journal", path + "-wal", path + "-shm" }) File.Delete(file);

            return Task.CompletedTask;
        }

        /// <inheritdoc />
        protected override Task ExecuteUpgradeAsync(string[] statements)
            => ((SqliteAgent)Agent).ExecuteStructureChangeAsync(statements);

        private static void CheckSchema(Schema schema)
        {
            if (null == schema) throw new ArgumentNullException(nameof(schema));
            if (schema.Tables.Count < 1) throw new ArgumentException(
                "Database schema should contain at least one table.", nameof(schema));
            // a name of an index is unique within the database, not only within the table
            var duplicates = schema.GetDuplicateIndexNames();
            if (duplicates.Count > 0) throw new ArgumentException("SQLite needs index names that are unique within the"
                + $" database, but these are not: {string.Join(", ", duplicates)}. Change them, e.g. by"
                + " Schema.SetSafeIndexNames.", nameof(schema));
            // SQLite does not notice a wrong name until a row is inserted
            var foreignKeyErrors = schema.GetForeignKeyErrors();
            if (foreignKeyErrors.Count > 0) throw new ArgumentException(
                string.Join(Environment.NewLine, foreignKeyErrors), nameof(schema));
        }

        private void CheckNoTransaction(string action)
        {
            if (Agent.IsTransactionInProgress) throw new InvalidOperationException(
                $"Cannot {action} while a transaction is in progress.");
        }

        #endregion

        #region GetDbSchemaAsync Implementation

        /// <summary>
        /// Gets a <see cref="Schema">DbSchema</see> instance (a canonical database description) 
        /// for the current database.
        /// </summary>
        /// <param name="cancellationToken">a cancellation token (if any)</param>
        /// <remarks>Views, as well as indexes and foreign keys that consist of several fields, are not included,
        /// because a schema cannot describe them.</remarks>
        public override async Task<Schema> GetDbSchemaAsync(CancellationToken cancellationToken = default)
        {
            CheckNoTransaction("get schema");

            var tables = await Agent.FetchTableRawAsync(@"
                SELECT name AS TABLE_NAME, sql AS CREATE_STATEMENT
                FROM sqlite_master
                WHERE type = 'table' AND name NOT GLOB 'sqlite_*'
                ORDER BY name", null, cancellationToken)
                .ConfigureAwait(false);

            var fields = await Agent.FetchTableRawAsync(@"
                SELECT t.name AS TABLE_NAME, f.name AS FIELD_NAME, f.type AS FIELD_TYPE, f.`notnull` AS NOT_NULL,
                    f.pk AS IS_PRIMARY
                FROM sqlite_master t JOIN pragma_table_info(t.name) f
                WHERE t.type = 'table'
                ORDER BY t.name, f.cid", null, cancellationToken)
                .ConfigureAwait(false);

            // unique first, because only one index per field could be described
            var indexes = await Agent.FetchTableRawAsync(@"
                SELECT t.name AS TABLE_NAME, MIN(f.name) AS FIELD_NAME, i.name AS INDEX_NAME, i.`unique` AS IS_UNIQUE
                FROM sqlite_master t JOIN pragma_index_list(t.name) i JOIN pragma_index_xinfo(i.name) f
                WHERE t.type = 'table' AND i.origin = 'c' AND i.partial = 0 AND f.key = 1
                GROUP BY t.name, i.name
                HAVING COUNT(*) = 1 AND COUNT(f.name) = 1 AND MIN(f.coll) = 'BINARY'
                ORDER BY i.`unique` DESC, i.name", null, cancellationToken)
                .ConfigureAwait(false);

            var foreignKeys = await Agent.FetchTableRawAsync(@"
                SELECT t.name AS TABLE_NAME, MIN(f.`from`) AS FIELD_NAME, MIN(f.`table`) AS REF_TABLE,
                    MIN(f.`to`) AS REF_FIELD, MIN(f.on_update) AS UPDATE_RULE, MIN(f.on_delete) AS DELETE_RULE
                FROM sqlite_master t JOIN pragma_foreign_key_list(t.name) f
                WHERE t.type = 'table'
                GROUP BY t.name, f.id
                HAVING COUNT(*) = 1 AND COUNT(f.`to`) = 1", null, cancellationToken)
                .ConfigureAwait(false);

            var fieldsByTable = fields.Rows.ToLookup(r => r.GetString("TABLE_NAME"), StringComparer.OrdinalIgnoreCase);
            var indexesByField = indexes.Rows.ToLookup(GetFieldKey, StringComparer.OrdinalIgnoreCase);
            var foreignKeysByField = foreignKeys.Rows.ToLookup(GetFieldKey, StringComparer.OrdinalIgnoreCase);

            var result = new Schema { Description = $"DB schema for the SQLite database {Agent.CurrentDatabase}." };

            foreach (var row in tables.Rows)
            {
                var table = new TableSchema { Name = row.GetString("TABLE_NAME") };
                var hasAutoincrement = row.GetString("CREATE_STATEMENT")
                    .ContainsByConvention("PRIMARY KEY AUTOINCREMENT");

                foreach (var fieldRow in fieldsByTable[table.Name])
                {
                    var key = GetFieldKey(fieldRow);
                    table.Fields.Add(GetFieldSchema(fieldRow, hasAutoincrement, indexesByField[key].FirstOrDefault(),
                        foreignKeysByField[key].FirstOrDefault()));
                }

                result.Tables.Add(table);
            }

            return result;
        }

        private static string GetFieldKey(LightDataRow row)
            => $"{row.GetString("TABLE_NAME")}.{row.GetString("FIELD_NAME")}";

        private static FieldSchema GetFieldSchema(LightDataRow row, bool tableHasAutoincrement, LightDataRow index,
            LightDataRow foreignKey)
        {
            // e.g. VARCHAR(50)
            var nativeType = row.GetString("FIELD_TYPE").Split('(', ')');
            var isPrimary = row.GetInt32("IS_PRIMARY") > 0;

            var result = new FieldSchema
            {
                Name = row.GetString("FIELD_NAME"),
                DataType = GetDataType(nativeType[0]),
                // not a number for e.g. DECIMAL(10, 2) in a table that was made by hand
                Length = nativeType.Length > 1 && int.TryParse(nativeType[1], out var length) ? length : 0,
                NotNull = row.GetInt32("NOT_NULL") > 0,
                // SQLite does not have unsigned fields
                Unsigned = false,
                // only possible for a primary key
                Autoincrement = isPrimary && tableHasAutoincrement
            };

            if (null != index)
            {
                result.IndexType = index.GetInt32("IS_UNIQUE") > 0 ? IndexType.Unique : IndexType.Simple;
                result.IndexName = index.GetString("INDEX_NAME");
            }

            if (isPrimary) result.IndexType = IndexType.Primary;

            if (null != foreignKey)
            {
                result.IndexType = isPrimary ? IndexType.ForeignPrimary : IndexType.ForeignKey;
                if (null == index) result.SetSafeIndexName(row.GetString("TABLE_NAME"));
                result.RefTable = foreignKey.GetString("REF_TABLE");
                result.RefField = foreignKey.GetString("REF_FIELD");
                result.OnUpdateForeignKey = GetActionType(foreignKey.GetString("UPDATE_RULE"));
                result.OnDeleteForeignKey = GetActionType(foreignKey.GetString("DELETE_RULE"));
            }

            return result;
        }

        private static DbDataType GetDataType(string nativeType)
        {
            var type = nativeType.Trim().ToUpperInvariant();

            switch (type)
            {
                case "BLOB": return DbDataType.Blob;
                case "DATE": return DbDataType.Date;
                case "DATETIME": return DbDataType.DateTime;
                case "TIME": return DbDataType.Time;
                case "DECIMAL": return DbDataType.Decimal;
                case "DOUBLE": return DbDataType.Double;
                case "FLOAT": return DbDataType.Float;
                case "REAL": return DbDataType.Real;
                case "INT":
                case "INTEGER": return DbDataType.Integer;
                case "BIGINT": return DbDataType.IntegerBig;
                case "MEDIUMINT": return DbDataType.IntegerMedium;
                case "SMALLINT": return DbDataType.IntegerSmall;
                case "TINYINT": return DbDataType.IntegerTiny;
                case "TEXT": return DbDataType.Text;
                case "VARCHAR": return DbDataType.VarChar;
            }

            // a field that was added by an SQL statement; SQLite accepts any name of a type and decides by the same rules how
            // the values are stored, i.e. they stay the same if the table is replaced
            if (type.Contains("INT")) return DbDataType.IntegerBig;
            if (type.Contains("CHAR") || type.Contains("CLOB") || type.Contains("TEXT")) return DbDataType.Text;
            if (type.Contains("BLOB") || type.Length < 1) return DbDataType.Blob;
            if (type.Contains("REAL") || type.Contains("FLOA") || type.Contains("DOUB")) return DbDataType.Double;
            return DbDataType.Decimal;
        }

        private static ForeignKeyActionType GetActionType(string rule)
        {
            if (rule.EqualsByConvention("CASCADE")) return ForeignKeyActionType.Cascade;
            if (rule.EqualsByConvention("SET NULL")) return ForeignKeyActionType.SetNull;
            return ForeignKeyActionType.Restrict;
        }

        #endregion

        #region GetDbSchemaErrors Implementation

        /// <summary>
        /// Compares the actualSchema definition to the gaugeSchema definition and returns
        /// a list of DbSchema errors, i.e. inconsistencies found and SQL statements to repair them.
        /// </summary>
        /// <param name="gaugeSchema">the gauge schema definition to compare the actualSchema against</param>
        /// <param name="actualSchema">the schema to check for inconsistencies (and repair)</param>
        /// <remarks>SQLite can only add fields and indexes. For any other change the whole table is replaced,
        /// therefore all such differences of a table are returned as a single error.</remarks>
        public override List<SchemaError> GetDbSchemaErrors(Schema gaugeSchema, Schema actualSchema)
        {
            CheckSchema(gaugeSchema);
            if (null == actualSchema) throw new ArgumentNullException(nameof(actualSchema));
            CheckNoTransaction("get schema errors");

            var result = new List<SchemaError>();

            // referenced tables first
            foreach (var gaugeTable in gaugeSchema.GetTablesInCreateOrder())
            {
                var actualTable = actualSchema.Tables.FirstOrDefault(t => t.Name.EqualsByConvention(gaugeTable.Name));

                if (null == actualTable) result.Add(GetDbSchemaError(SchemaErrorType.TableMissing,
                    $"Table {gaugeTable.Name} missing.", gaugeTable.Name, GetCreateTableStatements(gaugeTable).ToArray()));
                else result.AddRange(GetTableErrors(gaugeTable, actualTable));
            }

            // referenced tables last
            foreach (var actualTable in actualSchema.GetTablesInCreateOrder().AsEnumerable().Reverse())
            {
                if (!gaugeSchema.Tables.Any(t => t.Name.EqualsByConvention(actualTable.Name)))
                    result.Add(GetDbSchemaError(SchemaErrorType.TableObsolete, $"Table {actualTable.Name} is obsolete.",
                        actualTable.Name, GetDropTableStatements(actualTable).ToArray()));
            }

            return result.OrderBy(e => (int)e.ErrorType).ToList();
        }

        private List<SchemaError> GetTableErrors(TableSchema gaugeTable, TableSchema actualTable)
        {
            var result = new List<SchemaError>();
            var reasonsToRebuild = new List<string>();

            foreach (var gaugeField in gaugeTable.Fields)
            {
                var actualField = actualTable.Fields.FirstOrDefault(f => f.Name.EqualsByConvention(gaugeField.Name));

                if (null == actualField)
                {
                    var description = $"Field {gaugeField.Name} in table {gaugeTable.Name} missing.";
                    if (CanAddField(gaugeField)) result.Add(GetDbSchemaError(SchemaErrorType.FieldMissing, description,
                        gaugeTable.Name, gaugeField.Name, GetAddFieldStatements(actualTable, gaugeField).ToArray()));
                    else reasonsToRebuild.Add(description);
                }
                else if (GetFieldDefinition(gaugeField) != GetFieldDefinition(actualField))
                {
                    reasonsToRebuild.Add($"Table {gaugeTable.Name} field {actualField.Name} definition is obsolete.");
                }
                // foreign keys are the same here, because they are a part of the definition
                else if (gaugeField.IndexType != actualField.IndexType)
                {
                    result.Add(GetDbSchemaError(SchemaErrorType.IndexObsolete,
                        $"Table {gaugeTable.Name} field {actualField.Name} index definition is obsolete.",
                        gaugeTable.Name, gaugeField.Name, GetDropIndexStatements(actualTable, actualField)
                            .Concat(GetAddIndexStatements(actualTable, gaugeField)).ToArray()));
                }
            }

            foreach (var actualField in actualTable.Fields)
            {
                if (!gaugeTable.Fields.Any(f => f.Name.EqualsByConvention(actualField.Name)))
                    reasonsToRebuild.Add($"Field {actualField.Name} in table {actualTable.Name} is obsolete.");
            }

            if (reasonsToRebuild.Count < 1) return result;

            // includes all the other differences
            return new List<SchemaError>
            {
                GetDbSchemaError(SchemaErrorType.FieldDefinitionObsolete,
                    string.Join(" ", reasonsToRebuild.Concat(result.Select(e => e.Description))), gaugeTable.Name,
                    GetRebuildTableStatements(actualTable, gaugeTable.Fields).ToArray())
            };
        }

        #endregion

        #region Statements

        /// <summary>
        /// The first statement of the replacement of a table that depends on the names: the other tables, views etc.
        /// should reference the new table by the same name.
        /// </summary>
        internal const string ReplaceTableStart = "PRAGMA legacy_alter_table = ON;";

        /// <summary>
        /// The end of the replacement of a table, i.e. all the indexes that a schema describes are created already.
        /// </summary>
        internal const string ReplaceTableEnd = "PRAGMA legacy_alter_table = OFF;";

        /// <inheritdoc />
        /// <remarks>If another instance of the app has already changed the version, the new one is null, which is an error,
        /// i.e. nothing is changed twice.</remarks>
        protected override string GetVersionStatement(string app, int? version, int newVersion)
            => null == version ? base.GetVersionStatement(app, version, newVersion)
                : $"UPDATE {VersionTableName} SET version = CASE version WHEN {version} THEN {newVersion} END WHERE app = '{app}';";

        /// <inheritdoc />
        protected override List<string> GetCreateTableStatements(TableSchema table)
        {
            var result = new List<string>
                { $"CREATE TABLE {Quote(table.Name)}({string.Join(", ", table.Fields.Select(GetFieldDefinition))});" };
            result.AddRange(table.Fields.SelectMany(f => GetIndexStatements(table, f)));
            return result;
        }

        /// <inheritdoc />
        protected override List<string> GetDropTableStatements(TableSchema table)
            => new List<string> { $"DROP TABLE {Quote(table.Name)};" };

        /// <inheritdoc />
        protected override List<string> GetRenameTableStatements(TableSchema table, string newName)
            => new List<string> { $"ALTER TABLE {Quote(table.Name)} RENAME TO {Quote(newName)};" };

        /// <inheritdoc />
        protected override List<string> GetAddFieldStatements(TableSchema table, FieldSchema newField)
        {
            if (!CanAddField(newField)) return GetRebuildTableStatements(table, table.Fields.Append(newField));

            // the existing rows need a value
            var defaultValue = newField.NotNull ? $" DEFAULT {GetDefaultValue(newField)}" : "";

            var result = new List<string>
                { $"ALTER TABLE {Quote(table.Name)} ADD COLUMN {GetFieldDefinition(newField)}{defaultValue};" };
            result.AddRange(GetIndexStatements(table, newField));
            return result;
        }

        /// <inheritdoc />
        protected override List<string> GetAlterFieldStatements(TableSchema table, FieldSchema field, FieldSchema newField)
        {
            // e.g. all the texts are the same type
            if (GetFieldDefinition(field) == GetFieldDefinition(newField)) return new List<string>();

            return GetRebuildTableStatements(table, table.Fields.Select(f => f == field ? newField : f));
        }

        /// <inheritdoc />
        protected override List<string> GetDropFieldStatements(TableSchema table, FieldSchema field)
            => GetRebuildTableStatements(table, table.Fields.Where(f => f != field));

        /// <inheritdoc />
        protected override List<string> GetRenameFieldStatements(TableSchema table, FieldSchema field, string newName)
            => new List<string>
                { $"ALTER TABLE {Quote(table.Name)} RENAME COLUMN {Quote(field.Name)} TO {Quote(newName)};" };

        /// <inheritdoc />
        protected override List<string> GetAddIndexStatements(TableSchema table, FieldSchema newField)
        {
            if (!IsForeignKey(newField)) return GetIndexStatements(table, newField);

            return GetRebuildTableStatements(table,
                table.Fields.Select(f => f.Name.EqualsByConvention(newField.Name) ? newField : f));
        }

        /// <inheritdoc />
        protected override List<string> GetDropIndexStatements(TableSchema table, FieldSchema field)
        {
            if (field.IndexType == IndexType.Simple || field.IndexType == IndexType.Unique)
                return new List<string> { $"DROP INDEX {Quote(field.IndexName)};" };
            if (!IsForeignKey(field)) return new List<string>();

            var newField = field.GetCopy();
            newField.IndexType = IsPrimaryKey(field) ? IndexType.Primary : IndexType.None;
            return GetRebuildTableStatements(table, table.Fields.Select(f => f == field ? newField : f));
        }

        /// <summary>
        /// Replaces the table with a new one that has the fields specified, see "Making Other Kinds Of Table Schema
        /// Changes" in the SQLite documentation.
        /// </summary>
        private List<string> GetRebuildTableStatements(TableSchema table, IEnumerable<FieldSchema> newFields)
        {
            var newTable = new TableSchema { Name = table.Name, Fields = newFields.ToList() };
            var temporaryName = Quote(table.Name + "__new");

            var names = new List<string>();
            var values = new List<string>();
            foreach (var field in newTable.Fields)
            {
                var exists = table.Fields.Any(f => f.Name.EqualsByConvention(field.Name));
                // the others are null or autoincremented
                if (!exists && (!field.NotNull || field.Autoincrement)) continue;
                names.Add(Quote(field.Name));
                values.Add(exists ? Quote(field.Name) : GetDefaultValue(field));
            }

            var result = new List<string>
            {
                // ignored within a transaction, i.e. only needed if the statements are executed by the client;
                // otherwise dropping the table would delete the rows that reference it
                "PRAGMA foreign_keys = OFF;",
                ReplaceTableStart,
                $"CREATE TABLE {temporaryName}({string.Join(", ", newTable.Fields.Select(GetFieldDefinition))});"
            };
            if (names.Count > 0) result.Add($"INSERT INTO {temporaryName}({string.Join(", ", names)})"
                + $" SELECT {string.Join(", ", values)} FROM {Quote(table.Name)};");
            if (table.Fields.Any(f => f.Autoincrement) && newTable.Fields.Any(f => f.Autoincrement))
            {
                // otherwise the ids of the deleted rows could be used again
                var name = table.Name.ToConventional(Agent);
                result.Add($"DELETE FROM sqlite_sequence WHERE name = '{name}__new';");
                result.Add($"INSERT INTO sqlite_sequence(name, seq) SELECT '{name}__new', seq"
                    + $" FROM sqlite_sequence WHERE name = '{name}' COLLATE NOCASE;");
            }
            result.Add($"DROP TABLE {Quote(table.Name)};");
            result.Add($"ALTER TABLE {temporaryName} RENAME TO {Quote(table.Name)};");
            result.AddRange(newTable.Fields.SelectMany(f => GetIndexStatements(newTable, f)));
            result.Add(ReplaceTableEnd);
            result.Add("PRAGMA foreign_keys = ON;");

            return result;
        }

        private List<string> GetIndexStatements(TableSchema table, FieldSchema field)
        {
            // SQLite does not create an index for a foreign key by itself, i.e. it would read all the table to find
            // the rows of a parent, e.g. when the parent is deleted
            if (field.IndexType != IndexType.Simple && field.IndexType != IndexType.Unique
                && field.IndexType != IndexType.ForeignKey) return new List<string>();

            return new List<string>
            {
                $"CREATE {(field.IndexType == IndexType.Unique ? "UNIQUE " : "")}INDEX {Quote(field.IndexName)}"
                    + $" ON {Quote(table.Name)}({Quote(field.Name)});"
            };
        }

        /// <summary>
        /// A primary key or a not nullable foreign key cannot be added to an existing table.
        /// </summary>
        private static bool CanAddField(FieldSchema field)
            => !IsPrimaryKey(field) && !(IsForeignKey(field) && field.NotNull);

        private string GetFieldDefinition(FieldSchema field)
        {
            var result = $"{Quote(field.Name)} {GetNativeType(field)}";

            if (field.NotNull) result += " NOT NULL";
            if (IsPrimaryKey(field)) result += " PRIMARY KEY";
            if (IsPrimaryKey(field) && field.Autoincrement) result += " AUTOINCREMENT";
            if (IsForeignKey(field)) result += $" REFERENCES {Quote(field.RefTable)}({Quote(field.RefField)})"
                + $" ON DELETE {GetNativeAction(field.OnDeleteForeignKey)}"
                + $" ON UPDATE {GetNativeAction(field.OnUpdateForeignKey)}";

            return result;
        }

        private static string GetNativeType(FieldSchema field)
        {
            // the only type that could be autoincremented; any integer is 64 bit anyway
            if (field.Autoincrement) return "INTEGER";

            switch (field.DataType)
            {
                // the same for SQLite; one name, because e.g. MySql does not distinguish REAL from DOUBLE either
                case DbDataType.Float:
                case DbDataType.Real:
                case DbDataType.Double: return "DOUBLE";
                case DbDataType.Decimal: return "DECIMAL";
                case DbDataType.IntegerTiny: return "TINYINT";
                case DbDataType.IntegerSmall: return "SMALLINT";
                case DbDataType.IntegerMedium: return "MEDIUMINT";
                case DbDataType.Integer: return "INTEGER";
                case DbDataType.IntegerBig: return "BIGINT";
                case DbDataType.Date: return "DATE";
                case DbDataType.TimeStamp:
                case DbDataType.DateTime: return "DATETIME";
                case DbDataType.Time: return "TIME";
                case DbDataType.Char:
                case DbDataType.VarChar: return field.Length > 0 ? $"VARCHAR({field.Length})" : "VARCHAR";
                case DbDataType.Enum:
                case DbDataType.Text:
                case DbDataType.TextMedium:
                case DbDataType.TextLong: return "TEXT";
                case DbDataType.BlobGuid:
                case DbDataType.BlobTiny:
                case DbDataType.Blob:
                case DbDataType.BlobMedium:
                case DbDataType.BlobLong: return "BLOB";
                default: throw new NotSupportedException($"Data type {field.DataType} is not implemented.");
            }
        }

        private static string GetDefaultValue(FieldSchema field)
        {
            var type = field.DataType;

            if (type.IsDbDataTypeInteger() || type.IsDbDataTypeFloat() || type == DbDataType.Decimal) return "0";

            switch (type)
            {
                case DbDataType.Date: return $"'{DateTime.UtcNow:yyyy'-'MM'-'dd} 00:00:00'";
                case DbDataType.DateTime:
                case DbDataType.TimeStamp: return $"'{DateTime.UtcNow:yyyy'-'MM'-'dd HH':'mm':'ss}'";
                case DbDataType.Time: return $"'{DateTime.UtcNow:HH':'mm':'ss}'";
                case DbDataType.Enum: return $"'{field.EnumValues.Split(',')[0].Trim().Replace("'", "''")}'";
                case DbDataType.BlobGuid: return $"X'{Guid.Empty:N}'";
                case DbDataType.BlobTiny:
                case DbDataType.Blob:
                case DbDataType.BlobMedium:
                case DbDataType.BlobLong: return "X''";
                default: return "''";
            }
        }

        private static string GetNativeAction(ForeignKeyActionType action)
        {
            switch (action)
            {
                case ForeignKeyActionType.Restrict: return "RESTRICT";
                case ForeignKeyActionType.Cascade: return "CASCADE";
                case ForeignKeyActionType.SetNull: return "SET NULL";
                default: throw new NotSupportedException($"Foreign key action {action} is not implemented.");
            }
        }

        private static bool IsPrimaryKey(FieldSchema field)
            => field.IndexType == IndexType.Primary || field.IndexType == IndexType.ForeignPrimary;

        private static bool IsForeignKey(FieldSchema field)
            => field.IndexType == IndexType.ForeignKey || field.IndexType == IndexType.ForeignPrimary;

        private string Quote(string name) => $"`{name.ToConventional(Agent)}`";

        #endregion

        /// <inheritdoc />
        /// <remarks>Performance. A copy takes about 20 % less time than with a single row. With many rows it takes longer,
        /// because the provider searches for every parameter by its name.</remarks>
        protected override int RowsPerInsert => 8;

        /// <summary>
        /// Postpones foreign key checks until the end of the current transaction.
        /// </summary>
        /// <remarks>Required for <see cref="ISchemaManager.CloneDatabaseAsync">CloneDatabaseAsync</see> infrastructure.
        /// SQLite cannot switch them off within a transaction.</remarks>
        protected override Task DisableForeignKeysForCurrentTransactionAsync()
        {
            if (!Agent.IsTransactionInProgress) throw new InvalidOperationException(
                "Cannot disable foreign keys without a transaction.");

            return Agent.ExecuteCommandRawAsync("PRAGMA defer_foreign_keys = ON;", null);
        }
    }
}
