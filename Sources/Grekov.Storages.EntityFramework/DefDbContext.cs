using Grekov.Abstractions;
using Grekov.Abstractions.Definitions;
using Grekov.Definitions.Registry;
using Grekov.Storages.EntityFramework.Conversions;
using Grekov.Storages.EntityFramework.Mapping;
using Microsoft.EntityFrameworkCore;

namespace Grekov.Storages.EntityFramework;

internal sealed class DefDbContext : DbContext
{
	private readonly Type[] _definitionTypes;

	public DefDbContext(DbContextOptions<DefDbContext> options, DefTypeRegistry types) : base(options)
	{
		_definitionTypes = types.Types
		                        .Distinct()
		                        .OrderBy(static type => type.AssemblyQualifiedName, StringComparer.Ordinal)
		                        .ToArray();

		SchemaKey = string.Join('|', _definitionTypes.Select(static type => type.AssemblyQualifiedName));
	}

	public string SchemaKey { get; }
	
    public DefFieldTable[] Fields(Type type) 
	    => DefFieldTable.For(type);

	protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
	{
		configurationBuilder.Properties<DefId>().HaveConversion<DefIdValueConverter>();
	}

	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		base.OnModelCreating(modelBuilder);

		DefModelConfiguration.Configure(modelBuilder, _definitionTypes);
       
		foreach (var type in _definitionTypes)
		foreach (var table in Fields(type)) 
			table.Configure(modelBuilder);
	}
}