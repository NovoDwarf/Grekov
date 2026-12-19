using Grekov.Builders;

namespace Grekov.Readers.Json.Extensions;

public static class GrekovReaderBuilderExtensions
{
	public static GrekovReaderBuilder Json(this GrekovReaderBuilder builder)
	{
		return builder.Add<DefJsonReader>();
	}
}