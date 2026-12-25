using System;

namespace A5Soft.DAL.Core.MicroOrm.Core
{
    /// <summary>
    /// Creates Guid values that increase in time, so that new primary keys are added to the end of the index.
    /// </summary>
    /// <remarks>The first 48 bits are a UTC timestamp in milliseconds, the rest is random (as in UUID version 7).</remarks>
    internal static class TimeOrderedGuid
    {
        private const int TimestampLength = 6;

        // positions of the timestamp bytes within Guid.ToByteArray(), the most significant one is the first
        private static readonly int[] _blobPositions = { 0, 1, 2, 3, 4, 5 };
        private static readonly int[] _textPositions = { 3, 2, 1, 0, 5, 4 };

        /// <summary>
        /// Creates a new value.
        /// </summary>
        /// <param name="storedAsBlob">whether the value is stored as Blob, see <see cref="ISqlAgent.GuidStoredAsBlob"/>;
        /// Guid.ToByteArray() and Guid.ToString() return the first six bytes in a different order</param>
        public static Guid Create(bool storedAsBlob)
        {
            Span<byte> bytes = stackalloc byte[16];
            Guid.NewGuid().TryWriteBytes(bytes);

            var positions = storedAsBlob ? _blobPositions : _textPositions;
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            for (int i = 0; i < TimestampLength; i++)
            {
                bytes[positions[i]] = (byte)(timestamp >> 8 * (TimestampLength - 1 - i));
            }

            bytes[7] = (byte)(bytes[7] & 0x0F | 0x70); // version 7

            return new Guid(bytes);
        }
    }
}
