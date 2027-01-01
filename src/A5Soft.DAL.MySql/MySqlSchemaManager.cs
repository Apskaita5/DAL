using A5Soft.DAL.Core;
using A5Soft.DAL.Core.DbSchema;
using A5Soft.DAL.Core.MicroOrm;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace A5Soft.DAL.MySql
{
    /// <summary>
    /// Manages MySql database schema (creates, drops, extracts schema, checks for errors against gauge schema,
    /// upgrades by code, clones database)
    /// </summary>
    public class MySqlSchemaManager : SchemaManagerBase
    {
        private const string DefaultEngine = "InnoDB";
        private const string DefaultCharset = "utf8mb4";

        private string _engine = DefaultEngine;
        private string _charset = DefaultCharset;


        /// <summary>
        /// Creates a new MySql database schema manager.
        /// </summary>
        /// <param name="agent">MySql agent to use for schema management.</param>
        public MySqlSchemaManager(MySqlAgent agent) : base(agent) { }


        /// <summary>
        /// Gets or sets the SQL engine to use when creating a database. (default - InnoDB)
        /// </summary>
        public string Engine
        {
            get => _engine.Length < 1 ? DefaultEngine : _engine;
            set => _engine = value?.Trim() ?? throw new ArgumentNullException(nameof(value), "Engine cannot be null.");
        }

        /// <summary>
        /// Gets or sets the default charset to use when creating a database. (default - utf8mb4)
        /// </summary>
        /// <remarks>Tables that are added to an existing database use the charset of that database.</remarks>
        public string Charset
        {
            get => _charset.Length < 1 ? DefaultCharset : _charset;
            set => _charset = value?.Trim() ?? throw new ArgumentNullException(nameof(value), "Charset cannot be null.");
        }

        /// <summary>
        /// Gets an id of the concrete SQL implementation, i.e. mysql.
        /// The id is used to check for SqlAgent implementation mismatch.
        /// </summary>
        public override string SqlImplementationId => MySqlAgent.ImplementationId;

        #region Create And Drop Database

        /// <summary>
        /// Gets an SQL script to create a database for the dbSchema specified.
        /// </summary>
        /// <param name="schema">the database schema to get the create database script for</param>
        public override string GetCreateDatabaseSql(Schema schema)
        {
            if (null == schema) throw new ArgumentNullException(nameof(schema));

            return string.Join(Environment.NewLine, new[]
                {
                    $"CREATE DATABASE `DoomyDatabaseName` CHARACTER SET {Charset};",
                    "USE `DoomyDatabaseName`;"
                }.Concat(schema.GetTablesInCreateOrder().SelectMany(GetCreateTableStatements)));
        }

        /// <summary>
        /// Creates a new database.
        /// </summary>
        /// <param name="schema">a DbSchema to use for the new database</param>
        public override async Task CreateDatabaseAsync(Schema schema)
        {
            if (null == schema) throw new ArgumentNullException(nameof(schema));
            CheckNoTransaction("create a database");

            // first, so that a mistake in the schema is found before the database is created
            var createTables = schema.GetTablesInCreateOrder()
                .SelectMany(GetCreateTableStatements)
                .ToArray();

            await ((MySqlAgent)Agent).GetServerAgent().ExecuteCommandRawAsync(
                $"CREATE DATABASE `{Agent.CurrentDatabase.Trim()}` CHARACTER SET {Charset};", null)
                .ConfigureAwait(false);

            if (createTables.Length > 0) await Agent.ExecuteCommandBatchAsync(createTables)
                    .ConfigureAwait(false);
        }

        /// <inheritdoc />
        public override async Task InitDatabaseAsync(Schema schema)
        {
            if (null == schema) throw new ArgumentNullException(nameof(schema));
            if (schema.Tables.Count < 1) throw new ArgumentException("Database gauge schema empty.", nameof(schema));
            CheckNoTransaction("create a database");

            if (!await Agent.DatabaseExistsAsync().ConfigureAwait(false))
            {
                await CreateDatabaseAsync(schema).ConfigureAwait(false);
                return;
            }

            if (await Agent.DatabaseEmptyAsync().ConfigureAwait(false))
            {
                await CreateTablesAsync(schema).ConfigureAwait(false);
                return;
            }

            var errors = await GetDbSchemaErrorsAsync(schema).ConfigureAwait(false);
            var statements = errors.Where(e => e.IsRepairable).SelectMany(e => e.SqlStatementsToRepair).ToArray();
            if (statements.Length > 0) await Agent.ExecuteCommandBatchAsync(statements).ConfigureAwait(false);
        }

        /// <summary>
        /// Drops (deletes) the database specified.
        /// </summary>
        public override async Task DropDatabaseAsync()
        {
            CheckNoTransaction("drop a database");

            await Agent.ExecuteCommandRawAsync($"DROP DATABASE `{Agent.CurrentDatabase.Trim()}`;", null)
                .ConfigureAwait(false);
            await ((MySqlAgent)Agent).ClearPoolAsync().ConfigureAwait(false);
        }

        private Task CreateTablesAsync(Schema schema)
        {
            return Agent.ExecuteCommandBatchAsync(schema.GetTablesInCreateOrder()
                .SelectMany(GetCreateTableStatements).ToArray());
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

            var database = await Agent.FetchTableRawAsync(
                "SELECT @@character_set_database, @@default_storage_engine", null, cancellationToken)
                .ConfigureAwait(false);

            var tables = await Agent.FetchTableRawAsync(@"
                SELECT TABLE_NAME, TABLE_COMMENT, ENGINE, TABLE_COLLATION
                FROM INFORMATION_SCHEMA.TABLES
                WHERE TABLE_SCHEMA = DATABASE() AND TABLE_TYPE = 'BASE TABLE'
                ORDER BY TABLE_NAME", null, cancellationToken)
                .ConfigureAwait(false);

            var fields = await Agent.FetchTableRawAsync(@"
                SELECT TABLE_NAME, COLUMN_NAME, COLUMN_TYPE, COLLATION_NAME, IS_NULLABLE, EXTRA, COLUMN_COMMENT
                FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE()
                ORDER BY TABLE_NAME, ORDINAL_POSITION", null, cancellationToken)
                .ConfigureAwait(false);

            // not COLUMN_KEY of the fields, because that is also PRI for a unique index if there is no primary key
            var primaryKeys = await Agent.FetchTableRawAsync(@"
                SELECT TABLE_NAME, COLUMN_NAME
                FROM INFORMATION_SCHEMA.STATISTICS
                WHERE TABLE_SCHEMA = DATABASE() AND INDEX_NAME = 'PRIMARY'", null, cancellationToken)
                .ConfigureAwait(false);

            // unique first, because only one index per field could be described
            var indexes = await Agent.FetchTableRawAsync(@"
                SELECT TABLE_NAME, MIN(COLUMN_NAME) AS COLUMN_NAME, INDEX_NAME, MIN(NON_UNIQUE) AS NON_UNIQUE
                FROM INFORMATION_SCHEMA.STATISTICS
                WHERE TABLE_SCHEMA = DATABASE() AND INDEX_NAME <> 'PRIMARY' AND INDEX_TYPE NOT IN ('FULLTEXT', 'SPATIAL')
                GROUP BY TABLE_NAME, INDEX_NAME
                HAVING COUNT(*) = 1
                ORDER BY NON_UNIQUE, INDEX_NAME", null, cancellationToken)
                .ConfigureAwait(false);

            var foreignKeys = await Agent.FetchTableRawAsync(@"
                SELECT TABLE_NAME, MIN(COLUMN_NAME) AS COLUMN_NAME, CONSTRAINT_NAME,
                    MIN(REFERENCED_TABLE_NAME) AS REF_TABLE, MIN(REFERENCED_COLUMN_NAME) AS REF_FIELD
                FROM INFORMATION_SCHEMA.KEY_COLUMN_USAGE
                WHERE TABLE_SCHEMA = DATABASE() AND REFERENCED_TABLE_NAME IS NOT NULL
                GROUP BY TABLE_NAME, CONSTRAINT_NAME
                HAVING COUNT(*) = 1
                ORDER BY CONSTRAINT_NAME", null, cancellationToken)
                .ConfigureAwait(false);

            // not joined, because the names have different collations on some of the server versions
            var rules = await Agent.FetchTableRawAsync(@"
                SELECT CONSTRAINT_NAME, UPDATE_RULE, DELETE_RULE
                FROM INFORMATION_SCHEMA.REFERENTIAL_CONSTRAINTS
                WHERE CONSTRAINT_SCHEMA = DATABASE()", null, cancellationToken)
                .ConfigureAwait(false);

            var fieldsByTable = fields.Rows.ToLookup(r => r.GetString("TABLE_NAME"), StringComparer.OrdinalIgnoreCase);
            var primaryKeyFields = new HashSet<string>(primaryKeys.Rows.Select(GetFieldKey), StringComparer.OrdinalIgnoreCase);
            var indexesByField = indexes.Rows.ToLookup(GetFieldKey, StringComparer.OrdinalIgnoreCase);
            var foreignKeysByField = foreignKeys.Rows.ToLookup(GetFieldKey, StringComparer.OrdinalIgnoreCase);
            var rulesByName = rules.Rows.ToLookup(r => r.GetString("CONSTRAINT_NAME"), StringComparer.OrdinalIgnoreCase);

            var result = new Schema
            {
                Description = $"DB schema for the mysql database {Agent.CurrentDatabase} using engine"
                    + $" {database.Rows[0].GetString(1)}, charset {database.Rows[0].GetString(0)}."
            };

            foreach (var row in tables.Rows)
            {
                var table = new TableSchema
                {
                    Name = row.GetString("TABLE_NAME"),
                    Description = $"DB schema for table {row.GetString("TABLE_NAME")}"
                        + $" ('{row.GetStringOrDefault("TABLE_COMMENT")}') using engine {row.GetStringOrDefault("ENGINE")},"
                        + $" charset {row.GetStringOrDefault("TABLE_COLLATION")}."
                };

                foreach (var fieldRow in fieldsByTable[table.Name])
                {
                    var key = GetFieldKey(fieldRow);
                    var foreignKey = foreignKeysByField[key].FirstOrDefault();
                    var rule = null == foreignKey ? null
                        : rulesByName[foreignKey.GetString("CONSTRAINT_NAME")].FirstOrDefault();
                    table.Fields.Add(GetFieldSchema(fieldRow, primaryKeyFields.Contains(key),
                        indexesByField[key].FirstOrDefault(), foreignKey, rule));
                }

                result.Tables.Add(table);
            }

            return result;
        }

        private static string GetFieldKey(LightDataRow row)
            => $"{row.GetString("TABLE_NAME")}.{row.GetStringOrDefault("COLUMN_NAME")}";

        private static FieldSchema GetFieldSchema(LightDataRow row, bool isPrimary, LightDataRow index,
            LightDataRow foreignKey, LightDataRow rule)
        {
            var nativeType = row.GetString("COLUMN_TYPE");

            var result = new FieldSchema
            {
                Name = row.GetString("COLUMN_NAME"),
                DataType = GetDataType(nativeType, $"{row.GetString("TABLE_NAME")}.{row.GetString("COLUMN_NAME")}"),
                NotNull = row.GetString("IS_NULLABLE").EqualsByConvention("NO"),
                Unsigned = nativeType.ContainsByConvention("unsigned"),
                Autoincrement = row.GetStringOrDefault("EXTRA").ContainsByConvention("auto_increment"),
                Description = row.GetStringOrDefault("COLUMN_COMMENT")
            };

            var collation = row.GetStringOrDefault("COLLATION_NAME");
            if (collation.EqualsByConvention("ascii_bin")) result.CollationType = FieldCollationType.ASCII_Binary;
            else if (collation.EqualsByConvention("ascii_general_ci"))
                result.CollationType = FieldCollationType.ASCII_CaseInsensitive;

            // e.g. varchar(50), decimal(20,5) unsigned, enum('a','b'); the last bracket, because a value could contain one
            var start = nativeType.IndexOf('(') + 1;
            var details = start < 1 ? string.Empty : nativeType.Substring(start, nativeType.LastIndexOf(')') - start);

            if (result.DataType == DbDataType.Char || result.DataType == DbDataType.VarChar)
                result.Length = int.Parse(details);
            else if (result.DataType == DbDataType.Decimal)
                result.Length = int.Parse(details.Split(',')[1]);
            else if (result.DataType == DbDataType.Enum)
                result.EnumValues = details.Substring(1, details.Length - 2).Replace("','", ",").Replace("''", "'");

            if (null != foreignKey)
            {
                result.IndexType = isPrimary ? IndexType.ForeignPrimary : IndexType.ForeignKey;
                result.IndexName = foreignKey.GetString("CONSTRAINT_NAME");
                result.RefTable = foreignKey.GetString("REF_TABLE");
                result.RefField = foreignKey.GetString("REF_FIELD");
                result.OnUpdateForeignKey = GetActionType(rule?.GetString("UPDATE_RULE"));
                result.OnDeleteForeignKey = GetActionType(rule?.GetString("DELETE_RULE"));
            }
            else if (isPrimary)
            {
                result.IndexType = IndexType.Primary;
            }
            else if (null != index)
            {
                result.IndexType = index.GetInt32("NON_UNIQUE") == 0 ? IndexType.Unique : IndexType.Simple;
                result.IndexName = index.GetString("INDEX_NAME");
            }

            return result;
        }

        private static DbDataType GetDataType(string nativeType, string fieldName)
        {
            switch (nativeType.Split('(', ' ')[0].ToLowerInvariant())
            {
                case "blob": return DbDataType.Blob;
                case "binary": return nativeType == "binary(16)" ? DbDataType.BlobGuid : DbDataType.BlobTiny;
                case "varbinary": return nativeType == "varbinary(255)" ? DbDataType.BlobTiny : DbDataType.Blob;
                case "longblob": return DbDataType.BlobLong;
                case "mediumblob": return DbDataType.BlobMedium;
                case "tinyblob": return DbDataType.BlobTiny;
                case "char": return DbDataType.Char;
                case "date": return DbDataType.Date;
                case "datetime": return DbDataType.DateTime;
                case "decimal": return DbDataType.Decimal;
                case "double": return DbDataType.Double;
                case "enum": return DbDataType.Enum;
                case "float": return DbDataType.Float;
                case "int": return DbDataType.Integer;
                case "bigint": return DbDataType.IntegerBig;
                case "mediumint": return DbDataType.IntegerMedium;
                case "smallint": return DbDataType.IntegerSmall;
                case "tinyint": return DbDataType.IntegerTiny;
                case "text": return DbDataType.Text;
                case "json":
                case "longtext": return DbDataType.TextLong;
                case "mediumtext": return DbDataType.TextMedium;
                case "time": return DbDataType.Time;
                case "timestamp": return DbDataType.TimeStamp;
                case "varchar": return DbDataType.VarChar;
                default:
                    throw new NotSupportedException(
               $"MySql database data type {nativeType} of the field {fieldName} is unknown.");
            }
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
        public override List<SchemaError> GetDbSchemaErrors(Schema gaugeSchema, Schema actualSchema)
        {
            if (null == gaugeSchema) throw new ArgumentNullException(nameof(gaugeSchema));
            if (null == actualSchema) throw new ArgumentNullException(nameof(actualSchema));
            CheckNoTransaction("get schema errors");

            var result = new List<SchemaError>();

            // referenced tables first
            foreach (var gaugeTable in gaugeSchema.GetTablesInCreateOrder())
            {
                var actualTable = actualSchema.Tables.FirstOrDefault(t => t.Name.EqualsByConvention(gaugeTable.Name));

                if (null == actualTable) result.Add(GetDbSchemaError(SchemaErrorType.TableMissing,
                    $"Table {gaugeTable.Name} missing.", gaugeTable.Name, GetCreateTableStatements(gaugeTable).ToArray()));
                else result.AddRange(GetFieldErrors(gaugeTable, actualTable));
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

        private List<SchemaError> GetFieldErrors(TableSchema gaugeTable, TableSchema actualTable)
        {
            var result = new List<SchemaError>();

            foreach (var gaugeField in gaugeTable.Fields)
            {
                var actualField = actualTable.Fields.FirstOrDefault(f => f.Name.EqualsByConvention(gaugeField.Name));

                if (null == actualField)
                {
                    result.Add(GetDbSchemaError(SchemaErrorType.FieldMissing,
                        $"Field {gaugeField.Name} in table {gaugeTable.Name} missing.", gaugeTable.Name, gaugeField.Name,
                        GetAddFieldStatements(actualTable, gaugeField).ToArray()));
                    continue;
                }

                var sameDefinition = IsSameDefinition(gaugeField, actualField);
                var sameIndex = IsSameIndex(gaugeField, actualField);
                if (sameDefinition && sameIndex) continue;

                var statements = new List<string>();
                if (!sameIndex) statements.AddRange(GetDropIndexStatements(actualTable, actualField));
                if (!sameDefinition) statements.AddRange(GetAlterFieldStatements(actualTable, actualField, gaugeField));
                if (!sameIndex) statements.AddRange(GetAddIndexStatements(actualTable, gaugeField));

                var obsolete = sameIndex ? "schema definition is" : sameDefinition ? "index definition is"
                    : "schema and index definitions are";
                result.Add(GetDbSchemaError(
                    sameDefinition ? SchemaErrorType.IndexObsolete : SchemaErrorType.FieldDefinitionObsolete,
                    $"Table {gaugeTable.Name} field {actualField.Name} {obsolete} obsolete.",
                    gaugeTable.Name, gaugeField.Name, statements.ToArray()));
            }

            foreach (var actualField in actualTable.Fields)
            {
                if (!gaugeTable.Fields.Any(f => f.Name.EqualsByConvention(actualField.Name)))
                    result.Add(GetDbSchemaError(SchemaErrorType.FieldObsolete,
                        $"Field {actualField.Name} in table {actualTable.Name} is obsolete.", actualTable.Name,
                        actualField.Name, GetDropFieldStatements(actualTable, actualField).ToArray()));
            }

            return result;
        }

        private static bool IsSameDefinition(FieldSchema gauge, FieldSchema actual)
        {
            var type = gauge.DataType;

            // the type of the floating point fields is not changed, e.g. MySql stores REAL as DOUBLE
            if (type != actual.DataType && !(type.IsDbDataTypeFloat() && actual.DataType.IsDbDataTypeFloat())) return false;

            if (gauge.NotNull != actual.NotNull || IsPrimaryKey(gauge) != IsPrimaryKey(actual)) return false;

            if (type.IsDbDataTypeInteger() && gauge.Autoincrement != actual.Autoincrement) return false;

            if ((type.IsDbDataTypeInteger() || type == DbDataType.Decimal) && gauge.Unsigned != actual.Unsigned) return false;

            if (type.HasLengthAttribute() && gauge.Length != actual.Length) return false;

            // the case is ignored, because the values used to be lower-cased by the previous versions
            if (type == DbDataType.Enum && !gauge.EnumValues.Replace(" ", "")
                .Equals(actual.EnumValues.Replace(" ", ""), StringComparison.OrdinalIgnoreCase)) return false;

            return !HasCollation(type) || gauge.CollationType == actual.CollationType;
        }

        private static bool IsSameIndex(FieldSchema gauge, FieldSchema actual)
        {
            if (gauge.IndexType != actual.IndexType) return false;

            return !IsForeignKey(gauge) || (gauge.RefTable.EqualsByConvention(actual.RefTable)
                && gauge.RefField.EqualsByConvention(actual.RefField)
                && gauge.OnDeleteForeignKey == actual.OnDeleteForeignKey
                && gauge.OnUpdateForeignKey == actual.OnUpdateForeignKey);
        }

        #endregion

        #region Statements

        /// <inheritdoc />
        protected override Task<IDisposable> LockUpgradesAsync(CancellationToken cancellationToken)
            => ((MySqlAgent)Agent).LockUpgradesAsync(cancellationToken);

        /// <inheritdoc />
        protected override List<string> GetCreateTableStatements(TableSchema table)
        {
            var lines = table.Fields.Select(f => GetFieldDefinition(f, IsPrimaryKey(f)))
                .Concat(table.Fields.SelectMany(GetIndexDefinitions));

            return new List<string>
            {
                $"CREATE TABLE {Quote(table.Name)}({string.Join(", ", lines)}) ENGINE={Engine};"
            };
        }

        /// <inheritdoc />
        protected override List<string> GetDropTableStatements(TableSchema table)
            => new List<string> { $"DROP TABLE {Quote(table.Name)};" };

        /// <inheritdoc />
        protected override List<string> GetRenameTableStatements(TableSchema table, string newName)
            => new List<string> { $"RENAME TABLE {Quote(table.Name)} TO {Quote(newName)};" };

        /// <inheritdoc />
        protected override List<string> GetAddFieldStatements(TableSchema table, FieldSchema newField)
        {
            var definition = GetFieldDefinition(newField, IsPrimaryKey(newField));

            // the existing rows need a value, because MySql does not allow its own default for dates, i.e. 0000-00-00
            var value = newField.NotNull ? GetCurrentTime(newField.DataType) : null;
            if (null != value) definition += $" DEFAULT '{value}'";

            var result = new List<string> { $"ALTER TABLE {Quote(table.Name)} ADD COLUMN {definition};" };
            if (null != value) result.Add(
                $"ALTER TABLE {Quote(table.Name)} ALTER COLUMN {Quote(newField.Name)} DROP DEFAULT;");
            result.AddRange(GetAddIndexStatements(table, newField));

            return result;
        }

        /// <inheritdoc />
        protected override List<string> GetAlterFieldStatements(TableSchema table, FieldSchema field, FieldSchema newField)
        {
            var addPrimaryKey = IsPrimaryKey(newField) && !IsPrimaryKey(field);
            var dropPrimaryKey = IsPrimaryKey(field) && !IsPrimaryKey(newField);

            return new List<string>
            {
                $"ALTER TABLE {Quote(table.Name)} MODIFY COLUMN {GetFieldDefinition(newField, addPrimaryKey)}"
                    + $"{(dropPrimaryKey ? ", DROP PRIMARY KEY" : "")};"
            };
        }

        /// <inheritdoc />
        protected override List<string> GetDropFieldStatements(TableSchema table, FieldSchema field)
        {
            // the other indexes are dropped together with the field
            var dropForeignKey = IsForeignKey(field) ? $"DROP FOREIGN KEY {Quote(field.IndexName)}, " : "";

            return new List<string>
                { $"ALTER TABLE {Quote(table.Name)} {dropForeignKey}DROP COLUMN {Quote(field.Name)};" };
        }

        /// <inheritdoc />
        /// <remarks>Requires MySql 8.0 or later.</remarks>
        protected override List<string> GetRenameFieldStatements(TableSchema table, FieldSchema field, string newName)
            => new List<string>
                { $"ALTER TABLE {Quote(table.Name)} RENAME COLUMN {Quote(field.Name)} TO {Quote(newName)};" };

        /// <inheritdoc />
        protected override List<string> GetAddIndexStatements(TableSchema table, FieldSchema newField)
        {
            var definitions = GetIndexDefinitions(newField);
            if (definitions.Count < 1) return new List<string>();

            return new List<string>
                { $"ALTER TABLE {Quote(table.Name)} {string.Join(", ", definitions.Select(d => $"ADD {d}"))};" };
        }

        /// <inheritdoc />
        protected override List<string> GetDropIndexStatements(TableSchema table, FieldSchema field)
        {
            var changes = new List<string>();

            if (IsForeignKey(field)) changes.Add($"DROP FOREIGN KEY {Quote(field.IndexName)}");
            // the index of a foreign key is not dropped together with it
            if (field.IndexType != IndexType.None && !IsPrimaryKey(field)) changes.Add($"DROP INDEX {Quote(field.IndexName)}");

            if (changes.Count < 1) return new List<string>();

            return new List<string> { $"ALTER TABLE {Quote(table.Name)} {string.Join(", ", changes)};" };
        }


        private string GetFieldDefinition(FieldSchema field, bool withPrimaryKey)
        {
            var type = field.DataType;
            var result = $"{Quote(field.Name)} {GetNativeType(field)}";

            if (HasCollation(type) && field.CollationType == FieldCollationType.ASCII_Binary)
                result += " CHARACTER SET ascii COLLATE ascii_bin";
            if (HasCollation(type) && field.CollationType == FieldCollationType.ASCII_CaseInsensitive)
                result += " CHARACTER SET ascii COLLATE ascii_general_ci";

            if (field.Unsigned && (type.IsDbDataTypeInteger() || type.IsDbDataTypeFloat() || type == DbDataType.Decimal))
                result += " UNSIGNED";
            if (field.NotNull) result += " NOT NULL";
            // otherwise the server could make a timestamp not nullable
            else if (type == DbDataType.TimeStamp) result += " NULL";
            if (field.Autoincrement && type.IsDbDataTypeInteger()) result += " AUTO_INCREMENT";
            if (withPrimaryKey) result += " PRIMARY KEY";

            return result;
        }

        private static string GetNativeType(FieldSchema field)
        {
            switch (field.DataType)
            {
                case DbDataType.Float: return "FLOAT";
                case DbDataType.Real: return "REAL";
                case DbDataType.Double: return "DOUBLE";
                case DbDataType.Decimal: return $"DECIMAL({field.Length + 15}, {field.Length})";
                case DbDataType.IntegerTiny: return "TINYINT";
                case DbDataType.IntegerSmall: return "SMALLINT";
                case DbDataType.IntegerMedium: return "MEDIUMINT";
                case DbDataType.Integer: return "INT";
                case DbDataType.IntegerBig: return "BIGINT";
                case DbDataType.TimeStamp: return "TIMESTAMP";
                case DbDataType.Date: return "DATE";
                case DbDataType.DateTime: return "DATETIME";
                case DbDataType.Time: return "TIME";
                case DbDataType.Char: return $"CHAR({field.Length})";
                case DbDataType.VarChar: return $"VARCHAR({field.Length})";
                case DbDataType.Text: return "TEXT";
                case DbDataType.TextMedium: return "MEDIUMTEXT";
                case DbDataType.TextLong: return "LONGTEXT";
                case DbDataType.BlobGuid: return "BINARY(16)";
                // the same length as TINYBLOB, but it can have an index
                case DbDataType.BlobTiny: return "VARBINARY(255)";
                case DbDataType.Blob: return "BLOB";
                case DbDataType.BlobMedium: return "MEDIUMBLOB";
                case DbDataType.BlobLong: return "LONGBLOB";
                case DbDataType.Enum:
                    var values = field.EnumValues.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(v => $"'{v.Trim().Replace("\\", "\\\\").Replace("'", "''")}'");
                    return $"ENUM({string.Join(", ", values)})";
                default: throw new NotSupportedException($"Data type {field.DataType} is not implemented.");
            }
        }

        private static string GetCurrentTime(DbDataType type)
        {
            switch (type)
            {
                case DbDataType.Date: return $"{DateTime.UtcNow:yyyy'-'MM'-'dd}";
                case DbDataType.Time: return $"{DateTime.UtcNow:HH':'mm':'ss}";
                case DbDataType.DateTime:
                case DbDataType.TimeStamp: return $"{DateTime.UtcNow:yyyy'-'MM'-'dd HH':'mm':'ss}";
                default: return null;
            }
        }

        private List<string> GetIndexDefinitions(FieldSchema field)
        {
            var result = new List<string>();

            if (field.IndexType != IndexType.None && field.IndexType != IndexType.Primary
                && field.IndexName.Length > FieldSchema.MaxIndexNameLength) throw new InvalidOperationException(
                $"Index name {field.IndexName} has {field.IndexName.Length} characters, but only"
                + $" {FieldSchema.MaxIndexNameLength} are allowed. Set a shorter name.");

            if (field.IndexType == IndexType.Unique)
                result.Add($"UNIQUE INDEX {Quote(field.IndexName)} ({Quote(field.Name)})");
            // the foreign key also needs an index; it is added by its name, so that it could be dropped by its name
            if (field.IndexType == IndexType.Simple || field.IndexType == IndexType.ForeignKey)
                result.Add($"INDEX {Quote(field.IndexName)} ({Quote(field.Name)})");
            if (IsForeignKey(field))
                result.Add($"CONSTRAINT {Quote(field.IndexName)} FOREIGN KEY ({Quote(field.Name)})"
                    + $" REFERENCES {Quote(field.RefTable)} ({Quote(field.RefField)})"
                    + $" ON DELETE {GetNativeAction(field.OnDeleteForeignKey)}"
                    + $" ON UPDATE {GetNativeAction(field.OnUpdateForeignKey)}");

            return result;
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

        private static bool HasCollation(DbDataType type) => type.HasCollationAttribute() || type == DbDataType.Enum;

        private string Quote(string name) => $"`{name.ToConventional(Agent)}`";

        #endregion

        /// <inheritdoc />
        protected override int RowsPerInsert => 500;

        /// <summary>
        /// Disables foreign key checks for the current transaction.
        /// </summary>
        /// <remarks>Required for <see cref="ISchemaManager.CloneDatabaseAsync">CloneDatabaseAsync</see> infrastructure.</remarks>
        protected override Task DisableForeignKeysForCurrentTransactionAsync()
        {
            if (!Agent.IsTransactionInProgress) throw new InvalidOperationException(
                "Cannot disable foreign keys without a transaction.");

            return Agent.ExecuteCommandRawAsync("SET FOREIGN_KEY_CHECKS = 0;", null);
        }
    }
}
