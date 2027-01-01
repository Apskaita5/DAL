namespace A5Soft.DAL.Core.DbSchema
{
    /// <summary>
    /// Represents canonical database field types.
    /// </summary>
    public enum DbDataType
    {
        Float,
        Real,
        Double,
        /// <summary>
        /// Its length is a number of digits after the decimal point. MySql rounds a value that has more of them, SQLite does not.
        /// SQLite stores such values as floating point numbers, i.e. only 15 digits are exact, and ROUND differs
        /// from the one of MySql, see the remarks of SqliteAgent.
        /// </summary>
        Decimal,
        IntegerTiny,
        IntegerSmall,
        IntegerMedium,
        Integer,
        IntegerBig,
        TimeStamp,
        Date,
        /// <summary>
        /// MySql rounds it to whole seconds, e.g. the last tick of 2026-12-31 is saved as 2027-01-01 00:00:00. SQLite does not.
        /// </summary>
        DateTime,
        /// <summary>
        /// Do not map a field of this type. A TimeSpan is saved as a number (ticks), which MySql refuses here, and a DateTime
        /// cannot be loaded from it. Use <see cref="IntegerBig"/> for a TimeSpan.
        /// </summary>
        Time,
        Char,
        VarChar,
        Text,
        TextMedium,
        TextLong,
        /// <summary>
        /// Cannot be a key or have an index in MySql. For a Guid use <see cref="BlobGuid"/>.
        /// </summary>
        BlobTiny,
        Blob,
        BlobMedium,
        BlobLong,
        Enum,
        /// <summary>
        /// A Guid if <see cref="ISqlAgent.GuidStoredAsBlob"/> is set, i.e. BINARY(16) in MySql. Otherwise use
        /// <see cref="Char"/> with the length 32.
        /// </summary>
        BlobGuid
    }
}
