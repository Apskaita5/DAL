using A5Soft.DAL.Core;
using System;
using System.Collections.Generic;

namespace A5Soft.DAL.SQLite.Test.Infrastructure
{
    /// <summary>
    /// Queries of one test. Write parameters as ?Name, they are changed to the prefix of the engine.
    /// </summary>
    public sealed class TestSqlDictionary : ISqlDictionary
    {
        private readonly Dictionary<string, string> _queries = new Dictionary<string, string>();


        public string this[string token]
        {
            set => _queries[token] = value;
        }

        public void Initialize() { }

        public string GetSqlQuery(string token, ISqlAgent sqlAgent)
        {
            if (!_queries.TryGetValue(token, out var result))
                throw new InvalidOperationException($"The test does not have the query {token}.");

            return result.Replace("?", sqlAgent.ParameterPrefix);
        }
    }
}
