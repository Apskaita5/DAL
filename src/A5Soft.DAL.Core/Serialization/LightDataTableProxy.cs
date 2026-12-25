using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace A5Soft.DAL.Core.Serialization
{
    /// <summary>
    /// A data proxy class used to serialize LightDataTable.
    /// </summary>
    [Serializable]
    [DataContract(Name = "tableData", Namespace = "")]
    internal sealed class LightDataTableProxy
    {
        [DataMember(Name = "name", Order = 0, EmitDefaultValue = false)]
        public string TableName { get; set; }

        [DataMember(Name = "dateTimeFormats", Order = 1, EmitDefaultValue = false)]
        public List<string> DateTimeFormats { get; set; }

        [DataMember(Name = "columns", Order = 2)]
        public List<LightDataColumnProxy> Columns { get; set; }

        [DataMember(Name = "rows", Order = 3)]
        public List<LightDataRowProxy> Rows { get; set; }
    }
}
