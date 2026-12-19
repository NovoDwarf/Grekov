# Grekov.Storages.EntityFramework

Entity Framework Core definition storage for Grekov.

Targets .NET 10 and .NET 11.

```sh
dotnet add package Grekov.Storages.EntityFramework --prerelease
```

Scalar definition fields use typed columns. Nested objects, ordered lists of objects or scalar values, and string-keyed dictionaries use related tables. A `DefRef<T>` field or collection element uses a nullable foreign key to `definitions`. The storage validates the declared reference type on insertion. Definitions and their related rows are inserted in one transaction, including when references form a cycle.

Use a dedicated database for the active Grekov catalog. `LoadAsync` creates the initial schema with EF Core. Later model changes require an application-owned migration. Unloading the catalog removes the active session’s rows and leaves the schema in place. The optional cached catalog reads back a snapshot after import. On restart it reuses an identical catalog left by an interrupted process and rejects conflicting contents.

Grekov is under development. See the [repository](https://github.com/NovoDwarf/Grekov) for examples and current limitations.
