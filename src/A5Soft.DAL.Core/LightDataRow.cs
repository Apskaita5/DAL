using A5Soft.DAL.Core.Serialization;
using System;
using System.Collections.Generic;
using System.Data;

namespace A5Soft.DAL.Core
{
    [Serializable]
    public sealed class LightDataRow : LightDataRecordBase, IDataRecord
    {
        private readonly Object[] _data = null;
        private readonly LightDataTable _table = null;

        #region Properties

        /// <summary>
        /// Gets the LightDataTable for which this row has a schema. (deattached rows are not allowed)
        /// </summary>
        public LightDataTable Table
        {
            get { return _table; }
        }

        /// <summary>
        /// Gets the number of columns in the current row.
        /// </summary>
        public int FieldCount
        {
            get
            {
                if (null == _data) return 0;
                return _data.Length;
            }
        }

        /// <summary>
        /// Gets or sets the data stored in the specified LightDataColumn.
        /// </summary>
        /// <param name="column">A LightDataColumn that contains the data.</param>
        /// <exception cref="ArgumentNullException">The column is null.</exception>
        /// <exception cref="ArgumentException">The column does not belong to this table.</exception>
        /// <exception cref="InvalidCastException">The item data type is invalid. Must have Clone method.</exception>
        /// <exception cref="ArgumentException">The data types of the value and the column do not match.</exception>
        /// <exception cref="InvalidOperationException">An edit tried to change the value of a read-only column.</exception>
        /// <remarks>Always gets (sets) a copy/clone of the value, not a reference.
        /// Otherwise an indirect reference would be created to the table
        /// which is unacceptable for a data transfer object.</remarks>
        public object this[LightDataColumn column]
        {
            get
            {
                if (null == column) throw new ArgumentNullException(nameof(column));
                if (!Object.ReferenceEquals(_table, column.Table))
                    throw new ArgumentException(Properties.Resources.LightDataRow_ColumnDoesNotBelongToTable);

                return CloneValue(_data[column.Ordinal]);
            }
            set
            {
                if (null == column) throw new ArgumentNullException(nameof(column));
                if (!Object.ReferenceEquals(_table, column.Table))
                    throw new ArgumentException(Properties.Resources.LightDataRow_ColumnDoesNotBelongToTable);
                if (column.ReadOnly)
                    throw new InvalidOperationException(Properties.Resources.LightDataRow_CannotEditReadOnlyColumn);

                SetValue(column.Ordinal, value);
            }
        }

        /// <summary>
        /// Gets or sets the data stored in the column specified by index.
        /// </summary>
        /// <param name="columnIndex">The zero-based index of the column.</param>
        /// <exception cref="IndexOutOfRangeException">The columnIndex argument is out of range.</exception>
        /// <exception cref="InvalidCastException">The item data type is invalid. Must have Clone method.</exception>
        /// <exception cref="ArgumentException">The data types of the value and the column do not match.</exception>
        /// <exception cref="InvalidOperationException">An edit tried to change the value of a read-only column.</exception>
        /// <remarks>Always gets (sets) a copy/clone of the value, not a reference. 
        /// Otherwise an indirect reference would be created to the table 
        /// which is unacceptable for a data transfer object.</remarks>
        public object this[int columnIndex]
        {
            get
            {
                EnsureIndexIsValid(columnIndex);
                return CloneValue(_data[columnIndex]);
            }
            set
            {
                EnsureIndexIsValid(columnIndex);
                if (_table.Columns[columnIndex].ReadOnly)
                    throw new InvalidOperationException(Properties.Resources.LightDataRow_CannotEditReadOnlyColumn);
                SetValue(columnIndex, value);
            }
        }

        /// <summary>
        /// Gets or sets the data stored in the column specified by name.
        /// </summary>
        /// <param name="columnName">The name of the column.</param>
        /// <exception cref="ArgumentException">The column specified by columnName cannot be found.</exception>
        /// <exception cref="InvalidCastException">The item data type is invalid. Must have Clone method.</exception>
        /// <exception cref="ArgumentException">The data types of the value and the column do not match.</exception>
        /// <exception cref="InvalidOperationException">An edit tried to change the value of a read-only column.</exception>
        /// <remarks>Always gets (sets) a copy/clone of the value, not a reference. 
        /// Otherwise an indirect reference would be created to the table 
        /// which is unacceptable for a data transfer object.</remarks>
        public object this[string columnName]
        {
            get
            {
                var column = _table.Columns[columnName];
                if (null == column)
                    throw new ArgumentException(string.Format(Properties.Resources.LightDataRow_ColumnDoesNotExist, columnName));
                return this[column];
            }
            set
            {
                var column = _table.Columns[columnName];
                if (null == column)
                    throw new ArgumentException(string.Format(Properties.Resources.LightDataRow_ColumnDoesNotExist, columnName));
                this[column] = value;
            }
        }

        #endregion

        #region Constructors

        /// <summary>
        /// Creates new empty data row for a table.
        /// </summary>
        /// <param name="table">table to create a new row for</param>
        /// <remarks>For internal use only.</remarks>
        /// <exception cref="ArgumentNullException">Parameter table is not specified.</exception>
        /// <exception cref="InvalidOperationException">Parent table has no columns.</exception>
        internal LightDataRow(LightDataTable table)
        {
            if (null == table) throw new ArgumentNullException(nameof(table));
            if (table.Columns.Count < 1)
                throw new InvalidOperationException(Properties.Resources.LightDataRow_TableHasNoColumns);

            _table = table;
            _data = new Object[table.Columns.Count];
        }

        /// <summary>
        /// Creates new data row for a table and fills it with values using data reader.
        /// </summary>
        /// <param name="table">table to create a new row for</param>
        /// <param name="reader">data reader to use</param>
        /// <remarks>For internal use only.</remarks>
        /// <exception cref="ArgumentNullException">Parameter table is not specified.</exception>
        /// <exception cref="ArgumentNullException">Parameter reader is not specified.</exception>
        /// <exception cref="InvalidOperationException">Parent table has no columns.</exception>
        /// <exception cref="ArgumentException">Reader field count does not match table column count.</exception>
        internal LightDataRow(LightDataTable table, IDataReader reader)
        {
            _table = table;

            _data = new object[reader.FieldCount];

            for (int i = 0; i < reader.FieldCount; i++)
            {
                _data[i] = reader.GetValue(i);
            }
        }

        /// <summary>
        /// Creates new data row for a table and fills it with values in the specified array.
        /// </summary>
        /// <param name="table">table to create a new row for</param>
        /// <param name="values">values to set</param>
        /// <exception cref="ArgumentNullException">Parameter table is not specified.</exception>
        /// <exception cref="ArgumentNullException">Parameter values is not specified.</exception>
        /// <exception cref="InvalidOperationException">Parent table has no columns.</exception>
        /// <exception cref="ArgumentException">Value array field count does not match table column count.</exception>
        internal LightDataRow(LightDataTable table, Object[] values)
        {
            if (null == table) throw new ArgumentNullException(nameof(table));
            if (null == values || values.Length < 1)
                throw new ArgumentNullException(nameof(values));
            if (table.Columns.Count < 1)
                throw new InvalidOperationException(Properties.Resources.LightDataRow_TableHasNoColumns);
            if (table.Columns.Count != values.Length)
                throw new ArgumentException(Properties.Resources.LightDataRow_ArrayLengthInvalid);

            _table = table;

            _data = new object[values.Length];

            for (int i = 0; i < values.Length; i++)
            {
                _data[i] = values[i];
            }
        }

        internal LightDataRow(LightDataTable table, LightDataRowProxy proxy)
        {
            if (null == table) throw new ArgumentNullException(nameof(table));
            if (proxy?.Values?.Length != table.Columns.Count)
                throw new ArgumentException(Properties.Resources.LightDataRow_ArrayLengthInvalid);

            _table = table;

            _data = new object[proxy.Values.Length];

            for (int i = 0; i < proxy.Values.Length; i++)
            {
                var type = null == proxy.Types?[i] ? table.Columns[i].DataType
                    : SerializedValue.GetType(proxy.Types[i]);
                _data[i] = SerializedValue.Read(proxy.Values[i], type);
            }
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Gets the name for the field to find.
        /// </summary>
        /// <param name="i">The zero-based index of the column.</param>
        /// <exception cref="IndexOutOfRangeException">The column index is out of range.</exception>
        public override string GetName(int i)
        {
            EnsureIndexIsValid(i);
            return _table.Columns[i].ColumnName;
        }

        /// <summary>
        /// Gets the data type information for the specified field. See <see cref="LightDataColumn.NativeDataType"/>.
        /// </summary>
        /// <param name="i">The zero-based index of the column.</param>
        /// <exception cref="IndexOutOfRangeException">The column index is out of range.</exception>
        public string GetDataTypeName(int i)
        {
            EnsureIndexIsValid(i);
            return _table.Columns[i].NativeDataType;
        }

        /// <summary>
        /// Gets the Type information corresponding to the type of Object that would be returned from GetValue.
        /// </summary>
        /// <param name="i">The zero-based index of the column.</param>
        /// <exception cref="IndexOutOfRangeException">The column index is out of range.</exception>
        public Type GetFieldType(int i)
        {
            EnsureIndexIsValid(i);
            if (!_data[i].IsNullOrDbNull()) return _data[i].GetType();
            return _table.Columns[i].DataType;
        }

        /// <summary>
        /// Return the value of the specified field.
        /// </summary>
        /// <param name="i">The zero-based index of the column.</param>
        /// <exception cref="IndexOutOfRangeException">The column index is out of range.</exception>
        public object GetValue(int i)
        {
            EnsureIndexIsValid(i);
            return this[i];
        }

        /// <summary>
        /// Not implemented method of IDataRecord.
        /// </summary>
        /// <param name="values"></param>
        /// <returns></returns>
        public int GetValues(object[] values)
        {
            throw new NotImplementedException();
        }

        /// <summary>
        /// Return the index of the named field.
        /// </summary>
        /// <param name="name">The name of the field to find.</param>
        public int GetOrdinal(string name)
        {
            return _table.Columns.IndexOf(name);
        }

        /// <summary>
        /// Not implemented method of IDataRecord.
        /// </summary>
        /// <param name="i"></param>
        /// <returns></returns>
        public IDataReader GetData(int i)
        {
            throw new NotImplementedException();
        }


        /// <summary>
        /// Gets a value that indicates whether the specified column contains a null or a DbNull value.
        /// </summary>
        /// <param name="column">A LightDataColumn.</param>
        /// <exception cref="ArgumentNullException">The column is null.</exception>
        /// <exception cref="ArgumentException">The column does not belong to this table.</exception>
        public bool IsNull(LightDataColumn column)
        {
            if (null == column) throw new ArgumentNullException(nameof(column));
            if (!Object.ReferenceEquals(_table, column.Table))
                throw new ArgumentException(Properties.Resources.LightDataRow_ColumnDoesNotBelongToTable);

            return _data[column.Ordinal].IsNullOrDbNull();
        }

        /// <summary>
        /// Gets a value that indicates whether the column at the specified index contains a null or a DbNull value.
        /// </summary>
        /// <param name="columnIndex">The zero-based index of the column.</param>
        /// <exception cref="IndexOutOfRangeException">The columnIndex argument is out of range.</exception>
        public bool IsNull(int columnIndex)
        {
            EnsureIndexIsValid(columnIndex);
            return _data[columnIndex].IsNullOrDbNull();
        }

        /// <summary>
        /// Gets a value that indicates whether the named column contains a null or a DbNull value.
        /// </summary>
        /// <param name="columnName">A name of the column.</param>
        /// <exception cref="ArgumentException">The column specified by columnName cannot be found.</exception>
        public bool IsNull(string columnName)
        {
            var column = _table.Columns[columnName];
            if (null == column)
                throw new ArgumentException(string.Format(Properties.Resources.LightDataRow_ColumnDoesNotExist, columnName));
            return _data[column.Ordinal].IsNullOrDbNull();
        }

        /// <summary>
        /// Gets a value that indicates whether the specified column contains a DbNull value.
        /// </summary>
        /// <param name="column">A LightDataColumn.</param>
        /// <exception cref="IndexOutOfRangeException">The index argument is out of range.</exception>
        public bool IsDBNull(LightDataColumn column)
        {
            if (null == column) throw new ArgumentNullException(nameof(column));
            if (!Object.ReferenceEquals(_table, column.Table))
                throw new ArgumentException(Properties.Resources.LightDataRow_ColumnDoesNotBelongToTable);

            var value = _data[column.Ordinal];
            return (null != value && value == DBNull.Value);
        }

        /// <summary>
        /// Gets a value that indicates whether the specified column contains a DbNull value.
        /// </summary>
        /// <param name="columnIndex">The zero-based index of the column.</param>
        /// <exception cref="IndexOutOfRangeException">The index argument is out of range.</exception>
        public bool IsDBNull(int columnIndex)
        {
            EnsureIndexIsValid(columnIndex);
            var value = _data[columnIndex];
            return (null != value && value == DBNull.Value);
        }

        /// <summary>
        /// Gets a value that indicates whether the specified column contains a DbNull value.
        /// </summary>
        /// <param name="columnName">A name of the column.</param>
        /// <exception cref="IndexOutOfRangeException">The index argument is out of range.</exception>
        public bool IsDBNull(string columnName)
        {
            if (columnName.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(columnName));

            var column = _table.Columns[columnName];
            if (null == column)
                throw new ArgumentException(string.Format(Properties.Resources.LightDataRow_ColumnDoesNotExist, columnName));

            var value = _data[column.Ordinal];
            return (null != value && value == DBNull.Value);
        }

        #endregion

        /// <summary>
        /// Not implemented method of IDataRecord.
        /// </summary>
        /// <param name="i"></param>
        /// <param name="fieldoffset"></param>
        /// <param name="buffer"></param>
        /// <param name="bufferoffset"></param>
        /// <param name="length"></param>
        /// <returns></returns>
        public long GetChars(int i, long fieldoffset, char[] buffer, int bufferoffset, int length)
        {
            throw new NotImplementedException();
        }

        internal override object GetColumnValue(int i)
        {
            EnsureIndexIsValid(i);
            return _data[i];
        }

        internal override List<string> GetDateTimeFormats() => _table.DateTimeFormats;

        /// <summary>
        /// Gets an index of the column by its name. Unlike <see cref="GetOrdinal"/> throws an exception
        /// if there is no such column.
        /// </summary>
        /// <param name="name">a name of the column</param>
        internal override int GetExistingOrdinal(string name)
        {
            var result = GetOrdinal(name);

            if (result < 0) throw new ArgumentException(
                $"Column named \"{name}\" does not exist in the datatable.");

            return result;
        }

        private void SetValue(int columnIndex, object value)
        {
            if (value.IsNullOrDbNull())
            {
                _data[columnIndex] = null;
                return;
            }
            if (_table.Columns[columnIndex].DataType.IsAssignableFrom(value.GetType()))
            {
                _data[columnIndex] = CloneValue(value);
                return;
            }

            throw new ArgumentException($"Data of type {value.GetType().FullName} cannot be assigned"
                + $" to LightDataColumn of type {_table.Columns[columnIndex].DataType.FullName}.");
        }

        private void EnsureIndexIsValid(int i)
        {
            if (i < 0 || (i + 1) > _data.Length)
                throw new IndexOutOfRangeException($"Index value {i} was out of column list range.");
        }

        private static Object CloneValue(Object value)
        {
            if (value.IsNullOrDbNull()) return null;

            if (value.GetType().IsValueType) return value;

            if (value is string) return value; // immutable

            if (value is ICloneable cloneable) return cloneable.Clone(); // including arrays

            throw new InvalidCastException($"The item data type {value.GetType().FullName} is invalid. Must have Clone method.");
        }

        /// <summary>
        /// Gets a deep copy of the row for the other table (that has the same columns).
        /// </summary>
        internal LightDataRow Clone(LightDataTable table)
        {
            return new LightDataRow(table, Array.ConvertAll(_data, CloneValue));
        }

        internal LightDataRowProxy GetLightDataRowProxy()
        {
            var result = new LightDataRowProxy { Values = Array.ConvertAll(_data, SerializedValue.Write) };

            for (int i = 0; i < _data.Length; i++)
            {
                if (_data[i].IsNullOrDbNull() || _data[i].GetType() == _table.Columns[i].DataType) continue;

                // e.g. SQLite could return different types for the same column
                if (null == result.Types) result.Types = new string[_data.Length];
                result.Types[i] = SerializedValue.GetTypeName(_data[i].GetType());
            }

            return result;
        }
    }
}