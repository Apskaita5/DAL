using System;

namespace A5Soft.DAL.SQLite.Test.Entities
{
    /// <summary>
    /// Every type of a property that is supported without a converter, and one with a converter.
    /// </summary>
    public class AllValues
    {
        public long? Id { get; set; }

        public string Text { get; set; }

        public bool YesNo { get; set; }

        public short Small { get; set; }

        public int Number { get; set; }

        public long Big { get; set; }

        public double RealNumber { get; set; }

        public decimal Amount { get; set; }

        public DateTime Day { get; set; }

        public DateTime Moment { get; set; }

        public Guid Guid { get; set; }

        public byte[] Bytes { get; set; }

        public State State { get; set; }

        public int? NumberOrNull { get; set; }

        public decimal? AmountOrNull { get; set; }

        public DateTime? MomentOrNull { get; set; }

        public Guid? GuidOrNull { get; set; }

        public State? StateOrNull { get; set; }

        public TimeSpan Duration { get; set; }
    }
}
