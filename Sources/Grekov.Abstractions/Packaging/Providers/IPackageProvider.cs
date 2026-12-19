namespace Grekov.Abstractions.Packaging.Providers;

public interface IPackageProvider
{
	public ValueTask<IReadOnlyList<PackageInstance>> DiscoverAsync(CancellationToken cancellationToken = default);
}