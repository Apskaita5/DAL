using System.Data.Common;
using System.Threading.Tasks;

namespace A5Soft.DAL.Core
{
    /// <summary>
    /// A reader that owns its command and, outside of a transaction, its connection.
    /// </summary>
    internal sealed class AdoNetDataReader : LightDataReaderBase
    {
        private readonly DbCommand _command;
        private readonly DbConnection _connection;

        public AdoNetDataReader(DbDataReader reader, DbCommand command, DbConnection connection, bool isTransaction)
            : base(reader, isTransaction)
        {
            _command = command;
            _connection = connection;
        }

        protected override async Task CloseReaderAsync()
        {
            await _reader.DisposeAsync().ConfigureAwait(false);
            await _command.DisposeAsync().ConfigureAwait(false);
        }

        protected override Task CloseConnectionAsync() => AdoNetAgentBase.CloseAsync(_connection);
    }
}
