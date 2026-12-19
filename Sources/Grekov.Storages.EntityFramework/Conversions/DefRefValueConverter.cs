using Grekov.Abstractions;
using Grekov.Abstractions.Definitions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Grekov.Storages.EntityFramework.Conversions;

internal sealed class DefRefValueConverter<T> : ValueConverter<DefRef<T>, string> where T : Def
{
	public DefRefValueConverter() : base(
		static reference => reference.Id.ToString(),
		static value => string.IsNullOrEmpty(value) ? default : new DefRef<T>(DefId.Parse(value))) { }
}
