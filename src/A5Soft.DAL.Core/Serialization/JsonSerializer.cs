using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;

namespace A5Soft.DAL.Core.Serialization
{
    /// <summary>
    /// Serializer implementation for JSON, that is a part of .NET Standard (no package required).
    /// Only supports the types that are marked with DataContract attribute.
    /// </summary>
    internal sealed class JsonSerializer : ISerializer
    {

        ///<inheritdoc cref="ISerializer"/>
        public T Deserialize<T>(string serializedString)
        {
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(serializedString)))
            {
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(ms);
            }
        }

        ///<inheritdoc cref="ISerializer"/>
        public string Serialize<T>(T objectToSerialize)
        {
            using (var ms = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(T)).WriteObject(ms, objectToSerialize);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

    }
}
