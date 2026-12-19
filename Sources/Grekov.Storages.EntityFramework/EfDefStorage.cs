using System.Collections;
using Grekov.Storages.EntityFramework.Mapping;
using Microsoft.EntityFrameworkCore;
using System.Runtime.CompilerServices;
using Grekov.Abstractions.Definitions;
using Grekov.Storages.Abstractions;

namespace Grekov.Storages.EntityFramework;

internal sealed class EfDefStorage : DefStorageBase
{
    private readonly IDbContextFactory<DefDbContext> _contexts;
    private readonly ConditionalWeakTable<Def, object> _origins = new();

    private readonly bool _cacheCatalog;
    private readonly HashSet<DefId> _sessionIds = [];

    public EfDefStorage(IDbContextFactory<DefDbContext> contexts, bool cacheCatalog = false)
    {
        _contexts = contexts;
        _cacheCatalog = cacheCatalog;
    }
    
    private bool _sessionLoaded;
    private ILookup<Type, Def>? _catalog;
    
    public override async Task LoadAsync(IReadOnlyCollection<Type> definitionTypes, CancellationToken cancellationToken = default)
    {
        _sessionLoaded = true;
        await using var context = await _contexts.CreateDbContextAsync(cancellationToken);

        await context.Database.EnsureCreatedAsync(cancellationToken);
    }

    public override Task AddAsync(Def definition, CancellationToken cancellationToken = default) 
        => AddRangeAsync([definition], cancellationToken);

    public override async Task AddRangeAsync(List<Def> definitions, CancellationToken cancellationToken = default)
    {
        if (definitions.Count == 0)
            return;

        await using var context = await _contexts.CreateDbContextAsync(cancellationToken);
       
        if (_cacheCatalog && _sessionLoaded && _sessionIds.Count == 0)
        {
            // Recover an identical catalog left behind by an interrupted server process.
            var stored = await context.Set<Def>().ToArrayAsync(cancellationToken);
            if (stored.Length != 0)
            {
                Hydrate(context, stored);
                var byId = stored.ToDictionary(definition => definition.Id);
               
                if (stored.Length != definitions.Count)
                    throw new InvalidOperationException("The PostgreSQL catalog differs from the active packages. Use an empty database or migrate the catalog.");
              
                if (definitions.Exists(definition => !byId.TryGetValue(definition.Id, out var existing) || !SameDefinition(existing, definition)))
                    throw new InvalidOperationException("The PostgreSQL catalog differs from the active packages. Use an empty database or migrate the catalog.");

                _sessionIds.UnionWith(byId.Keys);
                PublishCatalog(stored);
                return;
            }
        }

        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        context.AddRange(definitions);
        await context.SaveChangesAsync(cancellationToken);

        foreach (var group in definitions.GroupBy(definition => definition.GetType()))
        foreach (var table in context.Fields(group.Key))
        foreach (var definition in group)
        {
            cancellationToken.ThrowIfCancellationRequested();
            table.Write(context, definition, definition.Id, definition.Id);
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
       
        _sessionIds.UnionWith(definitions.Select(definition => definition.Id));
        RefreshCatalog();
       
        foreach (var definition in definitions)
            Remember(definition);
    }

    public override async Task RemovePackageAsync(string packageId, CancellationToken cancellationToken = default)
    {
        await using var context = await _contexts.CreateDbContextAsync(cancellationToken);

        var definitions = await SessionDefinitions(context)
            .Where(definition => definition.PackageId == packageId)
            .ToListAsync(cancellationToken);

        await DeleteAsync(context, definitions, cancellationToken);
        RefreshCatalog();
        foreach (var entry in _origins)
        {
            if (string.Equals(entry.Key.PackageId, packageId, StringComparison.Ordinal))
                _origins.Remove(entry.Key);
        }
    }

    public override async Task UnloadAsync(CancellationToken cancellationToken = default)
    {
        await using var context = await _contexts.CreateDbContextAsync(cancellationToken);

        var definitions = await SessionDefinitions(context).ToListAsync(cancellationToken);

        await DeleteAsync(context, definitions, cancellationToken);
        _origins.Clear();
       
        Volatile.Write(ref _catalog, null);
        _sessionIds.Clear();
    }

    public override Def? Find(Type type, DefId id)
    {
        var catalog = Volatile.Read(ref _catalog);
      
        return catalog is not null 
            ? catalog[type].FirstOrDefault(definition => definition.Id == id) 
            : WithContext(context => context.Model.FindEntityType(type) is null ? null : (Def?)context.Find(type, id));
    }

    public override T? Find<T>(DefId id) where T : class 
        => Read<T, T?>(query => query.SingleOrDefault(definition => definition.Id == id));

    public override IEnumerable<Def> All(Type type)
    {
        var catalog = Volatile.Read(ref _catalog);
       
        if (catalog is not null)
            return catalog[type];

        return WithContext<Def[]>(context => context.Model.FindEntityType(type) is null ? [] :
            context.Set<Def>().AsEnumerable().Where(type.IsInstanceOfType).ToArray());
    }

    public override IEnumerable<T> All<T>()
        => Read<T, T[]>(q => q.ToArray());

    public override IEnumerable<T> GetByPackage<T>(string packageId)
        => Read<T, T[]>(q => q.Where(def => def.PackageId == packageId).ToArray());

    public override T? GetByResourcePath<T>(string resourcePath) where T : class 
        => Read<T, T?>(q => q.SingleOrDefault(def => def.ResourcePath == resourcePath));

    public override T? GetByResourcePath<T>(string packageId, string resourcePath) where T : class 
        => Read<T, T?>(q => q.SingleOrDefault(def => def.PackageId == packageId && def.ResourcePath == resourcePath));

    public override bool Contains<T>(DefId id) 
        => Read<T, bool>(q => q.Any(def => def.Id == id));

    public override T? FirstOrDefault<T>() where T : class 
        => Read<T, T?>(q => q.FirstOrDefault());

    private IQueryable<Def> SessionDefinitions(DefDbContext context)
    {
        if (!_sessionLoaded)
            return context.Set<Def>();

        var ids = _sessionIds.ToArray();
        return context.Set<Def>().Where(definition => ids.Contains(definition.Id));
    }

    private static bool SameDefinition(Def stored, Def incoming)
        => stored.PackageId == incoming.PackageId && stored.ResourcePath == incoming.ResourcePath && SameValue(stored, incoming);

    private static bool SameValue(object? first, object? second)
    {
        if (Equals(first, second))
            return true;
       
        if (first is null || second is null || first.GetType() != second.GetType())
            return false;
        
        if (first is IDictionary firstDictionary && second is IDictionary secondDictionary)
            return firstDictionary.Count == secondDictionary.Count && firstDictionary.Keys.Cast<object>().All(key => secondDictionary.Contains(key) && SameValue(firstDictionary[key], secondDictionary[key]));
       
        if (first is IList firstList && second is IList secondList)
            return firstList.Count == secondList.Count && Enumerable.Range(0, firstList.Count).All(index => SameValue(firstList[index], secondList[index]));
      
        var type = first.GetType();
       
        if (DefPropertyMapping.IsScalar(type) || DefPropertyMapping.IsDefReference(type))
            return false;

        return DefEntityConfiguration.Fields(type).All(field => SameValue(field.GetValue(first), field.GetValue(second)));
    }

    private TResult Read<T, TResult>(Func<IQueryable<T>, TResult> read) where T : Def
    {
        var catalog = Volatile.Read(ref _catalog);
        
        return catalog is null
            ? WithContext(context => read(Query<T>(context)))
            : read(catalog[typeof(T)].Cast<T>().AsQueryable());
    }

    private void RefreshCatalog()
    {
        if (!_cacheCatalog)
            return;

        PublishCatalog(WithContext(context => context.Set<Def>().ToArray()));
    }

    private void PublishCatalog(IEnumerable<Def> definitions)
    {
        var catalog = definitions.SelectMany(definition =>
        {
            var entries = new List<(Type Type, Def Definition)>();
           
            for (var type = definition.GetType(); type is not null && typeof(Def).IsAssignableFrom(type); type = type.BaseType)
                entries.Add((type, definition));
           
            return entries;
            
        }).ToLookup(entry => entry.Type, entry => entry.Definition);
       
        Volatile.Write(ref _catalog, catalog);
    }

    private static IQueryable<T> Query<T>(DefDbContext context) where T : Def
    {
        return context.Model.FindEntityType(typeof(T)) is null ? Array.Empty<T>().AsQueryable() : context.Set<T>();
    }

    public override bool TryGetOrigin(Def definition, out string packageId, out string resourcePath)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (_origins.TryGetValue(definition, out _))
        {
            packageId = definition.PackageId;
            resourcePath = definition.ResourcePath;
            return true;
        }

        packageId = string.Empty;
        resourcePath = string.Empty;
        return false;
    }

    private TResult WithContext<TResult>(Func<DefDbContext, TResult> action)
    {
        using var context = _contexts.CreateDbContext();

        var result = action(context);
        switch (result)
       
        {
            case Def definition: Hydrate(context, [definition]); break;
            case IEnumerable<Def> definitions: Hydrate(context, definitions); break;
        }
        
        return result;
    }

    private void Remember(Def definition) 
        => _origins.GetValue(definition, static _ => new object());

    private void Hydrate(DefDbContext context, IEnumerable<Def> definitions)
    {
        foreach (var group in definitions.GroupBy(definition => definition.GetType()))
        {
            var owners = group.ToDictionary(definition => (object)definition.Id, definition => (object)definition);
            foreach (var table in context.Fields(group.Key))
                table.Read(context, owners);
            foreach (var definition in group)
                Remember(definition);
        }
    }

    private static async Task DeleteAsync(DefDbContext context, List<Def> definitions, CancellationToken token)
    {
        if (definitions.Count == 0)
            return;

        await using var transaction = await context.Database.BeginTransactionAsync(token);
       
        foreach (var group in definitions.GroupBy(definition => definition.GetType()))
        {
            var ids = group.Select(definition => definition.Id).ToArray();
            
            foreach (var table in context.Fields(group.Key))
                await table.DeleteOutgoingReferencesAsync(context, ids, token);
        }

        context.RemoveRange(definitions);
        await context.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
    }
}
