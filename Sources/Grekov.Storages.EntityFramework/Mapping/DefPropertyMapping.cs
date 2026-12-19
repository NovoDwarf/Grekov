using System.Reflection;
using Grekov.Abstractions;
using Grekov.Abstractions.Definitions;
using Grekov.Storages.EntityFramework.Conversions;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Grekov.Storages.EntityFramework.Mapping;

internal static class DefPropertyMapping
{
	private static readonly HashSet<Type> ScalarTypes =
	[
		typeof(bool),
		typeof(byte),
		typeof(sbyte),
		typeof(short),
		typeof(ushort),
		typeof(int),
		typeof(uint),
		typeof(long),
		typeof(ulong),
		typeof(float),
		typeof(double),
		typeof(decimal),
		typeof(char),
		typeof(string),
		typeof(DateTime),
		typeof(DateTimeOffset),
		typeof(DateOnly),
		typeof(TimeOnly),
		typeof(TimeSpan),
		typeof(Guid),
		typeof(DefId),
		typeof(byte[])
	];

	public static void Configure(EntityTypeBuilder entity, PropertyInfo property) 
		=> Configure(property, entity.Property);

	public static void Configure(OwnedNavigationBuilder entity, PropertyInfo property)
		=> Configure(property, entity.Property);

	private static void Configure(PropertyInfo property, Func<Type, string, PropertyBuilder> addProperty)
	{
		var propertyType = property.PropertyType;
		var underlyingType = Nullable.GetUnderlyingType(propertyType) ?? propertyType;

		if (IsDefReference(underlyingType))
		{
			ConfigureReference(addProperty, property, underlyingType);
			return;
		}

		if (!IsScalar(propertyType))
			throw new NotSupportedException($"Definition field [{property.DeclaringType?.FullName}.{property.Name}] has unsupported database type [{propertyType.FullName}].");

		addProperty(propertyType, property.Name);
	}

	private static void ConfigureReference(Func<Type, string, PropertyBuilder> addProperty, PropertyInfo property, Type referenceType)
	{
		var definitionType = referenceType.GetGenericArguments()[0];
		var converterType = typeof(DefRefValueConverter<>).MakeGenericType(definitionType);
		
		addProperty(property.PropertyType, property.Name).HasConversion(converterType);
	}

	internal static bool IsScalar(Type type)
	{
		var underlyingType = Nullable.GetUnderlyingType(type) ?? type;
		return underlyingType.IsEnum || ScalarTypes.Contains(underlyingType);
	}

	internal static bool IsDefReference(Type type) 
		=> type.IsGenericType && type.GetGenericTypeDefinition() == typeof(DefRef<>);
}
