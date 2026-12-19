using Grekov.Abstractions.Packaging;

namespace Grekov.Abstractions.Definitions.Reading;

public interface IDefFormatReader
{
	public IReadOnlySet<string> Extensions { get; }

	public PackageManifest ReadManifest(string manifestPath);

	public PackageManifest ReadManifest(Stream stream);

	public IReadOnlyList<DefRaw> ReadDefinitions(DefReadContext context);

	public IReadOnlyList<DefRaw> ReadDefinitions(Stream stream, DefReadContext context);
}
