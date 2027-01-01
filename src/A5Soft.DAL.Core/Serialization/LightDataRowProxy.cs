using System;
using System.Runtime.Serialization;

namespace A5Soft.DAL.Core.Serialization
{
    /// <summary>
    /// A data proxy class used to serialize LightDataRow. Public, because otherwise XmlSerializer could not use it.
    /// </summary>
    [Serializable]
    [DataContract(Name = "row", Namespace = "")]
    public sealed class LightDataRowProxy
    {
        /// <summary>
        /// Gets or sets the values as text, see <see cref="SerializedValue"/>.
        /// </summary>
        [DataMember(Name = "v", Order = 0)]
        public string[] Values { get; set; }

        /// <summary>
        /// Gets or sets type names of the values that have a different type than the column;
        /// null if there are none.
        /// </summary>
        [DataMember(Name = "t", Order = 1, EmitDefaultValue = false)]
        public string[] Types { get; set; }
    }
}