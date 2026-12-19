using System.Reflection;
using Grekov.Abstractions;
using Grekov.Abstractions.Definitions.Attributes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Grekov.Storages.EntityFramework.Mapping;

internal static class DefEntityConfiguration
{
    internal static IEnumerable<PropertyInfo> Fields(Type type) => type
        .GetProperties(BindingFlags.Instance | BindingFlags.Public)
        .Where(property => property.GetIndexParameters().Length == 0 && Attribute.IsDefined(property, typeof(DefFieldAttribute), inherit: true));

    public static void Configure(EntityTypeBuilder entity, Type type)
    {
        entity.ToTable(DefTableNaming.GetName(type));
       
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            if (Fields(type).Contains(property) && DefPropertyMapping.IsScalar(property.PropertyType))
                DefPropertyMapping.Configure(entity, property);
            else
                entity.Ignore(property.Name);
        }
    }
}
