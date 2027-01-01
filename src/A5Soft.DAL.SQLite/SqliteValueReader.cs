using Microsoft.Data.Sqlite;
using System;
using System.Collections;
using System.Data.Common;

namespace A5Soft.DAL.SQLite
{
    /// <summary>
    /// Reads the values of <see cref="SqliteDataReader"/> faster: the provider asks SQLite about the type several times per
    /// value. Everything else is done by the provider.
    /// </summary>
    internal sealed class SqliteValueReader : DbDataReader
    {
        private readonly SqliteDataReader _reader;
        private SQLitePCL.sqlite3_stmt _statement;
        private int _fieldCount;
        private bool _hasRow;


        public SqliteValueReader(SqliteDataReader reader)
        {
            _reader = reader;
            InitResult();
        }


        public override int FieldCount => _fieldCount;

        public override int Depth => _reader.Depth;

        public override bool HasRows => _reader.HasRows;

        public override bool IsClosed => _reader.IsClosed;

        public override int RecordsAffected => _reader.RecordsAffected;

        public override object this[int ordinal] => GetValue(ordinal);

        public override object this[string name] => GetValue(GetOrdinal(name));


        public override bool Read() => _hasRow = _reader.Read();

        public override object GetValue(int ordinal)
        {
            // the provider throws the exceptions
            if (!_hasRow || ordinal < 0 || ordinal >= _fieldCount) return _reader.GetValue(ordinal);

            switch (SQLitePCL.raw.sqlite3_column_type(_statement, ordinal))
            {
                case SQLitePCL.raw.SQLITE_INTEGER: return SQLitePCL.raw.sqlite3_column_int64(_statement, ordinal);
                case SQLitePCL.raw.SQLITE_FLOAT: return SQLitePCL.raw.sqlite3_column_double(_statement, ordinal);
                case SQLitePCL.raw.SQLITE_TEXT: return SQLitePCL.raw.sqlite3_column_text(_statement, ordinal).utf8_to_string();
                case SQLitePCL.raw.SQLITE_BLOB: return SQLitePCL.raw.sqlite3_column_blob(_statement, ordinal).ToArray();
                default: return DBNull.Value;
            }
        }

        public override bool NextResult()
        {
            var result = _reader.NextResult();
            InitResult();
            return result;
        }

        public override bool GetBoolean(int ordinal) => _reader.GetBoolean(ordinal);

        public override byte GetByte(int ordinal) => _reader.GetByte(ordinal);

        public override long GetBytes(int ordinal, long dataOffset, byte[] buffer, int bufferOffset, int length)
            => _reader.GetBytes(ordinal, dataOffset, buffer, bufferOffset, length);

        public override char GetChar(int ordinal) => _reader.GetChar(ordinal);

        public override long GetChars(int ordinal, long dataOffset, char[] buffer, int bufferOffset, int length)
            => _reader.GetChars(ordinal, dataOffset, buffer, bufferOffset, length);

        public override string GetDataTypeName(int ordinal) => _reader.GetDataTypeName(ordinal);

        public override DateTime GetDateTime(int ordinal) => _reader.GetDateTime(ordinal);

        public override decimal GetDecimal(int ordinal) => _reader.GetDecimal(ordinal);

        public override double GetDouble(int ordinal) => _reader.GetDouble(ordinal);

        public override IEnumerator GetEnumerator() => new DbEnumerator(this);

        public override Type GetFieldType(int ordinal) => _reader.GetFieldType(ordinal);

        public override float GetFloat(int ordinal) => _reader.GetFloat(ordinal);

        public override Guid GetGuid(int ordinal) => _reader.GetGuid(ordinal);

        public override short GetInt16(int ordinal) => _reader.GetInt16(ordinal);

        public override int GetInt32(int ordinal) => _reader.GetInt32(ordinal);

        public override long GetInt64(int ordinal) => _reader.GetInt64(ordinal);

        public override string GetName(int ordinal) => _reader.GetName(ordinal);

        public override int GetOrdinal(string name) => _reader.GetOrdinal(name);

        public override string GetString(int ordinal) => _reader.GetString(ordinal);

        public override int GetValues(object[] values) => _reader.GetValues(values);

        public override bool IsDBNull(int ordinal) => _reader.IsDBNull(ordinal);

        public override void Close()
        {
            _hasRow = false;
            _reader.Close();
        }

        protected override void Dispose(bool disposing)
        {
            _hasRow = false;
            if (disposing) _reader.Dispose();
        }


        private void InitResult()
        {
            _hasRow = false;
            _statement = _reader.Handle;
            _fieldCount = _reader.FieldCount;
        }
    }
}
