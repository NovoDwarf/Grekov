namespace Grekov.Abstractions.Packaging.Settings;

public interface IPackageSettingsStore
{
	IReadOnlyDictionary<string, bool> LoadEnabledOverrides();
}
