namespace Grekov.Abstractions.Definitions.Reading;

public sealed record DefPendingReference(Type ExpectedType, string Id, string ResourcePath, Action<object?> Apply);
