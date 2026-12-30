using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;

namespace A5Soft.DAL.Core
{
    /// <summary>
    /// Proxy to actual DbReader that correctly handles underlying connection,
    /// i.e. does not close the connection if the reader executes within a transaction.
    /// </summary>
    public abstract class LightDataReaderBase : LightDataRecordBase, ILightDataReader
    {
        protected readonly DbDataReader _reader;
        private readonly bool _isTransaction;
        private bool _isClosed = false;
        private Dictionary<string, int> _fieldDictionary = null;


        protected LightDataReaderBase(DbDataReader reader, bool isTransaction)
        {
            _reader = reader ?? throw new ArgumentNullException(nameof(reader));
            _isTransaction = isTransaction;
        }


        /// <summary>
        /// Gets a list of possible string DateTime formats.
        /// Should be set by the data provider (e.g. ISqlAgent) in order to support string to date conversion.
        /// </summary>
        public List<string> DateTimeFormats { get; } = new List<string>();


        public async Task<bool> ReadAsync(CancellationToken ct = default)
        {
            try
            {
                var result = await _reader.ReadAsync(ct).ConfigureAwait(false);
                InitFieldDictionary();
                return result;
            }
            catch (Exception ex)
            {
                ThrowIfSqlException(ex);
                throw;
            }
        }

        /// <summary>
        /// Throws a converted exception if the exception is thrown by the ADO.NET provider, e.g. because the connection
        /// was lost between two rows. By default does nothing, i.e. the caller gets the original exception.
        /// </summary>
        /// <param name="exception">an exception that was thrown while reading</param>
        protected virtual void ThrowIfSqlException(Exception exception) { }

        /// <summary>
        /// Gets the name for the field to find.
        /// </summary>
        /// <param name="i">The zero-based index of the column.</param>
        /// <exception cref="IndexOutOfRangeException">The column index is out of range.</exception>
        public sealed override string GetName(int i)
        {
            InitFieldDictionary();
            EnsureIndexIsValid(i);
            return _reader.GetName(i);
        }

        /// <summary>
        /// Gets the data type information for the specified field. See <see cref="LightDataColumn.NativeDataType"/>.
        /// </summary>
        /// <param name="i">The zero-based index of the column.</param>
        /// <exception cref="IndexOutOfRangeException">The column index is out of range.</exception>
        public string GetDataTypeName(int i)
        {
            InitFieldDictionary();
            EnsureIndexIsValid(i);
            return _reader.GetDataTypeName(i);
        }

        /// <summary>
        /// Gets the Type information corresponding to the type of Object that would be returned from GetValue.
        /// </summary>
        /// <param name="i">The zero-based index of the column.</param>
        /// <exception cref="IndexOutOfRangeException">The column index is out of range.</exception>
        public Type GetFieldType(int i)
        {
            InitFieldDictionary();
            EnsureIndexIsValid(i);
            return _reader.GetFieldType(i);
        }

        /// <summary>
        /// Return the value of the specified field.
        /// </summary>
        /// <param name="i">The zero-based index of the column.</param>
        /// <exception cref="IndexOutOfRangeException">The column index is out of range.</exception>
        public object GetValue(int i)
        {
            InitFieldDictionary();
            EnsureIndexIsValid(i);
            return _reader.GetValue(i);
        }

        /// <summary>
        /// Return the index of the named field.
        /// </summary>
        /// <param name="name">The name of the field to find.</param>
        public int GetOrdinal(string name)
        {
            if (name.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(name));

            InitFieldDictionary();

            if (_fieldDictionary.TryGetValue(name, out int result)) return result;

            throw new ArgumentException($"No such column - {name} - in query result set."
                + $" The columns are: {string.Join(", ", _fieldDictionary.Keys)}.");
        }

        /// <summary>
        /// Closes underlying connection (unless within a transaction).
        /// Shall always be invoked after fetch is completed.
        /// </summary>
        /// <returns></returns>
        public async Task CloseAsync()
        {
            if (_isClosed) return;
            _isClosed = true;
            try
            {
                await CloseReaderAsync().ConfigureAwait(false);
            }
            finally
            {
                if (!_isTransaction) await CloseConnectionAsync().ConfigureAwait(false);
            }
        }

        /// <summary>
        /// The same as <see cref="CloseAsync"/>, for <c>await using</c>.
        /// </summary>
        public ValueTask DisposeAsync()
        {
            return new ValueTask(CloseAsync());
        }

        /// <summary>
        /// Implement actual method to close DB connection.
        /// </summary>
        protected abstract Task CloseConnectionAsync();

        /// <summary>
        /// Implement actual method to close DB reader (which needs to be done even for a transaction).
        /// </summary>
        protected abstract Task CloseReaderAsync();

        private void InitFieldDictionary()
        {
            if (null != _fieldDictionary) return;

            var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _reader.FieldCount; i++)
            {
                // e.g. SELECT * of a join; the first column wins, the same as in LightDataTable
                result.TryAdd(_reader.GetName(i), i);
            }

            _fieldDictionary = result;
        }

        private void EnsureIndexIsValid(int i)
        {
            if (i < 0 || (i + 1) > _reader.FieldCount)
                throw new IndexOutOfRangeException($"Index value {i} was out of column list range.");
        }

        internal sealed override object GetColumnValue(int i)
        {
            EnsureIndexIsValid(i);
            return _reader.GetValue(i);
        }

        internal sealed override int GetExistingOrdinal(string name) => GetOrdinal(name);

        internal sealed override List<string> GetDateTimeFormats() => DateTimeFormats;
    }
}
