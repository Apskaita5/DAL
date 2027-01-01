# A5Soft.DAL

A small micro ORM and SQL layer for .NET (netstandard2.1). The same code works with MySql and SQLite.

| Package | |
|---|---|
| `A5Soft.DAL.Core` | the ORM, transactions, database schema and upgrades; does not depend on a database |
| `A5Soft.DAL.MySql` | MySql, by MySqlConnector |
| `A5Soft.DAL.SQLite` | SQLite, by Microsoft.Data.Sqlite; also encrypted databases |

Install the one for your database, it brings the Core with it. All of them should have the same version.

## Example

```csharp
using A5Soft.DAL.Core.DbSchema.Fluent;
using A5Soft.DAL.Core.MicroOrm;
using A5Soft.DAL.Core.MicroOrm.Fluent;
using A5Soft.DAL.SQLite;

public class Client
{
    public Guid? Id { get; set; }
    public string Name { get; set; }
    public decimal Balance { get; set; }
}

[DbSchemaContainer]
internal static class Tables
{
    private static readonly TableBuilder _clients = SchemaFactory.Table("clients")
        .Field("id").Char(32).PrimaryKey()
        .Field("name").VarChar(100).UniqueIndex()
        .Field("balance").Decimal(2);
}

[DbMapContainer]
internal static class Maps
{
    private static readonly EntityMapBuilder<Client> _clients = MapFactory.ForTable<Client>("clients")
        .Key(x => x.Id)
        .Field(x => x.Name).ForDatabaseColumn("name").Required()
        .Field(x => x.Balance).ForDatabaseColumn("balance");
}
```

```csharp
// one agent per database for the whole app; MySql: new MySqlAgent(connectionString, "my_app", null, null)
var agent = new SqliteAgent(string.Empty, "my_app.db", null);
await agent.GetDefaultSchemaManager().InitDatabaseAsync(SchemaFactory.FindSchema(typeof(Client).Assembly));

var orm = agent.GetDefaultOrmService(MapFactory.FindMaps(typeof(Client).Assembly), null);

var client = new Client { Name = "Acme", Balance = 100.5m };
await agent.ExecuteInTransactionAsync(async () =>
{
    await orm.ExecuteInsertAsync(client);
    client.Balance += 10;
    await orm.ExecuteUpdateAsync(client);
});

var saved = await orm.FetchEntityAsync<Client>(client.Id);
```

`InitDatabaseAsync` makes the database the same as the schema, i.e. it also drops the tables and the fields that are not in the
schema. For a database with real data consider the upgrades by code, `ISchemaManager.UpgradeDatabaseAsync`.

An encrypted SQLite database: `new SqliteAgent("Password=secret", "my_app.db", null)`.

MIT license, source code: https://github.com/Apskaita5/DAL
