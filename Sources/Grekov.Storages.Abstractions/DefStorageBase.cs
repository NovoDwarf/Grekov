using Grekov.Abstractions.Definitions;
using Grekov.Abstractions.Definitions.Storage;

namespace Grekov.Storages.Abstractions;

public abstract class DefStorageBase : IDefStorage
{
	public abstract Task LoadAsync(IReadOnlyCollection<Type> definitionTypes, CancellationToken cancellationToken = default);

	public abstract Task AddAsync(Def definition, CancellationToken cancellationToken = default);

	public abstract Task AddRangeAsync(List<Def> definitions, CancellationToken cancellationToken = default);

	public abstract Task RemovePackageAsync(string packageId, CancellationToken cancellationToken = default);

	public abstract Task UnloadAsync(CancellationToken cancellationToken = default);

	public abstract Def? Find(Type type, DefId id);
	
	public bool TryGet<T>(DefId id, out T? definition) where T : Def
	{
		definition = Find<T>(id);
		return definition is not null;
	}

	public bool TryGet(Type type, DefId id, out Def? definition)
	{
		definition = Find(type, id);
		return definition is not null;
	}

	public abstract IEnumerable<Def> All(Type type);

	public virtual Def Get(Type type, DefId id) 
		=> Find(type, id) ?? throw new KeyNotFoundException($"Definition [{id}] was not found.");

	public virtual T Get<T>(DefId id) where T : Def
		=> (T)Get(typeof(T), id);

	public virtual T Get<T>(string id) where T : Def
		=> Get<T>(DefId.Parse(id));

	public virtual T? Find<T>(DefId id) where T : Def 
		=> (T?)Find(typeof(T), id);

	public virtual T? Find<T>(string id) where T : Def 
		=> Find<T>(DefId.Parse(id));

	public virtual IEnumerable<T> All<T>() where T : Def
		=> All(typeof(T)).Cast<T>();

	public virtual bool Contains(Type type, DefId id) 
		=> Find(type, id) is not null;

	public virtual bool Contains<T>(DefId id) where T : Def 
		=> Contains(typeof(T), id);

	public virtual IEnumerable<Def> GetByPackage(string packageId) 
		=> All<Def>().Where(def => string.Equals(def.PackageId, packageId, StringComparison.Ordinal));

	public virtual T? GetByResourcePath<T>(string resourcePath) where T : Def
		=> All<T>().SingleOrDefault(definition => string.Equals(definition.ResourcePath, resourcePath, StringComparison.OrdinalIgnoreCase));

	public virtual T? GetByResourcePath<T>(string packageId, string resourcePath) where T : Def 
		=> GetByPackage<T>(packageId).SingleOrDefault(definition => string.Equals(definition.ResourcePath, resourcePath, StringComparison.OrdinalIgnoreCase));

	public virtual T? FirstOrDefault<T>() where T : Def 
		=> All<T>().FirstOrDefault();

	public virtual bool TryGetOrigin(Def definition, out string packageId, out string resourcePath)
	{
		ArgumentNullException.ThrowIfNull(definition);
		
		if (All(definition.GetType()).Any(candidate => ReferenceEquals(candidate, definition)))
		{
			packageId = definition.PackageId;
			resourcePath = definition.ResourcePath;
			return true;
		}

		packageId = string.Empty;
		resourcePath = string.Empty;
		return false;
	}

	public virtual IEnumerable<T> GetByPackage<T>(string packageId) where T : Def 
		=> All<T>().Where(def => string.Equals(def.PackageId, packageId, StringComparison.Ordinal));
}
