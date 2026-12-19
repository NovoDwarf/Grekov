using Grekov.Abstractions;
using Grekov.Abstractions.Definitions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Grekov.Storages.EntityFramework.Conversions;

internal sealed class DefIdValueConverter : ValueConverter<DefId, string>
{
	public DefIdValueConverter() : base(static id => id.ToString(), static value => string.IsNullOrEmpty(value) ? default : DefId.Parse(value)) { }
}