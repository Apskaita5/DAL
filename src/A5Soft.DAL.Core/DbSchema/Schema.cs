using System;
using System.Collections.Generic;
using System.Linq;

namespace A5Soft.DAL.Core.DbSchema
{
    /// <summary>
    /// Represents a canonical database specification.
    /// </summary>
    [Serializable]
    public sealed class Schema
    {
        #region Private Fields

        private string _description = string.Empty;
        private string _extensionGuid = string.Empty;
        private List<TableSchema> _tables = new List<TableSchema>();

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets a description of the database.
        /// </summary>
        public string Description
        {
            get { return _description; }
            set
            {
                _description = value?.Trim() ?? string.Empty;
            }
        }

        /// <summary>
        /// Gets or sets the tables of the database.
        /// </summary>
        /// <remarks>Setter should not be used, it is exclusively for XML serialization support.</remarks>
        public List<TableSchema> Tables
        {
            get { return _tables; }
            set { _tables = value ?? new List<TableSchema>(); }
        }

        /// <summary>
        /// Gets or sets the Guid of the extension that the schema belongs to. Empty for base schema.
        /// </summary>
        public string ExtensionGuid
        {
            get => _extensionGuid;
            set => _extensionGuid = value?.Trim() ?? string.Empty;
        }

        #endregion

        #region Constructors

        /// <summary>
        /// Creates a new (empty) database schema instance.
        /// </summary>
        public Schema() { }

        /// <summary>
        /// Creates an aggregated database schema from a base schema (that has null ExtensionGuid)
        /// and extension schemas (that have non null ExtensionGuid).
        /// </summary>
        /// <param name="schemas">all of the schemas available</param>
        /// <param name="forExtensions">identifiers (guid's) of the extensions to use
        /// (if null, will use all the available schemas)</param>
        public Schema(List<Schema> schemas, Guid[] forExtensions)
        {
            if (null == schemas || schemas.Contains(null)) throw new ArgumentNullException(nameof(schemas));
            if (!schemas.Any()) throw new ArgumentException("No schemas to aggregate.", nameof(schemas));

            var baseCount = schemas.Count(s => s.ExtensionGuid.IsNullOrWhiteSpace());
            if (baseCount < 1) throw new InvalidOperationException("No base schema found.");
            if (baseCount > 1) throw new InvalidOperationException("Multiple base schemas found.");

            var baseSchema = schemas.First(s => s.ExtensionGuid.IsNullOrWhiteSpace());
            // just in case
            foreach (var table in baseSchema._tables) table.ExtensionGuid = null;

            _tables.AddRange(baseSchema._tables);
            _description = baseSchema._description?.Trim() ?? string.Empty;

            if (null != forExtensions && !forExtensions.Any()) return;

            foreach (var schema in schemas.Where(s => !s.ExtensionGuid.IsNullOrWhiteSpace()))
            {
                if (!Guid.TryParse(schema._extensionGuid, out var currentGuid))
                    throw new InvalidOperationException($"Invalid Guid for schema: {schema._description}.");

                // tables of the extensions that are not enabled could clash with the others
                if (null != forExtensions && !forExtensions.Contains(currentGuid)) continue;

                var clashingTables = _tables.Where(o => schema._tables.Any(
                    n => n.Name.Trim().Equals(o.Name.Trim(), StringComparison.OrdinalIgnoreCase)));
                if (clashingTables.Any())
                {
                    var clashingNames = clashingTables
                        .Select(t => string.Format("Table {0} for extension {1} clashes with a table for {2}.",
                        t.Name, schema._extensionGuid, t.ExtensionGuid.HasValue ? "extension"
                            + " " + t.ExtensionGuid.Value.ToString() : "base schema"));
                    throw new InvalidOperationException(string.Join(Environment.NewLine, clashingNames.ToArray()));
                }

                // just in case
                foreach (var table in schema._tables) table.ExtensionGuid = currentGuid;

                _tables.AddRange(schema._tables);
            }
        }

        #endregion

        #region Validation Methods

        /// <summary>
        /// Gets the list of all the data errors for the DbSchema instance as a per property dictionary 
        /// (not including it's child tables errors).
        /// </summary>
        /// <remarks>Only for consistency across schema objects.</remarks>
        public Dictionary<string, List<string>> GetDataErrors()
        {
            var result = new Dictionary<string, List<string>>();

            if (null == _tables || _tables.Count < 1)
                AddError(result, nameof(Tables), "Database has no tables.");
            if (!_extensionGuid.IsNullOrWhiteSpace() && !Guid.TryParse(_extensionGuid, out _))
                AddError(result, nameof(ExtensionGuid), $"Guid string {_extensionGuid} is invalid.");
            var duplicates = GetDuplicateIndexNames();
            if (duplicates.Count > 0) AddError(result, nameof(Tables),
                $"Index names are not unique within the database: {string.Join(", ", duplicates)}.");

            return result;
        }

        private void AddError(Dictionary<string, List<string>> dict, string key, string error)
        {
            if (!dict.ContainsKey(key)) dict.Add(key, new List<string>()); ;
            dict[key].Add(error);
        }

        /// <summary>
        /// Gets the description of all the data errors for the DbSchema instance (including it's child fields).
        /// </summary>
        public string GetDataErrorsString()
        {
            var dict = GetDataErrors();

            var childrenErrors = new List<string>();
            if (_tables != null)
            {
                childrenErrors.AddRange(_tables.Select(table => table.GetDataErrorsString()).
                    Where(tableErrors => !tableErrors.IsNullOrWhiteSpace()));
            }

            if (!dict.Any() && !childrenErrors.Any()) return string.Empty;

            var result = new List<string>();

            if (dict.Any())
            {
                result.Add("Data errors for database:");
                result.AddRange(dict.SelectMany(entry => entry.Value));
            }

            if (childrenErrors.Any())
            {
                if (result.Count > 0) result.Add(string.Empty);
                result.Add("Data errors for tables:");
                result.Add(string.Empty);
                result.AddRange(childrenErrors);
            }

            return string.Join(Environment.NewLine, result.ToArray());
        }

        /// <summary>
        /// Returns true if all index names within the schema are unique. Otherwise - false.
        /// </summary>
        public bool AllIndexesUnique()
        {
            return GetDuplicateIndexNames().Count < 1;
        }

        /// <summary>
        /// Gets index names that are used more than once within the schema, incl. the names of the foreign keys, because
        /// a foreign key has an index with the same name. SQLite needs index names that are unique within the database.
        /// </summary>
        public List<string> GetDuplicateIndexNames()
        {
            return _tables.SelectMany(t => t.Fields)
                .Where(f => f.IndexType != IndexType.None && f.IndexType != IndexType.Primary
                    && !f.IndexName.IsNullOrWhiteSpace())
                .GroupBy(f => f.IndexName, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToList();
        }

        /// <summary>
        /// Gets errors of all the foreign keys, see <see cref="FieldSchema.GetForeignKeyError"/>. They are not a part of
        /// <see cref="GetDataErrors"/>, because the tables of a plugin can reference those of the main app.
        /// </summary>
        /// <param name="otherTables">the other tables of the database (if any)</param>
        public List<string> GetForeignKeyErrors(IEnumerable<TableSchema> otherTables = null)
        {
            var tables = _tables.Concat(otherTables ?? Array.Empty<TableSchema>()).ToList();

            return _tables.SelectMany(t => t.Fields)
                .Select(f => f.GetForeignKeyError(tables))
                .Where(e => null != e)
                .ToList();
        }

        #endregion

        /// <summary>
        /// Sets index names so that they are unique per database.
        /// Name format for foreign keys is table_field_fk.
        /// Name format for other indexes is table_field_idx.
        /// </summary>
        public void SetSafeIndexNames()
        {
            foreach (var item in _tables) item.SetSafeIndexNames();
        }

        /// <summary>
        /// Gets a list of DbTableSchema ordered by foreign key index 
        /// (so that the referenced tables are created before the tables that reference them).
        /// </summary>
        /// <returns>an ordered list of DbTableSchema</returns>
        public List<TableSchema> GetTablesInCreateOrder()
        {
            // not a flag of the table, because several databases can be created from the same tables at once
            var processed = new HashSet<TableSchema>();
            var result = new List<TableSchema>();
            foreach (var tbl in _tables) result.AddRange(tbl.GetListOrderedByForeignKey(_tables, processed));
            return result;
        }
    }
}
