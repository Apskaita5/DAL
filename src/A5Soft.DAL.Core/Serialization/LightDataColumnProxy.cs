using System;
using System.Runtime.Serialization;

namespace A5Soft.DAL.Core.Serialization
{
    /// <summary>
    /// A data proxy class used to serialize LightDataColumn. Public, because otherwise XmlSerializer could not use it.
    /// </summary>
    [Serializable]
    [DataContract(Name = "column", Namespace = "")]
    public sealed class LightDataColumnProxy
    {
        [DataMember(Name = "name", Order = 0)]
        public string ColumnName { get; set; }

        /// <summary>
        /// Gets or sets a name of the column type, see <see cref="SerializedValue.GetTypeName"/>.
        /// </summary>
        [DataMember(Name = "type", Order = 1)]
        public string DataType { get; set; }

        /// <summary>
        /// Gets or sets a caption (null if the same as the name).
        /// </summary>
        [DataMember(Name = "caption", Order = 2, EmitDefaultValue = false)]
        public string Caption { get; set; }

        [DataMember(Name = "nativeType", Order = 3, EmitDefaultValue = false)]
        public string NativeDataType { get; set; }

        [DataMember(Name = "readOnly", Order = 4, EmitDefaultValue = false)]
        public bool ReadOnly { get; set; }
    }
}