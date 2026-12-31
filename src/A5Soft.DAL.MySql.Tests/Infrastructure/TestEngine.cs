using A5Soft.DAL.Core;
using Microsoft.Extensions.Configuration;

namespace A5Soft.DAL.MySql.Test.Infrastructure
{
    /// <summary>
    /// The engine that is tested by this project.
    /// </summary>
    internal static class TestEngine
    {
        private const string ConnectionStringKey = "ConnString";


        public static readonly string ConnectionString = new ConfigurationBuilder()
            .AddUserSecrets(typeof(TestEngine).Assembly, true).Build()[ConnectionStringKey];

        public static string SkipReason => string.IsNullOrWhiteSpace(ConnectionString)
            ? $"The user secret {ConnectionStringKey} is not set." : null;


        public static ISqlAgent CreateAgent(string name, ISqlDictionary queries)
            => new MySqlAgent(ConnectionString, name, queries);
    }
}
