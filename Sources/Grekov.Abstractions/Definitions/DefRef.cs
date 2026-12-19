namespace Grekov.Abstractions.Definitions;

public readonly record struct DefRef<T>(DefId Id) where T : Def;