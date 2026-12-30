using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using A5Soft.DAL.Core.Serialization;

namespace A5Soft.DAL.Core
{
    /// <summary>
    /// Represents a collection of LightDataColumn objects for a LightDataTable.
    /// </summary>
    public sealed class LightDataColumnCollection : ICollection<LightDataColumn>, IEnumerable<LightDataColumn>
    {
        private const string DefaultColumnName = "Column({0})";

        private readonly List<LightDataColumn> _list;
        private readonly LightDataTable _dataTable;
        // column indexes by name, null if the columns or their names have changed
        private Dictionary<string, int> _indexes;

        #region Properties

        /// <summary>
        /// Gets the total number of elements in a collection.
        /// </summary>
        public int Count
        {
            get
            {
                return _list.Count;
            }
        }

        /// <summary>
        /// Gets a value that indicates whether the collection is read-only. (implements ICollection)
        /// </summary>
        /// <returns>Returns false if the parent table contains any row, otherwise returns true.</returns>
        /// <remarks>Implements ICollection.</remarks>
        public bool IsReadOnly
        {
            get
            {
                return _dataTable.Rows.Count > 0;
            }
        }

        /// <summary>
        /// Gets the LightDataColumn from the collection at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index of the column to return.</param>
        /// <returns>The DataColumn at the specified index.</returns>
        /// <exception cref="IndexOutOfRangeException">The index value is greater than the number of items in the collection.</exception>
        public LightDataColumn this[int index]
        {
            get
            {
                if (_list.Count < 1 || index < 0 || (index + 1) > _list.Count)
                    throw new IndexOutOfRangeException($"Index value {index} was out of column list range.");
                return _list[index];
            }
        }

        /// <summary>
        /// Gets the LightDataColumn from the collection with the specified name.
        /// </summary>
        /// <param name="name">The ColumnName of the column to return.</param>
        /// <returns>The DataColumn in the collection with the specified ColumnName; 
        /// otherwise a null value if the DataColumn does not exist.
        /// Item is not case-sensitive when it searches for column names.</returns>
        /// <exception cref="ArgumentNullException">A parameter name is null.</exception>
        public LightDataColumn this[string name]
        {
            get
            {
                int colIndex = this.IndexOf(name);
                if (colIndex < 0) return null;
                return _list[colIndex];
            }
        } 

        #endregion

        /// <summary>
        /// Initializes a new instance of LightDataColumnCollection.
        /// </summary>
        /// <param name="dataTable">A LightDataTable that the collection belongs to.</param>
        internal LightDataColumnCollection(LightDataTable dataTable)
        {
            _dataTable = dataTable;
            _list = new List<LightDataColumn>();
        }


        /// <summary>
        /// Returns an enumerator that iterates through the List.
        /// </summary>
        public IEnumerator<LightDataColumn> GetEnumerator()
        {
            return _list.GetEnumerator();
        }

        /// <summary>
        /// Returns an enumerator that iterates through the List.
        /// </summary>
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        /// <summary>
        /// Copies the entire collection into an existing array, starting at a specified index within the array.
        /// </summary>
        /// <param name="array">An array of LightDataColumn objects to copy the collection into.</param>
        /// <param name="index">The index to start from.</param>
        public void CopyTo(Array array, int index)
        {
            if (null == array) throw new ArgumentNullException(nameof(array));

            if (_list.Count < 1) return;

            Int32 currentIndex = index;

            foreach (var column in _list)
            {
                array.SetValue(column, currentIndex);
                currentIndex += 1;
            }
        }

        /// <summary>
        /// Copies the entire collection into an existing array, starting at a specified index within the array.
        /// </summary>
        /// <param name="array">An array of LightDataColumn objects to copy the collection into.</param>
        /// <param name="arrayIndex">The index to start from.</param>
        public void CopyTo(LightDataColumn[] array, int arrayIndex)
        {
            if (null == array) throw new ArgumentNullException(nameof(array));

            if (_list.Count < 1) return;

            Int32 currentIndex = arrayIndex;

            foreach (var column in _list)
            {
                array.SetValue(column, currentIndex);
                currentIndex += 1;
            }
        }

        /// <summary>
        /// Adds the specified LightDataColumn object to the LightDataColumnCollection.
        /// </summary>
        /// <param name="column">The LightDataColumn to add.</param>
        /// <exception cref="InvalidOperationException">Columns cannot be added to a readonly collection. 
        /// (The collection is readonly when any row is added to the parent table.)</exception>
        /// <exception cref="ArgumentNullException">The column parameter is null.</exception>
        /// <exception cref="ArgumentException">The column already belongs to this collection, 
        /// or to another collection.</exception>
        /// <exception cref="ArgumentException">The collection already has a column with the specified name. 
        /// (The comparison is not case-sensitive.)</exception>
        public void Add(LightDataColumn column)
        {
            if (null == column) throw new ArgumentNullException(nameof(column));
            if (this.IsReadOnly)
                throw new InvalidOperationException("Columns cannot be added to a readonly collection. (The collection is readonly when any row is added to the parent table.)");
            if (null != column.Table)
                throw new ArgumentException("The column already belongs to this collection, or to another collection.");
            if (this.Contains(column.ColumnName))
                throw new ArgumentException("The collection already has a column with the specified name. (The comparison is not case-sensitive.)");

            column.Table = _dataTable;

            _list.Add(column);
            ResetIndexes();
        }

        /// <summary>
        /// Creates and adds a LightDataColumn object that has the specified name, caption and type to the DataColumnCollection.
        /// </summary>
        /// <param name="columnName">The ColumnName to use when you create the column.</param>
        /// <param name="caption">The Caption to use when you create the column.</param>
        /// <param name="dataType">The DataType to use when you create the column.</param>
        /// <returns>The newly created LightDataColumn.</returns>
        /// <exception cref="ArgumentNullException">The columnName parameter is null.</exception>
        /// <exception cref="ArgumentNullException">The dataType parameter is null.</exception>
        /// <exception cref="ArgumentException">The collection already has a column with the specified name. 
        /// (The comparison is not case-sensitive.)</exception>
        public LightDataColumn Add(string columnName, string caption, Type dataType)
        {
            if (columnName.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(columnName));
            
            var result = new LightDataColumn(columnName, dataType) { Caption = caption };

            this.Add(result);

            return result;
        }

        /// <summary>
        /// Creates and adds a LightDataColumn object that has the specified name and type to the DataColumnCollection.
        /// </summary>
        /// <param name="columnName">The ColumnName to use when you create the column.</param>
        /// <param name="dataType">The DataType to use when you create the column.</param>
        /// <returns>The newly created LightDataColumn.</returns>
        /// <exception cref="ArgumentNullException">The columnName parameter is null.</exception>
        /// <exception cref="ArgumentNullException">The dataType parameter is null.</exception>
        /// <exception cref="ArgumentException">The collection already has a column with the specified name. 
        /// (The comparison is not case-sensitive.)</exception>
        public LightDataColumn Add(string columnName, Type dataType)
        {
            if (columnName.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(columnName));
            
            var result = new LightDataColumn(columnName, dataType);

            this.Add(result);

            return result;
        }

        /// <summary>
        /// Creates and adds a LightDataColumn object that has the specified name to the DataColumnCollection.
        /// </summary>
        /// <param name="columnName">The ColumnName to use when you create the column.</param>
        /// <returns>The newly created LightDataColumn.</returns>
        /// <exception cref="ArgumentNullException">The columnName parameter is null.</exception>
        /// <exception cref="ArgumentException">The collection already has a column with the specified name. 
        /// (The comparison is not case-sensitive.)</exception>
        public LightDataColumn Add(string columnName)
        {
            if (columnName.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(columnName));

            var result = new LightDataColumn(columnName);

            this.Add(result);

            return result;
        }

        /// <summary>
        /// Creates and adds a LightDataColumn object that has the specified type and a default name to the DataColumnCollection.
        /// </summary>
        /// <param name="dataType">The DataType to use when you create the column.</param>
        /// <returns>The newly created LightDataColumn.</returns>
        ///  <exception cref="ArgumentNullException">The dataType parameter is null.</exception> 
        public LightDataColumn Add(Type dataType)
        {
            if (null == dataType) throw new ArgumentNullException(nameof(dataType));

            var result = new LightDataColumn(GetDefaultColumnName(), dataType);
            this.Add(result);
            return result;
        }

        /// <summary>
        /// Creates and adds a LightDataColumn object that has a default name to the LightDataColumnCollection.
        /// </summary>
        /// <returns>The newly created LightDataColumn.</returns>
        public LightDataColumn Add()
        {
            var result = new LightDataColumn(GetDefaultColumnName());
            this.Add(result);
            return result;
        }

        /// <summary>
        ///  Adds the elements of the specified LightDataColumn array to the end of the collection.
        /// </summary>
        /// <param name="columns">The array of DataColumn objects to add to the collection.</param>
        /// <exception cref="InvalidOperationException">Columns cannot be added to a readonly collection. 
        /// (The collection is readonly when any row is added to the parent table.)</exception>
        /// <exception cref="ArgumentNullException">The columns parameter is null.</exception>
        /// <exception cref="ArgumentException">A column in the array already belongs to this collection, 
        /// or to another collection.</exception>
        /// <exception cref="ArgumentException">The collection already has a column with the specified name. 
        /// (The comparison is not case-sensitive.)</exception>
        public void AddRange(LightDataColumn[] columns)
        {
            if (null == columns) throw new ArgumentNullException(nameof(columns));
            if (columns.Contains(null)) throw new ArgumentException(
                "Some columns in the array are null.", nameof(columns));
            if (this.IsReadOnly)
                throw new InvalidOperationException("Columns cannot be added to a readonly collection." +
                    " (The collection is readonly when any row is added to the parent table.)");

            // because all or no columns should be added
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var column in columns)
            {
                if (null != column.Table)
                    throw new ArgumentException("The column already belongs to this collection, or to another collection.");
                if (this.Contains(column.ColumnName) || !names.Add(column.ColumnName))
                    throw new ArgumentException("The collection already has a column with the specified name. (The comparison is not case-sensitive.)");
            }

            foreach (var column in columns)
            {
                column.Table = _dataTable;
                _list.Add(column);
            }

            ResetIndexes();
        }

        /// <summary>
        /// Adds a column of a copied or deserialized table. Does not check whether the name is unique,
        /// because it might not be if the table contains a query result.
        /// </summary>
        /// <param name="column">a new column to add</param>
        internal void AddCopy(LightDataColumn column)
        {
            column.Table = _dataTable;
            _list.Add(column);
            ResetIndexes();
        }

        /// <summary>
        /// Creates and adds LightDataColumn objects using the data reader specified.
        /// </summary>
        /// <param name="reader">a data reader to use</param>
        /// <remarks>should invoke reader.Read() once before passing the reader to this method</remarks>
        internal void Add(IDataReader reader)
        {
            for (int i = 0; i < reader.FieldCount; i++)
            {
                var column = new LightDataColumn(reader.GetName(i), reader.GetFieldType(i))
                    { Table = _dataTable, NativeDataType = reader.GetDataTypeName(i) };
                _list.Add(column);
            }
            ResetIndexes();
        }

        /// <summary>
        /// Clears the collection of any columns.
        /// </summary>
        ///  <exception cref="InvalidOperationException">Columns cannot be removed from a readonly collection. 
        /// (The collection is readonly when any row is added to the parent table.)</exception>
        public void Clear()
        {
            if (this.IsReadOnly)
                throw new InvalidOperationException("Columns cannot be removed from a readonly collection." +
                    " (The collection is readonly when any row is added to the parent table.)");
            foreach (var column in _list) column.Table = null;
            _list.Clear();
            ResetIndexes();
        }

        /// <summary>
        /// Checks whether the collection contains the specified column.
        /// </summary>
        /// <param name="column">The column to look for.</param>
        /// <exception cref="ArgumentNullException">A parameter column is null.</exception>
        public bool Contains(LightDataColumn column)
        {
            if (null == column) throw new ArgumentNullException(nameof(column));
            return _list.Any(col => Object.ReferenceEquals(column, col));
        }

        /// <summary>
        /// Checks whether the collection contains a column with the specified name.
        /// </summary>
        /// <param name="name">A ColumnName of the column to look for.</param>
        /// <exception cref="ArgumentNullException">A parameter name is null.</exception>
        public bool Contains(string name)
        {
            if (name.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(name));
            return IndexOf(name) >= 0;
        }

        /// <summary>
        /// Removes the specified LightDataColumn object from the collection.
        /// </summary>
        /// <param name="column">The LightDataColumn to remove.</param>
        /// <returns>true if the specified LightDataColumn object was removed from the collection,
        /// false otherwise (i.e. the specified LightDataColumn object not found in the collection)</returns>
        /// <exception cref="InvalidOperationException">Columns cannot be removed from a readonly collection. 
        /// (The collection is readonly when any row is added to the parent table.)</exception>
        /// <exception cref="ArgumentNullException">A parameter column is not specified.</exception>
        public bool Remove(LightDataColumn column)
        {

            if (null == column) throw new ArgumentNullException(nameof(column));
            if (this.IsReadOnly)
                throw new InvalidOperationException("Columns cannot be removed from a readonly collection. (The collection is readonly when any row is added to the parent table.)");

            if (!_list.Remove(column)) return false;

            column.Table = null;
            ResetIndexes();

            return true;
        }

        /// <summary>
        /// Removes the LightDataColumn object that has the specified name from the collection.
        /// </summary>
        /// <param name="name">The name of the column to remove.</param>
        /// <returns>true if the specified LightDataColumn object was removed from the collection,
        /// false otherwise (i.e. the specified LightDataColumn object not found in the collection)</returns>
        /// <exception cref="InvalidOperationException">Columns cannot be removed from a readonly collection. 
        /// (The collection is readonly when any row is added to the parent table.)</exception>
        /// <exception cref="ArgumentNullException">A parameter name is not specified.</exception>
        /// <exception cref="ArgumentException">The collection does not have a column with the specified name.</exception>
        public bool Remove(string name)
        {
            var index = IndexOf(name);
            if (index < 0) throw new ArgumentException("The collection does not have a column with the specified name.");
            return this.Remove(_list[index]);
        }

        /// <summary>
        /// Removes the column at the specified index from the collection.
        /// </summary>
        /// <param name="index">The index of the column to remove.</param>
        /// <returns>true if the specified LightDataColumn object was removed from the collection,
        /// false otherwise (i.e. the specified LightDataColumn object not found in the collection)</returns>
        /// <exception cref="InvalidOperationException">Columns cannot be removed from a readonly collection. 
        /// (The collection is readonly when any row is added to the parent table.)</exception>
        /// <exception cref="ArgumentNullException">A parameter index is not specified (should be zero or more).</exception>
        /// <exception cref="ArgumentException">The collection does not have a column at the specified index.</exception>
        public void RemoveAt(int index)
        {
            if (index < 0) throw new ArgumentNullException(nameof(index));

            if ((index + 1) > _list.Count)
                throw new ArgumentException("The collection does not have a column at the specified index.");

            this.Remove(_list[index]);
        }

        /// <summary>
        /// Gets the index of the column specified.
        /// </summary>
        /// <param name="column">The column to return the index for.</param>
        /// <returns>The index of the column specified if it is found; otherwise, -1.</returns>
        /// <exception cref="ArgumentNullException">A parameter column is not specified.</exception>
        public int IndexOf(LightDataColumn column)
        {
            if (null == column) throw new ArgumentNullException(nameof(column));
            return _list.IndexOf(column);
        }

        /// <summary>
        /// Gets the index of the column with the specific name (the name is not case sensitive).
        /// </summary>
        /// <param name="name">The name of the column to find.</param>
        /// <returns>The zero-based index of the column with the specified name, 
        /// or -1 if the column does not exist in the collection.</returns>
        /// <exception cref="ArgumentNullException">A parameter name is not specified.</exception>
        public int IndexOf(string name)
        {
            if (name.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(name));

            // a local variable, because the rows could be read by several threads
            var indexes = _indexes;

            if (null == indexes)
            {
                indexes = new Dictionary<string, int>(_list.Count, StringComparer.OrdinalIgnoreCase);
                // the first column wins if the names are not unique (possible for a query result)
                for (int i = 0; i < _list.Count; i++) indexes.TryAdd(_list[i].ColumnName, i);
                _indexes = indexes;
            }

            return indexes.TryGetValue(name.Trim(), out int result) ? result : -1;
        }

        /// <summary>
        /// Shall be invoked when the columns or their names change.
        /// </summary>
        internal void ResetIndexes()
        {
            _indexes = null;
        }


        private string GetDefaultColumnName()
        {
            int curIndex = 0;
            while (true)
            {
                string curName = string.Format(DefaultColumnName, curIndex.ToString(CultureInfo.InvariantCulture));
                if (!this.Contains(curName)) return curName;
                curIndex += 1;
            }
        }

        internal List<LightDataColumnProxy> ToProxyList()
        {
            return _list.Select(c => c.GetLightDataColumnProxy()).ToList();
        }
    }
}