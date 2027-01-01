using System;

namespace A5Soft.DAL.Core.DbSchema.Fluent
{
    /// <summary>
    /// The first part of a field, see <see cref="TableBuilder.Field"/>. It only has the types, because a field without
    /// a type makes no sense.
    /// </summary>
    public sealed class FieldTypeBuilder
    {
        private readonly TableSchema _table;
        private readonly string _name;


        internal FieldTypeBuilder(TableSchema table, string name)
        {
            _table = table;
            _name = name;
        }

        /// <summary>
        /// See <see cref="DbDataType.Float"/>.
        /// </summary>
        public FieldBuilder Float() => AddField(DbDataType.Float);

        /// <summary>
        /// See <see cref="DbDataType.Real"/>.
        /// </summary>
        public FieldBuilder Real() => AddField(DbDataType.Real);

        /// <summary>
        /// See <see cref="DbDataType.Double"/>.
        /// </summary>
        public FieldBuilder Double() => AddField(DbDataType.Double);

        /// <summary>
        /// See <see cref="DbDataType.Decimal"/>.
        /// </summary>
        /// <param name="decimals">a number of digits after the decimal point</param>
        public FieldBuilder Decimal(int decimals) => AddField(DbDataType.Decimal, decimals);

        /// <summary>
        /// See <see cref="DbDataType.IntegerTiny"/>.
        /// </summary>
        public FieldBuilder IntegerTiny() => AddField(DbDataType.IntegerTiny);

        /// <summary>
        /// See <see cref="DbDataType.IntegerSmall"/>.
        /// </summary>
        public FieldBuilder IntegerSmall() => AddField(DbDataType.IntegerSmall);

        /// <summary>
        /// See <see cref="DbDataType.IntegerMedium"/>.
        /// </summary>
        public FieldBuilder IntegerMedium() => AddField(DbDataType.IntegerMedium);

        /// <summary>
        /// See <see cref="DbDataType.Integer"/>.
        /// </summary>
        public FieldBuilder Integer() => AddField(DbDataType.Integer);

        /// <summary>
        /// See <see cref="DbDataType.IntegerBig"/>.
        /// </summary>
        public FieldBuilder IntegerBig() => AddField(DbDataType.IntegerBig);

        /// <summary>
        /// See <see cref="DbDataType.TimeStamp"/>.
        /// </summary>
        public FieldBuilder TimeStamp() => AddField(DbDataType.TimeStamp);

        /// <summary>
        /// See <see cref="DbDataType.Date"/>.
        /// </summary>
        public FieldBuilder Date() => AddField(DbDataType.Date);

        /// <summary>
        /// See <see cref="DbDataType.DateTime"/>.
        /// </summary>
        public FieldBuilder DateTime() => AddField(DbDataType.DateTime);

        /// <summary>
        /// See <see cref="DbDataType.Time"/>.
        /// </summary>
        public FieldBuilder Time() => AddField(DbDataType.Time);

        /// <summary>
        /// See <see cref="DbDataType.Char"/>.
        /// </summary>
        /// <param name="length">a max length of the text</param>
        public FieldBuilder Char(int length) => AddField(DbDataType.Char, length);

        /// <summary>
        /// See <see cref="DbDataType.VarChar"/>.
        /// </summary>
        /// <param name="length">a max length of the text</param>
        public FieldBuilder VarChar(int length) => AddField(DbDataType.VarChar, length);

        /// <summary>
        /// See <see cref="DbDataType.Text"/>.
        /// </summary>
        public FieldBuilder Text() => AddField(DbDataType.Text);

        /// <summary>
        /// See <see cref="DbDataType.TextMedium"/>.
        /// </summary>
        public FieldBuilder TextMedium() => AddField(DbDataType.TextMedium);

        /// <summary>
        /// See <see cref="DbDataType.TextLong"/>.
        /// </summary>
        public FieldBuilder TextLong() => AddField(DbDataType.TextLong);

        /// <summary>
        /// See <see cref="DbDataType.BlobTiny"/>.
        /// </summary>
        public FieldBuilder BlobTiny() => AddField(DbDataType.BlobTiny);

        /// <summary>
        /// See <see cref="DbDataType.Blob"/>.
        /// </summary>
        public FieldBuilder Blob() => AddField(DbDataType.Blob);

        /// <summary>
        /// See <see cref="DbDataType.BlobMedium"/>.
        /// </summary>
        public FieldBuilder BlobMedium() => AddField(DbDataType.BlobMedium);

        /// <summary>
        /// See <see cref="DbDataType.BlobLong"/>.
        /// </summary>
        public FieldBuilder BlobLong() => AddField(DbDataType.BlobLong);

        /// <summary>
        /// See <see cref="DbDataType.BlobGuid"/>.
        /// </summary>
        public FieldBuilder BlobGuid() => AddField(DbDataType.BlobGuid);

        /// <summary>
        /// See <see cref="DbDataType.Enum"/>.
        /// </summary>
        /// <param name="values">all the allowed values</param>
        public FieldBuilder Enum(params string[] values)
            => AddField(DbDataType.Enum, enumValues: string.Join(",", values ?? Array.Empty<string>()));


        private FieldBuilder AddField(DbDataType dataType, int length = 0, string enumValues = null)
        {
            var field = new FieldSchema
            {
                Name = _name,
                DataType = dataType,
                Length = length,
                EnumValues = enumValues,
                // the default of FieldSchema is unsigned, but a negative number should not be an error by default
                Unsigned = false
            };

            _table.Fields.Add(field);

            return new FieldBuilder(_table, field);
        }
    }
}
