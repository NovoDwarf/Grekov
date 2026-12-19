using Grekov.Abstractions.Definitions.Storage;
using Grekov.Builders;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Grekov.Storages.EntityFramework.Extensions;

public static class GrekovStorageBuilderExtensions
{
	public static GrekovStorageBuilder EntityFramework(this GrekovStorageBuilder builder, Action<DbContextOptionsBuilder> configure)
	{
        return EntityFramework(builder, configure, false);
    }

    public static GrekovStorageBuilder EntityFramework(this GrekovStorageBuilder builder,
        Action<DbContextOptionsBuilder> configure, bool cacheCatalog)
    {
        builder.Use<EfDefStorage>();
        if (cacheCatalog)
            builder.Services.Replace(ServiceDescriptor.Singleton<IDefStorage>(provider =>
                new EfDefStorage(provider.GetRequiredService<IDbContextFactory<DefDbContext>>(), true)));
		
		builder.Services.AddDbContextFactory<DefDbContext>(options =>
		{
			configure(options);
			options.ReplaceService<IModelCacheKeyFactory, DefModelCacheKeyFactory>();
		});

		return builder;
	}
}
