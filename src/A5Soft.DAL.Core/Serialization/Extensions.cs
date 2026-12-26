using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using A5Soft.DAL.Core.DbSchema;
using A5Soft.DAL.Core.SqlDictionary;

namespace A5Soft.DAL.Core.Serialization
{
    public static class Extensions
    {

        /// <summary>
        /// Serializes a <see cref="LightDataTable"/> instance to string
        /// using the <see cref="ISerializer"/> implementation specified.
        /// </summary>
        /// <param name="table">a <see cref="LightDataTable"/> instance to serialize</param>
        /// <param name="serializer"><see cref="ISerializer"/> implementation to use for serialization</param>
        /// <returns>serialized string that contains the table's data</returns>
        /// <remarks><see cref="LightDataTable"/> is not serializable by all of the serializers
        /// as it has readonly properties. Therefore a POCO proxy is used.</remarks>
        public static string Serialize(this LightDataTable table, ISerializer serializer)
        {
            if (null == table) throw new ArgumentNullException(nameof(table));
            if (null == serializer) throw new ArgumentNullException(nameof(serializer));

            return serializer.Serialize(table.GetLightDataTableProxy());
        }

        /// <summary>
        /// Serializes a <see cref="LightDataTable"/> instance to JSON.
        /// </summary>
        /// <param name="table">a <see cref="LightDataTable"/> instance to serialize</param>
        /// <returns>serialized JSON string that contains the table's data</returns>
        /// <remarks>The format is the same as the one used by Json.NET, i.e. JsonConvert.SerializeObject(table).</remarks>
        public static string Serialize(this LightDataTable table)
        {
            if (null == table) throw new ArgumentNullException(nameof(table));

            return new JsonSerializer().Serialize(table);
        }

        /// <summary>
        /// Deserializes a string to a <see cref="LightDataTable"/> instance 
        /// using the <see cref="ISerializer"/> implementation specified.
        /// </summary>
        /// <param name="serializedData">serialized string that contains the table's data</param>
        /// <param name="serializer"><see cref="ISerializer"/> implementation to use for serialization</param>
        /// <returns>a deserialized <see cref="LightDataTable"/> instance</returns>
        /// <remarks><see cref="LightDataTable"/> is not serializable by all of the serializers
        /// as it has readonly properties. Therefore a POCO proxy is used.</remarks>
        public static LightDataTable Deserialize(string serializedData, ISerializer serializer)
        {
            if (serializedData.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(serializedData));
            if (null == serializer) throw new ArgumentNullException(nameof(serializer));

            var proxy = serializer.Deserialize<LightDataTableProxy>(serializedData);

            return new LightDataTable(proxy);
        }

        /// <summary>
        /// Deserializes a JSON string to a <see cref="LightDataTable"/> instance.
        /// </summary>
        /// <param name="serializedData">serialized JSON string that contains the table's data</param>
        /// <returns>a deserialized <see cref="LightDataTable"/> instance</returns>
        public static LightDataTable Deserialize(string serializedData)
        {
            if (serializedData.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(serializedData));

            return new JsonSerializer().Deserialize<LightDataTable>(serializedData);
        }

        /// <summary>
        /// Saves <see cref="SqlRepository"/> instance (serialized) data to the XML file specified.
        /// </summary>
        /// <param name="repository">a <see cref="SqlRepository"/> instance to save</param>
        /// <param name="filePath">a path to the file</param>
        public static void SaveToXmlFile(this SqlRepository repository, string filePath)
        {
            if (null == repository) throw new ArgumentNullException(nameof(repository));
            if (filePath.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(filePath));

            var serializer = new XmlSerializer();

            File.WriteAllText(filePath, serializer.Serialize(repository), Constants.DefaultXmlFileEncoding);
        }

        /// <summary>
        /// Creates an <see cref="SqlRepository"/> instance using (serialized) data in the XML file specified.
        /// </summary>
        /// <param name="filePath">a path to the file</param>
        public static SqlRepository ReadSqlRepositoryFromXmlFile(string filePath)
        {
            return ReadFromXmlFile<SqlRepository>(filePath);
        }

        /// <summary>
        /// Saves <see cref="Schema"/> instance (serialized) data to the XML file specified.
        /// </summary>
        /// <param name="schema">a <see cref="Schema"/> instance to save</param>
        /// <param name="filePath">a path to the file</param>
        public static void SaveToXmlFile(this Schema schema, string filePath)
        {
            if (null == schema) throw new ArgumentNullException(nameof(schema));
            if (filePath.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(filePath));

            var serializer = new XmlSerializer();

            File.WriteAllText(filePath, serializer.Serialize(schema), Constants.DefaultXmlFileEncoding);
        }

        /// <summary>
        /// Creates a <see cref="Schema"/> instance using (serialized) data in the XML file specified.
        /// </summary>
        /// <param name="filePath">a path to the file</param>
        public static Schema ReadDbSchemaFromXmlFile(string filePath)
        {
            return ReadFromXmlFile<DbSchema.Schema>(filePath);
        }

        private static T ReadFromXmlFile<T>(string filePath)
        {
            if (filePath.IsNullOrWhiteSpace()) throw new ArgumentNullException(nameof(filePath));
            if (!File.Exists(filePath)) throw new FileNotFoundException($"File {filePath} not found.", filePath);

            var serializer = new XmlSerializer();

            try
            {
                // the encoding is defined by the byte order mark (if any), otherwise it is UTF-8
                return serializer.Deserialize<T>(File.ReadAllText(filePath));
            }
            catch (InvalidOperationException ex)
            {
                try
                {
                    // UTF-16 without a byte order mark
                    return serializer.Deserialize<T>(File.ReadAllText(filePath, Encoding.Unicode));
                }
                catch (InvalidOperationException)
                {
                    // the first exception describes the actual problem
                    throw new InvalidDataException(
                        $"File '{filePath}' format is invalid: {ex.InnerException?.Message ?? ex.Message}", ex);
                }
            }
        }

        /// <summary>
        /// Loads a collection of <see cref="Schema"/> from the XML files,
        /// that are located in the folderPath specified (including subfolders),
        /// and creates an aggregate schema for the extensions specified
        /// (or all of the schemas if the extensions are not specified (null)).
        /// </summary>
        /// <param name="files">path to the files</param>
        /// <param name="forExtensions">identifiers (guid's) of the extensions to use
        /// (if null, will use all the available schemas)</param>
        public static Schema ReadAggregateDbSchema(IEnumerable<string> files, 
            Guid[] forExtensions = null)
        {
            if (null == files) throw new ArgumentNullException(nameof(files));

            var result = new List<DbSchema.Schema>();

            foreach (var filePath in files)
            {
                var item = ReadDbSchemaFromXmlFile(filePath);
                if (null == forExtensions || item.ExtensionGuid.IsNullOrWhiteSpace()
                    || forExtensions.Contains(new Guid(item.ExtensionGuid)))
                    result.Add(item);
            }

            if (result.Count < 1)
                throw new InvalidOperationException("No schemas found.");

            return new DbSchema.Schema(result, forExtensions);
        }
    }
}
