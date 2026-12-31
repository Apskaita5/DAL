using FluentAssertions;
using System;
using System.Globalization;
using System.Text;
using Xunit;

namespace A5Soft.DAL.Core.Test
{
    /// <summary>
    /// The engines return other types than the properties have, e.g. SQLite only has INTEGER, REAL, TEXT and BLOB.
    /// </summary>
    public class TypeConversionTests
    {
        [Theory]
        [InlineData(5L)]
        [InlineData(5)]
        [InlineData((short)5)]
        [InlineData((byte)5)]
        [InlineData(5d)]
        [InlineData("5")]
        public void Numbers(object value)
        {
            var row = GetRow(value);

            row.GetInt64(0).Should().Be(5);
            row.GetInt32(0).Should().Be(5);
            row.GetInt16(0).Should().Be(5);
            row.GetByte(0).Should().Be(5);
            row.GetDecimal(0).Should().Be(5);
            row.GetDouble(0).Should().Be(5);
            row.GetInt32Nullable(0).Should().Be(5);
        }

        [Fact]
        public void Number_that_does_not_fit_is_an_error()
        {
            GetRow(3_000_000_000L).Invoking(r => r.GetInt32(0)).Should().Throw<FormatException>();
            GetRow(1e30).Invoking(r => r.GetDecimal(0)).Should().Throw<FormatException>();
            // the double of decimal.MaxValue is greater than decimal.MaxValue
            GetRow((double)decimal.MaxValue).Invoking(r => r.GetDecimal(0)).Should().Throw<FormatException>();
            GetRow("text").Invoking(r => r.GetInt32(0)).Should().Throw<FormatException>();
        }

        [Theory]
        [InlineData(1L, true)]
        [InlineData(0L, false)]
        [InlineData(true, true)]
        [InlineData((sbyte)1, true)]
        public void Booleans(object value, bool expected)
        {
            GetRow(value).GetBoolean(0).Should().Be(expected);
        }

        [Fact]
        public void Guids()
        {
            var expected = Guid.NewGuid();

            GetRow(expected).GetGuid(0).Should().Be(expected);
            GetRow(expected.ToString("N")).GetGuid(0).Should().Be(expected);
            GetRow(expected.ToString()).GetGuid(0).Should().Be(expected);
            GetRow(DBNull.Value).GetGuidNullable(0).Should().BeNull();
        }

        [Theory]
        [InlineData(2L)]
        [InlineData("2")]
        [InlineData("Tuesday")]
        public void Enums(object value)
        {
            GetRow(value).GetEnum<DayOfWeek>(0).Should().Be(DayOfWeek.Tuesday);
        }

        [Fact]
        public void Dates()
        {
            GetRow("2026-12-30 23:59:58").GetDateTime(0).Should().Be(new DateTime(2026, 12, 30, 23, 59, 58));
            GetRow("2026-12-30").GetDateTime(0).Should().Be(new DateTime(2026, 12, 30));
            GetRow(new DateTime(2026, 12, 30)).GetDateTime(0).Should().Be(new DateTime(2026, 12, 30));
            GetRow(DBNull.Value).GetDateTimeNullable(0).Should().BeNull();
        }

        [Fact]
        public void Numbers_do_not_depend_on_the_culture()
        {
            var culture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("lt-LT");

                GetRow("1234.5").GetDecimal(0).Should().Be(1234.5m);
                GetRow(1234.5m).GetString(0).Should().Be("1234.5");
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        }

        [Fact]
        public void Null_is_only_allowed_for_a_nullable()
        {
            var row = GetRow(DBNull.Value);

            row.Invoking(r => r.GetInt32(0)).Should().Throw<Exception>();
            row.GetInt32Nullable(0).Should().BeNull();
            row.GetDecimalNullable(0).Should().BeNull();
            row.GetInt32OrDefault(0, 7).Should().Be(7);
            row.TryGetInt32(0, out _).Should().BeFalse();
        }

        [Fact]
        public void Bytes()
        {
            var expected = Encoding.UTF8.GetBytes("ąčę");

            GetRow(expected).GetByteArray(0).Should().Equal(expected);
        }


        private static LightDataRow GetRow(object value)
        {
            var table = new LightDataTable();
            table.Columns.Add("a", value is DBNull ? typeof(string) : value.GetType());
            return table.Rows.Add(new[] { value });
        }
    }
}
