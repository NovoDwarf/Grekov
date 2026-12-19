using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Grekov.Storages.EntityFramework;

internal sealed class DefModelCacheKeyFactory : IModelCacheKeyFactory
{
	public object Create(DbContext context, bool designTime)
	{
		return context is DefDbContext defContext
			? (context.GetType(), defContext.SchemaKey, designTime)
			: (context.GetType(), designTime);
	}
}