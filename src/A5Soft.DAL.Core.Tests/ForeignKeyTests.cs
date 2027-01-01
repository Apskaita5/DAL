using A5Soft.DAL.Core.DbSchema;
using FluentAssertions;
using System;
using Xunit;

namespace A5Soft.DAL.Core.Test
{
    public class ForeignKeyTests
    {
        [Theory]
        [InlineData("parents", "id")]
        [InlineData("Parents", "CODE")]
        [InlineData("children", "id")]
        public void Reference_to_a_unique_field_is_valid(string refTable, string refField)
            => CreateSchema(refTable, refField).GetForeignKeyErrors().Should().BeEmpty();

        [Theory]
        [InlineData("parent", "id", "*parent.id, which does not exist*")]
        [InlineData("parents", "cod", "*parents.cod, which does not exist*")]
        [InlineData("parents", "name", "*parents.name, which is neither a primary key nor has a unique index*")]
        public void Wrong_reference_is_found(string refTable, string refField, string message)
            => CreateSchema(refTable, refField).GetForeignKeyErrors().Should().ContainSingle().Which.Should().Match(message);

        [Theory]
        [InlineData(ForeignKeyActionType.SetNull, ForeignKeyActionType.Cascade)]
        [InlineData(ForeignKeyActionType.Restrict, ForeignKeyActionType.SetNull)]
        public void Only_a_nullable_field_can_be_set_to_null(ForeignKeyActionType onDelete, ForeignKeyActionType onUpdate)
        {
            var schema = CreateSchema("parents", "id");
            var foreignKey = schema.Tables[0].Fields[1];
            foreignKey.OnDeleteForeignKey = onDelete;
            foreignKey.OnUpdateForeignKey = onUpdate;

            foreignKey.NotNull = false;
            schema.GetForeignKeyErrors().Should().BeEmpty();
            foreignKey.NotNull = true;
            schema.GetForeignKeyErrors().Should().ContainSingle().Which.Should().Match("*would set parent to null*");
        }

        [Fact]
        public void Plugin_can_reference_the_tables_of_the_app()
        {
            var plugin = CreateSchema("clients", "id");
            var clients = CreateTable("clients", CreateField("id", IndexType.Primary));

            plugin.GetForeignKeyErrors().Should().ContainSingle();
            plugin.GetForeignKeyErrors(new[] { clients }).Should().BeEmpty();
        }

        [Fact]
        public void Index_name_needs_a_table()
            => CreateField("x", IndexType.Simple).Invoking(f => f.SetSafeIndexName(null)).Should().Throw<ArgumentNullException>();


        private static Schema CreateSchema(string refTable, string refField)
        {
            var foreignKey = CreateField("parent", IndexType.ForeignKey);
            foreignKey.RefTable = refTable;
            foreignKey.RefField = refField;

            var result = new Schema();
            result.Tables.Add(CreateTable("children", CreateField("id", IndexType.Primary), foreignKey));
            result.Tables.Add(CreateTable("parents", CreateField("id", IndexType.Primary),
                CreateField("code", IndexType.Unique), CreateField("name", IndexType.Simple)));
            return result;
        }

        private static TableSchema CreateTable(string name, params FieldSchema[] fields)
        {
            var result = new TableSchema { Name = name };
            result.Fields.AddRange(fields);
            return result;
        }

        private static FieldSchema CreateField(string name, IndexType indexType)
            => new FieldSchema { Name = name, DataType = DbDataType.Integer, IndexType = indexType, IndexName = name + "_index" };
    }
}
