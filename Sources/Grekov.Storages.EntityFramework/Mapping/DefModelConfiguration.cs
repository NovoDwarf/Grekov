using Grekov.Abstractions;
using Grekov.Abstractions.Definitions;
using Microsoft.EntityFrameworkCore;

namespace Grekov.Storages.EntityFramework.Mapping;

internal static class DefModelConfiguration
{
	public static void Configure(ModelBuilder modelBuilder, IReadOnlyCollection<Type> definitionTypes)
	{
        ConfigureRoot(modelBuilder);
       
        foreach (var type in definitionTypes)
            ValidateType(type);

        var hierarchy = definitionTypes.SelectMany(type =>
        {
            var types = new List<Type>();
           
            for (var current = type; current != typeof(Def); current = current.BaseType!)
                types.Add(current);
           
            return types;
            
        }).Distinct().OrderBy(type => type.FullName, StringComparer.Ordinal).ToArray();
       
        foreach (var type in hierarchy)
            modelBuilder.Entity(type);
       
        foreach (var type in hierarchy)
            DefEntityConfiguration.Configure(modelBuilder.Entity(type), type);

	}

	private static void ConfigureRoot(ModelBuilder modelBuilder)
	{
		var entity = modelBuilder.Entity<Def>();

		entity.UseTptMappingStrategy();
       
		entity.ToTable("definitions");
		
		entity.HasKey(static definition => definition.Id);

		entity.Property(static definition => definition.Id)
		      .ValueGeneratedNever();

		entity.Property(static definition => definition.PackageId)
		      .IsRequired();

		entity.Property(static definition => definition.ResourcePath)
		      .IsRequired();

		entity.Property(static definition => definition.Name)
		      .IsRequired();

		entity.Ignore(static definition => definition.Info);
		entity.Ignore(static definition => definition.Description);
		entity.Ignore(static definition => definition.Icon);
	}

	private static void ValidateType(Type type)
	{
		if (!typeof(Def).IsAssignableFrom(type))
			throw new InvalidOperationException($"Type [{type.FullName}] is not a definition.");

		if (type.ContainsGenericParameters)
			throw new InvalidOperationException($"Definition type [{type.FullName}] contains unbound generic parameters.");
	}
}