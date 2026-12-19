namespace Grekov.Abstractions.Definitions.Reading;

public interface IDefReaderRegistry
{
	public IReadOnlyCollection<string> Extensions { get; }

	public bool TryResolve(string path, out IDefFormatReader? reader);
}