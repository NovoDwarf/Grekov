using System.Security.Cryptography;
using System.Text;

namespace Grekov.Storages.EntityFramework.Mapping;

internal static class DefTableNaming
{
	private const string Prefix = "def_";
	private const int MaxNameLength = 63;
	private const int HashLength = 12;

	public static string GetName(Type type, string? path = null)
	{
		var source = type.FullName ?? type.Name;
		var identity = $"{type.Assembly.GetName().Name}:{source}";
		
		if (path is not null)
			identity += $":{path}";
		
		var normalized = Normalize(path is null ? source : $"{source}_{path}");
		var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)))[..HashLength].ToLowerInvariant();

		var maxLength = MaxNameLength - Prefix.Length - HashLength - 1;
		var name = normalized[..Math.Min(normalized.Length, maxLength)];

		return $"{Prefix}{name}_{hash}";
	}

	private static string Normalize(string value)
	{
		var normalized = new string(value.Select(static character => char.IsAsciiLetterOrDigit(character) ? char.ToLowerInvariant(character) : '_').ToArray())
			.Trim('_');

		return normalized.Length == 0
			? "definition"
			: normalized;
	}
}
