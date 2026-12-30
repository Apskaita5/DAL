using A5Soft.DAL.Core.Serialization;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace A5Soft.DAL.Core
{
    /// <summary>
    /// Represents a table of data in memory.
    /// </summary>
    /// <remarks>Can be serialized as JSON either by the <see cref="Serialization.Extensions"/> methods or by a serializer
    /// that supports <see cref="DataContractAttribute"/> (e.g. Json.NET), including the tables that are
    /// properties of other objects.</remarks>
    [Serializable]
    [DataContract(Name = "table", Namespace = "")]
    public sealed class LightDataTable
    {
        private List<string> _dateTimeFormats = new List<string>();
        private string _tableName = string.Empty;

        /// <summary>
        /// Gets the collection of columns that belong to this table.
        /// </summary>
        /// <value>A LightDataColumnCollection that contains the collection of LightDataColumn objects for the table.
        /// An empty collection is returned if no LightDataColumn objects exist.</value>
        /// <remarks>The LightDataColumnCollection determines the schema of a table by defining the data type of each column.</remarks>
        public LightDataColumnCollection Columns { get; private set; }

        /// <summary>
        /// Gets the collection of rows that belong to this table.
        /// </summary>
        /// <value>A LightDataRowCollection that contains the collection of LightDataRow objects for the table.
        /// An empty collection is returned if no LightDataRow objects exist.</value>
        public LightDataRowCollection Rows { get; private set; }

        /// <summary>
        /// Gets or sets the name of the LightDataTable instance.
        /// </summary>
        public string TableName
        {
            get { return _tableName; }
            set { _tableName = value ?? string.Empty; }
        }

        /// <summary>
        /// Gets a list of possible string DateTime formats.
        /// Should be set by the data provider (e.g. ISqlAgent) in order to support string to date conversion.
        /// </summary>
        public List<string> DateTimeFormats
        {
            get { return _dateTimeFormats; }
        }

        /// <summary>
        /// Initializes a new LightDataTable instance.
        /// </summary>
        public LightDataTable()
        {
            Columns = new LightDataColumnCollection(this);
            Rows = new LightDataRowCollection(this);
        }

        /// <summary>
        /// Initializes a new LightDataTable instance and fills it with schema and values using data reader specified.
        /// </summary>
        public LightDataTable(IDataReader reader) : this()
        {
            if (null == reader) throw new ArgumentNullException(nameof(reader));

            if (!reader.Read())
            {
                Columns.Add(reader);
                return;
            }

            Columns.Add(reader);
            Rows.Add(reader);
        }

        /// <summary>
        /// Initializes a new LightDataTable instance and fills it with schema and values using proxy data.
        /// </summary>
        /// <param name="proxy">a serialization proxy to load the data from</param>
        internal LightDataTable(LightDataTableProxy proxy) : this()
        {
            if (null == proxy) throw new ArgumentNullException(nameof(proxy));

            Load(proxy);
        }

        /// <summary>
        /// Used by the serializers that are set up to prefer a constructor with the most parameters.
        /// </summary>
        /// <param name="data">the serialized member, see <see cref="SerializedData"/></param>
        /// <param name="context">not used, only makes this constructor the one with the most parameters</param>
        private LightDataTable(LightDataTableProxy data, StreamingContext context) : this()
        {
            if (null != data) Load(data);
        }

        public static async Task<LightDataTable> CreateAsync(DbDataReader reader, CancellationToken ct = default)
        {
            if (null == reader) throw new ArgumentNullException(nameof(reader));

            var result = new LightDataTable();

            if (!await reader.ReadAsync(ct).ConfigureAwait(false))
            {
                result.Columns.Add(reader);
                return result;
            }

            result.Columns.Add(reader);
            await result.Rows.AddAsync(reader, ct).ConfigureAwait(false);

            return result;
        }

        internal LightDataTableProxy GetLightDataTableProxy()
        {
            return new LightDataTableProxy
            {
                Columns = Columns.ToProxyList(),
                Rows = Rows.ToProxyList(),
                TableName = _tableName.IsNullOrWhiteSpace() ? null : _tableName,
                DateTimeFormats = _dateTimeFormats.Count < 1 ? null : new List<string>(_dateTimeFormats)
            };
        }

        /// <summary>
        /// Gets a deep copy of the table.
        /// </summary>
        /// <returns></returns>
        public LightDataTable Clone()
        {
            var result = new LightDataTable { TableName = _tableName };
            result.DateTimeFormats.AddRange(_dateTimeFormats);

            foreach (var column in Columns) result.Columns.AddCopy(column.Clone());
            foreach (var row in Rows) result.Rows.Add(row.Clone(result));

            return result;
        }

        /// <summary>
        /// Converts <see cref="LightDataTable"/> to <see cref="DataTable"/>.
        /// </summary>
        /// <returns></returns>
        public DataTable ToDataTable()
        {
            var result = new DataTable();
            for (int i = 0; i < Columns.Count; i++)
            {
                // e.g. SELECT * of a join; a DataTable needs unique names, i.e. id, id1, id2 (the same as DbDataAdapter)
                var name = Columns[i].ColumnName;
                for (int n = 1; result.Columns.Contains(name); n++) name = Columns[i].ColumnName + n;

                result.Columns.Add(new DataColumn(name, GetValueType(i))
                {
                    Caption = Columns[i].Caption
                });
            }
            foreach (var row in Rows)
            {
                var newRow = result.Rows.Add();
                for (int i = 0; i < Columns.Count; i++)
                {
                    newRow[i] = row.GetValue(i) ?? DBNull.Value;
                }
            }
            return result;
        }

        /// <summary>
        /// Gets a type that all the values of the column have. It could differ from the type of the column, because SQLite
        /// only knows the type of the first value, e.g. 5 is long and 12.5 is double in the same DECIMAL field.
        /// </summary>
        private Type GetValueType(int columnIndex)
        {
            var columnType = Columns[columnIndex].DataType;
            var types = Rows.Where(r => !r.IsNull(columnIndex)).Select(r => r.GetFieldType(columnIndex))
                .Distinct().ToList();

            if (columnType == typeof(object) || types.All(t => t == columnType)) return columnType;
            if (types.Count == 1) return types[0];
            return types.All(t => t == typeof(long) || t == typeof(double)) ? typeof(double) : typeof(object);
        }

        private void Load(LightDataTableProxy proxy)
        {
            _tableName = proxy.TableName ?? string.Empty;
            _dateTimeFormats = proxy.DateTimeFormats ?? new List<string>();

            foreach (var column in proxy.Columns ?? new List<LightDataColumnProxy>())
            {
                Columns.AddCopy(new LightDataColumn(column));
            }

            foreach (var row in proxy.Rows ?? new List<LightDataRowProxy>())
            {
                Rows.Add(new LightDataRow(this, row));
            }
        }

        /// <summary>
        /// The only member that is serialized.
        /// </summary>
        [DataMember(Name = "data", EmitDefaultValue = false)]
        private LightDataTableProxy SerializedData
        {
            // null for an empty table, otherwise Json.NET would fill the existing value instead of setting a new one
            get => Columns.Count < 1 ? null : GetLightDataTableProxy();
            set { if (null != value) Load(value); }
        }

        /// <summary>
        /// Initializes the table if the serializer does not invoke a constructor.
        /// </summary>
        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            if (null != Columns) return;

            _tableName = string.Empty;
            _dateTimeFormats = new List<string>();
            Columns = new LightDataColumnCollection(this);
            Rows = new LightDataRowCollection(this);
        }
    }
}