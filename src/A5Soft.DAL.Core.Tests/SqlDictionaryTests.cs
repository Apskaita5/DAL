using A5Soft.DAL.Core.Serialization;
using A5Soft.DAL.Core.SqlDictionary;
using FluentAssertions;
using System;
using System.IO;
using Xunit;

namespace A5Soft.DAL.Core.Test
{
    public sealed class SqlDictionaryTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "dal_test_" + Guid.NewGuid().ToString("N"));
        private readonly ISqlAgent _agent = FakeSqlAgent.Create("sqlite");


        public SqlDictionaryTests()
        {
            Directory.CreateDirectory(_folder);
        }


        public void Dispose() => Directory.Delete(_folder, true);

        [Fact]
        public void Queries_of_all_the_files_are_found()
        {
            Save("a", "sqlite", "First", "SELECT 1");
            Save("b", "sqlite", "Second", "SELECT 2");
            Save("c", "mysql", "First", "SELECT 3");
            var dictionary = new XmlFolderSqlDictionary(new[] { _folder });

            dictionary.GetSqlQuery("First", _agent).Should().Be("SELECT 1");
            dictionary.GetSqlQuery("Second", _agent).Should().Be("SELECT 2");
        }

        [Fact]
        public void Unknown_token_is_an_error_with_its_name()
        {
            Save("a", "sqlite", "First", "SELECT 1");
            var dictionary = new XmlFolderSqlDictionary(new[] { _folder });

            dictionary.Invoking(d => d.GetSqlQuery("Nothing", _agent)).Should().Throw<InvalidOperationException>()
                .WithMessage("*Nothing*");
        }

        [Fact]
        public void Engine_without_queries_is_an_error()
        {
            Save("a", "mysql", "First", "SELECT 1");
            var dictionary = new XmlFolderSqlDictionary(new[] { _folder });

            dictionary.Invoking(d => d.GetSqlQuery("First", _agent)).Should().Throw<InvalidOperationException>()
                .WithMessage("*sqlite*");
        }

        [Fact]
        public void Same_token_twice_is_an_error_with_the_file()
        {
            Save("a", "sqlite", "First", "SELECT 1");
            Save("b", "sqlite", "First", "SELECT 2");

            FluentActions.Invoking(() => new XmlFolderSqlDictionary(new[] { _folder }, true)).Should()
                .Throw<InvalidDataException>().WithMessage("*First*");
        }


        private void Save(string file, string engine, string token, string query)
        {
            var repository = new SqlRepository { Application = "Test", SqlImplementation = engine };
            repository.Items.Add(new SqlRepositoryItem { Token = token, Query = query });
            repository.SaveToXmlFile(Path.Combine(_folder, file + ".xml"));
        }
    }
}
