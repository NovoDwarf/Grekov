using Grekov.Abstractions.Packaging;

namespace Grekov.Abstractions.Assemblies;

public interface IPackageContextFactory
{
	public IPackageContext Create(PackageInstance package);
}
