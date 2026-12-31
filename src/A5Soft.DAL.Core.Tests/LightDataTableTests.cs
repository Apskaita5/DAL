using A5Soft.DAL.Core.Serialization;
using FluentAssertions;
using System;
using System.Linq;
using Xunit;
using Serializer = A5Soft.DAL.Core.Serialization.Extensions;

namespace A5Soft.DAL.Core.Test
{
    public class LightDataTableTests
    {
        [Fact]
        public void Copies_keep_the_values_and_the_nulls()
        {
            var table = CreateTable();

            foreach (var copy in new[] { table.Clone(), Serializer.Deserialize(table.Serialize()) })
            {
                copy.Rows[0].GetInt32("number").Should().Be(1);
                copy.Rows[0].GetString("text").Should().Be("a");
                copy.Rows[1].IsNull("text").Should().BeTrue();
                copy.Rows[1].IsNull(1).Should().BeTrue();
            }

            var dataTable = table.ToDataTable();
            dataTable.Rows[0]["number"].Should().Be(1);
            dataTable.Rows[1]["text"].Should().Be(DBNull.Value);
        }

        [Fact]
        public void IsDBNull_is_only_true_for_DBNull()
        {
            var table = CreateTable();
            var withDbNull = table.Rows.Add(new object[] { 3, DBNull.Value });
            var withNull = table.Rows[1];

            withDbNull.IsDBNull("text").Should().BeTrue();
            withDbNull.IsNull("text").Should().BeTrue();
            withNull.IsDBNull("text").Should().BeFalse();
            withNull.IsNull("text").Should().BeTrue();
        }

        [Fact]
        public void RemoveAt_removes_the_row_at_the_index()
        {
            var table = CreateTable();
            table.Rows.Add(table.Rows[0]); // the same row twice

            table.Rows.RemoveAt(2);

            table.Rows.Select(r => r.GetInt32(0)).Should().Equal(1, 2);
        }

        [Fact]
        public void Unknown_column_is_an_error()
        {
            CreateTable().Rows[0].Invoking(r => r.GetInt32("nothing")).Should().Throw<ArgumentException>()
                .WithMessage("*nothing*");
        }


        private static LightDataTable CreateTable()
        {
            var result = new LightDataTable();
            result.Columns.Add("number", typeof(int));
            result.Columns.Add("text", typeof(string));
            result.Rows.Add(new object[] { 1, "a" });
            result.Rows.Add(new object[] { 2, null });
            return result;
        }
    }
}
