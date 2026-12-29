using System;

namespace A5Soft.DAL.Core.TypeConverters
{
    /// <summary>
    /// Internal exception that externally "looks like" a FormatException
    /// used to simplify throwing by multiple methods.
    /// </summary>
    internal class ConversionException : FormatException
    {
        public ConversionException(object actualValue, Type expectedType)
            : base(string.Format("Type {0} cannot be converted to type {1} (value.ToString() = {2}).",
                actualValue?.GetType().FullName ?? "[null]", expectedType?.FullName ?? "[null]",
                actualValue?.ToString() ?? "[null]"))
        { }

        public ConversionException(object actualValue, Type expectedType, int index)
            : base(string.Format("Type {0} cannot be converted to type {1} (value.ToString() = {2}) at index {3}.",
                actualValue?.GetType().FullName ?? "[null]", expectedType?.FullName ?? "[null]",
                actualValue?.ToString() ?? "[null]", index))
        { }

        public ConversionException(object actualValue, Type expectedType, string fieldName)
            : base(string.Format("Type {0} cannot be converted to type {1} (value.ToString() = {2}) at field {3}.",
                actualValue?.GetType().FullName ?? "[null]", expectedType?.FullName ?? "[null]",
                actualValue?.ToString() ?? "[null]", fieldName))
        { }

        public ConversionException(string message)
            : base(message)
        { }
    }
}
