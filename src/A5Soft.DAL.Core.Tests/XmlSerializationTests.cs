using A5Soft.DAL.Core.Serialization;
using FluentAssertions;
using System;
using Xunit;
using Serializer = A5Soft.DAL.Core.Serialization.Extensions;

namespace A5Soft.DAL.Core.Test
{
    public class XmlSerializationTests
    {
        [Fact]
        public void Table_can_be_serialized_as_xml()
        {
            var date = new DateTime(2026, 12, 31, 23, 59, 58);
            var table = new LightDataTable { TableName = "entries" };
            table.Columns.Add("text", typeof(string));
            table.Columns.Add("amount", typeof(decimal));
            table.Columns.Add("date", typeof(DateTime));
            table.Rows.Add(new object[] { "a <b> & ą", 1.20m, date });
            table.Rows.Add(new object[] { null, null, null });
            var serializer = new XmlSerializer();

            var copy = Serializer.Deserialize(table.Serialize(serializer), serializer);

            copy.TableName.Should().Be("entries");
            copy.Rows[0].GetString("text").Should().Be("a <b> & ą");
            copy.Rows[0].GetDecimal("amount").Should().Be(1.20m);
            copy.Rows[0].GetDateTime("date").Should().Be(date);
            copy.Rows[1].IsNull("text").Should().BeTrue();
            copy.Rows[1].IsNull("date").Should().BeTrue();
        }
    }
}
