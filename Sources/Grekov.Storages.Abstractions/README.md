# Grekov.Storages.Abstractions

Use `DefStorageBase` to implement a custom definition storage provider for Grekov.
It implements `IDefStorage` and provides typed lookup helpers based on `Find(Type, DefId)`.
The provider controls loading, insertion, package removal and unloading.

Targets .NET 10 and .NET 11.

```sh
dotnet add package Grekov.Storages.Abstractions --prerelease
```
