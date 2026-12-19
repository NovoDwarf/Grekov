# Grekov

Grekov is a .NET library for loading content packages with definitions and optional C# assemblies. It can be used as a foundation for a modding system.

> Grekov is under development. APIs may change and it is not production-ready.

Packages can come from directories or GPAK archives. Definitions can be read from XML, JSON, YAML or TOML; Grekov resolves dependencies and exposes loaded definitions through `IDefCatalog`.

## Packages

| Package | Purpose |
| --- | --- |
| `Grekov` | Package lifecycle, assembly and definition loading |
| `Grekov.Abstractions` | Shared types and contracts |
| `Grekov.Binary` | GPAK archive reader and writer |
| `Grekov.Providers.FileSystem`, `Grekov.Providers.Binary` | Package discovery |
| `Grekov.Readers.Abstractions` | Shared reader infrastructure |
| `Grekov.Readers.Xml`, `Json`, `Yaml`, `Toml` | Definition formats |
| `Grekov.Storages.InMemory`, `Database` | Definition storage |

Install the packages needed by your application with `dotnet add package <package-name> --prerelease`. See [Grekov.Example](Examples/Grekov.Example) for service registration and package loading, and [Grekov.Binary.Example](Examples/Grekov.Binary.Example) for GPAK archives.

## Current limitations

- The libraries target .NET 10 and .NET 11 and require an SDK supporting both targets to build the solution.
- Some dependencies are prerelease versions. Localization is incomplete.
- Database storage currently supports scalar definition fields. Use a dedicated database; the application is responsible for migrations. Unloading removes package data from storage.
- Package assemblies execute code in the host process. Load only trusted packages.

## Build and test

```sh
dotnet restore Grekov.slnx
dotnet build Grekov.slnx -c Release --no-restore
dotnet test Grekov.slnx -c Release --no-build
```

Local Debug package publication is opt-in: `-p:PublishLocalPackages=true -p:LocalNugetRepository=<directory>`.

## License

[MIT](LICENSE)
