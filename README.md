# A5Soft.DAL — building a repository project

A manual for the framework as it is actually used: writing the data-access layer of an application.
`A5Soft.DAL.Core` is engine-agnostic; `A5Soft.DAL.MySql` and `A5Soft.DAL.SQLite` supply the engines.

Read this end to end once before writing your first map. Most of what goes wrong in this framework
goes wrong quietly — an unmapped property leaves the row loading normally with the property at its
default value, and you find out much later, from a report.

---

## 1. The pieces

| Type | What it does |
| --- | --- |
| `ISqlAgent` | connection, commands, transactions, engine capabilities |
| `IOrmService` | the micro-ORM: fetch, insert, update, delete, query |
| `ISqlDictionary` | resolves a SQL token to a query for the current engine |
| `ISchemaManager` | compares the database to a gauge schema and repairs it |
| `OrmEntityMap<T>` | the compiled map for one entity; built from your map class |

You do not implement any of them. You write **map classes**, and you obtain services from an agent:

```csharp
var service = agent.GetDefaultOrmService(customPocoMaps, lookupResolver);
var manager = agent.GetDefaultSchemaManager();
```

`customPocoMaps` is a `Dictionary<Type, Type>` of entity type → map type. Every mapped type needs
its own entry; a child is not implied by its parent.

---

## 2. Entity kinds

The framework distinguishes three, and each is mapped differently.

**Entities** are read/write DTOs with public setters. They have a table, a primary key, and may have
children.

**Query results** are fetched by a hand-written query and never persisted. Protected constructor,
protected setters. `IdentityMapQueryResult` carries only a SQL token — it has no table and no
primary key, so `GetFieldsForSelect()` throws and a generated SELECT is impossible by construction.
Their own id is mapped as an ordinary field map.

**Lookups** are data-rich references (a `ClientLookup` instead of a bare `Guid`). Same protected
shape as a query result, but always a select over one table, so the SELECT is generated from the
field names — which means a lookup needs a **keyed** identity map, never `IdentityMapQueryResult`.

---

## 3. Writing a map

```csharp
[DbMap(typeof(InvoiceDto))]
internal class InvoiceDtoMap : InvoiceDto
{
#pragma warning disable IDE0052 // Remove unread private members
    private static readonly IdentityMapParentGuid<InvoiceDto> _identityMap =
        new IdentityMapParentGuid<InvoiceDto>("invoices", "id", nameof(InvoiceDto.Id),
            () => new InvoiceDtoMap(), c => c.Id, (c, v) => c.Id = v);

    private static readonly FieldMapString<InvoiceDto> _numberMap =
        new FieldMapString<InvoiceDto>("number", nameof(InvoiceDto.Number),
            (c, v) => c.Number = v, c => c.Number, FieldPersistenceType.CRUD);
#pragma warning restore IDE0052
}
```

Mapping is by **static field declarations**, not attributes. `OrmEntityMap` reflects over the map
type's static fields, walking the base-type chain, and pulls out whatever is assignable to
`OrmIdentityMapBase<T>`, `OrmFieldMapBase<T>` or `IChildMap<T>`.

Why the shape is what it is:

- **`internal`, non-static** — an implementation detail of the repository project, and custom lookup
  repositories call `internal static` helpers on it.
- **Inherits the entity** — so the map can add fetch helpers when a plain SELECT is not enough, and
  so a map may derive from another map and inherit its field maps.
- **`[DbMap]`** drives autodiscovery. Declare it `Inherited = false`, or a derived map will claim
  its base's entity and discovery will fail on a duplicate key.
- **Factory returns the map class** — fetched instances are map instances; callers see the entity.
- **The pragma** — the fields are read only by reflection, so the IDE reports them as unused.
- **Type parameters name the entity, never the map.** Generic classes are invariant, so
  `OrmIdentityMapBase<InvoiceDtoMap>` is not assignable from `OrmIdentityMapBase<InvoiceDto>`.
  Consequently: **always name the entity type explicitly when calling the ORM** —
  `ExecuteUpdateAsync<InvoiceDto>(x)`. Letting the compiler infer `T` from a map-typed value, or
  from `this` inside a map method, resolves `T` to the map type and throws `NotSupportedException`
  at run time.

An entity with an identity map and children but **no field maps** will not construct.

### Field maps

```csharp
// read/write
new FieldMapString<T>(dbFieldName, propName, valueSetter, valueGetter, persistenceType, updateScope)
// read only (query results, lookups)
new FieldMapString<T>(dbFieldName, propName, valueSetter, isInitializable)
```

`FieldPersistenceType`: `Init = 1`, `Read = 2`, `Insert = 4`, `Update = 8`, `CRUD = 14`, `Full = 15`.

Types: `String`, `Int32`, `NullableInt32`, `Int64`, `Decimal`, `NullableDecimal`, `Double`, `Bool`,
`Date`, `NullableDate`, `Guid`, `NullableGuid`, `Enum<T, TEnum>`, `NullableEnum<T, TEnum>`,
`WithConverter`, plus the audit maps.

**Enums** belong in a **TinyInt** column: the map sends the underlying integral value and the reader
accepts a number or a name. Values must fit the column. Against a genuine SQL `ENUM` column, use
`FieldMapString` and convert in the lambdas — `FieldMapEnum` would send an integer, which MySQL
reads as a 1-based position, and read-back is tolerant enough that the value round-trips *wrongly*
rather than throwing.

**Audit fields** — `FieldMapInsertedAt`, `InsertedBy`, `UpdatedAt`, `UpdatedBy`, taking setter then
getter. The ORM fills them, and every insert and update must pass a `userId` that is neither null
nor whitespace.

### Identity maps

| Map | Key on insert |
| --- | --- |
| `IdentityMapParentGuid`, `IdentityMapChildGuid` | generated when null, otherwise kept as given |
| `IdentityMapParentInt32` | you must assign it — no sequence, uniqueness is yours |
| `IdentityMapParentInt32Autoincrement` | excluded from the INSERT, assigned by the server |
| `IdentityMapParentString` | you must assign it — see the bug below |
| `IdentityMapQueryResult` | none |

Pre-assigning a Guid key before persistence is supported and safe — useful when you need a reference
before the row exists. If your DTO carries an explicit `IsNew` flag, drive `isNewGetter` from it
rather than from `Id == null`, or a pre-assigned key makes a new entity look existing.

> **Bug:** `IdentityMapParentString` built with the 6-argument (non-updatable) constructor throws
> `NullReferenceException` on insert and update — it nulls `UpdatedPrimaryKeyGetter` while
> `GetPrimaryKeyParamForInsert` dereferences it unguarded. Always use the 8-argument constructor for
> string keys.

### Children

```csharp
// deleted list FIRST - declaration order is execution order
private static readonly DeletedChildListMap<InvoiceDto, InvoiceLineDto> _deletedLinesMap =
    new DeletedChildListMap<InvoiceDto, InvoiceLineDto>(nameof(InvoiceDto.DeletedLines),
        c => c.DeletedLines);

private static readonly ChildListMap<InvoiceDto, InvoiceLineDto> _linesMap =
    new ChildListMap<InvoiceDto, InvoiceLineDto>(nameof(InvoiceDto.Lines),
        c => c.Lines ?? new List<InvoiceLineDto>(),
        (c, v) => c.Lines = v ?? new List<InvoiceLineDto>(),
        l => l.IsNew, l => l.IsDirty);
```

Rules that are easy to get wrong:

- The **child never maps the parent id**. The column is named once, as the identity map's
  `parentIdFieldName`. Mapping it as a field too puts it in the INSERT twice (MySQL error 1110).
- **Deleted list before the live list**, or a re-added row collides with the row being deleted.
- The live list's getter **must not return null** — it is iterated without a guard.
- Only **persisted** rows may go in the deleted list; a null id throws.
- The deleted map **clears the list it is given**, so never hand it a filtered copy.
- `isDirty` is consulted only for updates. Without dirty tracking it must be `true`, which updates
  every existing child on every parent save — fine for a handful of rows, expensive for an order
  with hundreds of lines. Give such DTOs an `IsDirty` flag.

### Lookup-valued properties

```csharp
new LookupFieldMapGuid<InvoiceDto, ClientLookup>("client_id", nameof(InvoiceDto.Client),
    (c, v) => c.Client = v, c => c.Client?.Id.AsNullableGuid(), FieldPersistenceType.CRUD);
```

The setter receives the resolved lookup, the getter yields the key. Resolution goes through
`ILookupResolver`, which serves from a cache — not a query per row.

---

## 4. Using the ORM

| Operation | Call | Notes |
| --- | --- | --- |
| fetch one | `FetchEntityAsync<T>(id, ct)` | children load automatically |
| fetch all | `FetchAllEntitiesAsync<T>(ct)` | generated select-all, no ORDER BY |
| query | `QueryAsync<T>(parameters, ct)` | uses the map's SQL token |
| insert | `ExecuteInsertAsync<T>(x, userId)` | self-wraps in a transaction if the map has children |
| update | `ExecuteUpdateAsync<T>(x, userId)` | same |
| delete | `ExecuteDeleteAsync<T>(x)` | **does not cascade** |

The asymmetry matters: insert and update need no explicit transaction; **delete does**, and has to
learn the children first.

```csharp
var instance = await service.FetchEntityAsync<InvoiceDto>(id, ct);   // outside the transaction
await service.Agent.ExecuteInTransactionAsync(async () =>
{
    foreach (var line in instance.Lines) await service.ExecuteDeleteAsync<InvoiceLineDto>(line);
    await service.ExecuteDeleteAsync<InvoiceDto>(instance);
}, ct);
```

**Never insert a child with `ExecuteInsertAsync`.** The INSERT statement is cached per type on first
use, *including its extra parameters*; one such call permanently caches an INSERT with no FK column
and every later child insert writes an orphan row. The parent's `ChildListMap` calls
`ExecuteInsertChildAsync` for you.

### Hand-written queries

Field maps read **by property name**, so every column of a query token must be aliased to the mapped
property name (matched case-insensitively). A lookup-valued column is aliased to the *lookup
property*: `AS Client`, not `AS client_id`.

Query tokens live in SQL repository xml files. `XmlFolderSqlDictionary` takes **folders**, loads
every repository file beneath them recursively, merges per engine and rejects duplicate tokens. If
your app supports several engines, every token must exist for each of them — the framework will not
tell you otherwise until the missing query runs.

---

## 5. Transactions

Only scoped delegates are exposed:

```csharp
Task ExecuteInTransactionAsync(Func<Task> method, CancellationToken ct = default);
Task<TResult> FetchInTransactionAsync<TResult>(Func<Task<TResult>> method, CancellationToken ct = default);
```

There is no Begin/Commit/Rollback, so any unit-of-work abstraction you build on top must be
delegate-shaped too.

The current transaction lives in a **static `AsyncLocal`** on the agent class. Three consequences:

1. **One agent and one `IOrmService` can be shared by everything** — the transaction is scoped to
   the async flow, not the instance, so concurrent work does not interfere.
2. **Nesting is safe and intended.** An inner `ExecuteInTransactionAsync` joins the outer one rather
   than opening a second, so a repository method that transacts internally still composes.
3. **`GetCopy()` gives no isolation** — two instances in one async flow share the transaction. It
   exists for a second agent over the same configuration (schema work, cloning), not concurrency.

**Leave `UseTransactionPerInstance` false** — set it explicitly. It moves the transaction to an
instance field: with a shared agent every caller then shares one transaction and one caller's commit
commits another's work; with an agent per unit of work, nesting breaks instead. No arrangement is
safe.

Outside a transaction each reader opens its own connection; inside one they share the transaction's.
So adopt the invariant **fetch outside transactions, mutate inside them** — that is also what makes
lookup resolution during row loading safe.

---

## 6. Schema and migration

The gauge schema is xml. Each file carries an `ExtensionGuid`; exactly one — the application's base
schema — has none, and `ReadAggregateDbSchema(files, forExtensions)` merges them, rejecting any
extension that redefines an existing table. Note the asymmetry with queries: **schemas are files,
queries are folders**.

At startup:

```csharp
if (!await agent.DatabaseExistsAsync(ct) || await agent.DatabaseEmptyAsync(ct))
    await manager.InitDatabaseAsync(gaugeSchema);          // not CreateDatabaseAsync
else
{
    var errors = await manager.GetDbSchemaErrorsAsync(gaugeSchema, ct);
    // apply errors.SelectMany(e => e.SqlStatementsToRepair) via ExecuteCommandBatchAsync
}
```

- `InitDatabaseAsync` handles both "database missing" and "database exists but is empty";
  `CreateDatabaseAsync` fails the second case.
- Validate the gauge schema first: `GetDataErrorsString()`, then `AllIndexesUnique()` /
  `SetSafeIndexNames()` — extension schemas are authored in isolation, so index name collisions only
  appear once merged.
- Repair order is dependency-safe: the errors are sorted by error type — tables, then fields, then
  indexes, then removals.
- `GetDbSchemaErrors` throws if a transaction is in progress.
- **`IsRepairable` is true for anything carrying repair statements, including DROP TABLE and DROP
  COLUMN.** Applying every repairable error will drop tables an extension no longer declares, drop
  columns an older application version does not know about, and drop tables created outside the
  schema. Decide deliberately whether that is what you want; if not, apply only the additive error
  types and report the rest.

---

## 7. Pitfalls, collected

- Map caching is **process-wide and static**, keyed by entity type and populated on first use.
  Register every map before the first ORM call; late registrations are silently ignored.
- The INSERT statement is cached with its extra parameters (see above).
- A child mapping its own parent id → duplicate column.
- Child map declaration order is execution order.
- `ExecuteDeleteAsync` does not cascade.
- `ChildListMap`'s getter must not return null.
- Query results cannot use a generated SELECT; lookups cannot use `IdentityMapQueryResult`.
- Audit fields reject a null *or whitespace* `userId`.
- `Extensions.IsNullOrWhiteSpace(this string)` and `IsNull<T>(this T)` are `internal` — framework
  source uses them everywhere, your code cannot.

---

## 8. Verifying without a database

`OrmEntityMap<T>` is public and its mapping methods run offline:

```csharp
var m = new OrmEntityMap<InvoiceDto>(typeof(InvoiceDtoMap));
m.GetFieldsForSelect();
m.GetFieldsForInsert();
m.GetParamsForInsert(instance, extraParameters);
m.HasChildren;
```

That catches duplicate columns, missing field maps and audit mistakes in seconds.

It does **not** catch the most common mistake, which is a property nobody mapped — nothing throws,
the value is simply never loaded. For that, write a reflection test over your maps: every entity has
a map, and every property the ORM should populate is named by some map. Read the property names from
the maps' static fields (`PropName`, and `PrimaryKeyPropName` on identity maps) rather than through
`OrmEntityMap`, since `GetFieldsForSelect()` throws on a query-result map. Verify the test against
deliberately broken fixtures: a green run on an unproven validator means nothing.
