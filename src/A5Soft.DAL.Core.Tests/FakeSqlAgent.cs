using System;
using System.Reflection;

namespace A5Soft.DAL.Core.Test
{
    /// <summary>
    /// An agent without a database that only has the settings of an engine.
    /// </summary>
    public class FakeSqlAgent : DispatchProxy
    {
        private string _sqlImplementationId;
        private bool _guidStoredAsBlob;


        public static ISqlAgent Create(string sqlImplementationId, bool guidStoredAsBlob = false)
        {
            var result = Create<ISqlAgent, FakeSqlAgent>();
            ((FakeSqlAgent)(object)result)._sqlImplementationId = sqlImplementationId;
            ((FakeSqlAgent)(object)result)._guidStoredAsBlob = guidStoredAsBlob;
            return result;
        }

        protected override object Invoke(MethodInfo targetMethod, object[] args)
        {
            switch (targetMethod.Name)
            {
                case "get_" + nameof(ISqlAgent.SqlImplementationId): return _sqlImplementationId;
                case "get_" + nameof(ISqlAgent.GuidStoredAsBlob): return _guidStoredAsBlob;
                case "get_" + nameof(ISqlAgent.BooleanStoredAsTinyInt): return true;
                default: throw new NotSupportedException($"The test agent does not have {targetMethod.Name}.");
            }
        }
    }
}
