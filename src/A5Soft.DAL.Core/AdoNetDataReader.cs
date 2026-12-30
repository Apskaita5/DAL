using System;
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
        private readonly AdoNetAgentBase _agent;
        private readonly SqlParam[] _parameters;

        public AdoNetDataReader(DbDataReader reader, DbCommand command, DbConnection connection, bool isTransaction,
            AdoNetAgentBase agent, SqlParam[] parameters)
            : base(reader, isTransaction)
        {
            _command = command;
            _connection = connection;
            _agent = agent;
            _parameters = parameters;
        }

        protected override void ThrowIfSqlException(Exception exception)
            => _agent.OnQueryFailed(exception, _connection, _command.CommandText, _parameters);

        protected override async Task CloseReaderAsync()
        {
            await _reader.DisposeAsync().ConfigureAwait(false);
            await _command.DisposeAsync().ConfigureAwait(false);
        }

        protected override Task CloseConnectionAsync() => AdoNetAgentBase.CloseAsync(_connection);
    }
}
