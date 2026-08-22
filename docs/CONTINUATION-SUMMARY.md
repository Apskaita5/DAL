# DAL skill — continuation summary

Import alongside `dal-framework.skill` to resume improving the skill in a new chat. Everything
below was established in the originating session; treat it as settled unless you change it.

## How the skill was built

The framework source (`DAL-main.zip`) was extracted and read; `A5Soft.DAL.Core` was retargeted to
net8.0 (no source change) and compiled, then `OrmEntityMap<T>` was driven offline to render the
SELECT/INSERT/UPDATE the engine services would build. Every claim in the skill was verified this
way rather than inferred. **Keep that standard**: if a new claim cannot be executed, mark it
unverified rather than asserting it.

Not compile-verified, for lack of NuGet access: `MySqlAgentFactory` / `SqliteAgentFactory` (their
engine packages could not be restored). Both are one-line wrappers over a public agent constructor.

## Conventions the user specified (authoritative)

### Map classes
1. Static members wrapped in `#pragma warning disable IDE0052` / `restore`.
2. A map is **`internal`, not static** — an internal class within the repository project.
3. A map **inherits the entity it maps**: `InvoiceDtoMap : InvoiceDto`.
4. `[DbMap(typeof(Entity))]` on every map, for reflection autodiscovery. The attribute lives in the
   repository project and is declared `Inherited = false, AllowMultiple = false` (the user approved
   this change after a derived map broke discovery with a duplicate key).
5. The identity map factory constructs the **map** class, not the entity — maps may carry extra
   fetch methods when a plain SELECT is not enough. Callers still see the entity type.
6. CARMA `DomainEntityIdentity<T>` converts via app-level extension methods `ToIdentity<T>()`,
   `AsGuid()`, `AsNullableGuid()`. Assume they exist; they live in the repository project's root
   namespace.
7. **Child entities do not include the parent id** — no property, no field map. The ORM filters by
   `parentIdFieldName` on fetch and supplies the value on insert; a child's parent never changes.
8. Identity and field maps are always parameterised on the **entity** type, never the map type.

### Entity kinds
- **Query results**: protected ctor, protected setters, fetched by a hand-written query, never
  persisted. Their own id is mapped by an **ordinary field map**, not the identity map.
- **Lookups**: same shape, but always a select over one table, so the SELECT is generated and they
  need a **keyed** identity map (`IdentityMapParent*`), never `IdentityMapQueryResult`.
- Setters cast to the map type first: `(c, v) => M(c).Name = v` with
  `private static XMap M(X value) => (XMap)value;` — approved as an optimization along with using
  the **setter-only** field map constructors (persistence `Read`) for both kinds.
- **Private setters mean calculated values** the ORM must not touch.
- A lookup with child lookups needs an `ICustomLookupRepository<TLookup>`: fetch parents, fetch all
  children, join in memory — 2 queries. Child lookups therefore **do** map the parent key and use
  `IdentityMapParentGuid`.
- `ICustomLookupRepository` (non-generic) is a **DI marker only**.

### Repository project
9. Separate project, **.NET Standard 2.1**, references the app's Application (repository
   interfaces) and Domain projects. Folders mirror the Application project's repository
   folders/namespaces; each group folder has a `Maps` subfolder. **One public type per file.**
10. Repositories take `IOrmServiceProvider`, never `IOrmService` from DI.
11. Do **not** check affected-row counts; no exception means success.
12. Where DTOs carry `IsNew` / `IsDirty`, the **domain layer maintains them** and the repository
    clears both after a successful insert/update, for consistency. If `IsNew` exists it overrides
    the `Id == null` check.
13. Every repository that CRUDs an entity invalidates the lookup cache of each lookup over the
    tables it wrote, via `ICacheProvider.ClearLookupCache<TLookup, TEntity>()`, after success.

### Infrastructure
14. `IDatabaseConfiguration` + a JSON-bindable implementation; `IOrmServiceProvider` encapsulates
    ORM service construction. Entity maps, the SQL dictionary and the gauge schema are **not**
    separate services — each has one consumer, so they are `internal static` helpers inside
    `OrmServiceProvider` (first two) and `DatabaseMigrationService` (the third).
15. Everything is built in constructors — no `Lazy<T>` in singletons; failures belong at startup.
16. Three plugin extension points: entity maps, database structure (schema files), SQL queries
    (folders). `IPlugin` is declared by the **Application** project and injected as
    `IEnumerable<IPlugin>` with properties `Name`, `DbSchemaFilePath`, `SqlRepositoryFolder`,
    `DataMaps`. **Plugin discovery and loading are the host's job, not the repository project's.**
17. A plugin either supplies **no** SQL repositories or supplies them for **all** engines the
    application supports. Validation reads only each file's `SqlImplementation`; tokens, duplicates
    and merging are the framework's job and must not be re-checked.
18. `UseTransactionPerInstance` is **always false**, set explicitly, not configurable — unsafe in
    every arrangement.
19. `IUnitOfWork` is declared by the Application project with the **same signatures as the agent**
    (`ExecuteInTransactionAsync`, `FetchInTransactionAsync`); the repository project implements it.
20. Migration runs at startup; **the host guarantees a single migrator**.
21. Enums are stored in **TinyInt** columns. If a SQL-level `ENUM` column is ever used, map it with
    `FieldMapString` and convert in the lambdas.
22. The app is **self-administrating, no DBA**, so migration applying every repairable error —
    including DROP TABLE / DROP COLUMN — is accepted deliberately.

### Testing
23. A reflection test checks that every entity has a map and every property that should be mapped
    is, with manual `IgnoredTypes` / `IgnoredProperties` placeholders. Entity rule: public setters
    except `IsNew`/`IsDirty`. Query result and lookup rule: protected setters; private setters are
    calculated values.

## Framework facts established by execution

- `OrmServiceBase._maps` is a **static** cache keyed by entity type, populated on first use — all
  maps must be collected before the first ORM call.
- The INSERT statement is cached per type on first use **including its extra parameters**; one
  `ExecuteInsertAsync` on a child permanently caches an INSERT with no FK column.
- Mapping a child's parent id as a field puts the column in the INSERT twice (MySQL error 1110).
- Child map declaration order is execution order → `DeletedChildListMap` before `ChildListMap`.
- `ExecuteDeleteAsync` never cascades.
- `ChildListMap`'s value getter must not return null (no null guard, unlike the deleted variant);
  the deleted map clears the list it is given, so never pass a filtered copy; only persisted rows
  may go in it.
- Transaction state is a **static `AsyncLocal`** on the agent class → one shared agent and one
  shared `IOrmService` are safe, `GetCopy()` gives no isolation, and nesting joins the outer
  transaction.
- `IdentityMapQueryResult` makes `GetFieldsForSelect()` throw → query results need a query token;
  hand-written queries must alias every column to the **property** name (case-insensitive), and a
  lookup column is aliased to the lookup property (`AS Client`).
- Guid identity maps generate a key only when the getter returns null → **pre-assignment is
  supported and safe**; unsafe for assigned Int32, ignored for autoincrement, dangerous for strings.
- Schema repair order is dependency-safe (`OrderBy((int)ErrorType)`); use `InitDatabaseAsync`, not
  `CreateDatabaseAsync`; `GetDbSchemaErrors` throws inside a transaction.
- `Extensions.IsNullOrWhiteSpace` / `IsNull<T>` are `internal` — not usable from consuming code.

## Known framework bug (not fixed, worked around)

`IdentityMapParentString` built with the 6-argument (non-updatable) constructor throws
`NullReferenceException` on insert and update: the constructor nulls `UpdatedPrimaryKeyGetter` but
`GetPrimaryKeyParamForInsert` dereferences it unguarded. `IdentityMapParentInt32` guards correctly,
so this is an inconsistency. Workaround: always use the 8-argument constructor for string keys.
One-line fix if the framework is ever changed:
`var getter = PrimaryKeyUpdatable ? UpdatedPrimaryKeyGetter : PrimaryKeyGetter;`

## Open items, deliberately unresolved

- `FieldMapEnum` against a SQL `ENUM` column was never live-tested; the skill routes around it by
  mandating TinyInt.
- Lookup cache invalidation is in-process only; accepted, no distributed path.
- The `.NET` engine factories remain uncompiled (see above).

## Suggested next steps

- Live-test against MySQL: enum round-trip, `ExecuteUpdateAsync` return semantics, and a
  lookup-resolving fetch, to convert the remaining "believed" claims into verified ones.
- Consider generating the schema xml and a query token file for the library sample, so the skill
  carries an end-to-end example including SQL.
- Revisit the migration drop policy if the app ever gains plugin disable/enable at runtime.

## Artifacts from the session

- `dal-framework.skill` — the skill, importable.
- `library-sample.zip` — a library-lending project built from the skill alone, with
  `VERIFICATION.md` recording the executed checks.
- `dal-skill-findings.md` — the full working log, 22 addenda, including every correction the user
  made and the reasoning behind each decision above.
