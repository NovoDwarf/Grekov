using System.Collections;
using System.Reflection;
using Grekov.Abstractions;
using Grekov.Abstractions.Definitions;
using Microsoft.EntityFrameworkCore;

namespace Grekov.Storages.EntityFramework.Mapping;

internal sealed class DefFieldTable
{
    private readonly PropertyInfo _property;
    private readonly Type _valueType;
    private readonly Type _ownerKey;
    private readonly bool _list;
    private readonly bool _dictionary;
    private readonly Type? _referenceType;
    private readonly bool _scalar;
    private readonly DefFieldTable[] _children;

    private DefFieldTable(Type definition, PropertyInfo property, string path, string owner, Type ownerKey, HashSet<Type> parents)
    {
        _property = property;
        _ownerKey = ownerKey;
      
        Name = DefTableNaming.GetName(definition, path);
        Owner = owner;
        
        var type = property.PropertyType;
        var generic = type.IsGenericType ? type.GetGenericTypeDefinition() : null;
       
        _list = generic == typeof(List<>);
        _dictionary = generic == typeof(Dictionary<,>) && type.GetGenericArguments()[0] == typeof(string);
        _valueType = _list || _dictionary ? type.GetGenericArguments()[_dictionary ? 1 : 0] : type;
        
        var value = Nullable.GetUnderlyingType(_valueType) ?? _valueType;
        if (DefPropertyMapping.IsDefReference(value))
            _referenceType = value.GetGenericArguments()[0];
        
        _scalar = DefPropertyMapping.IsScalar(value) || _referenceType is not null;
       
        if (!_scalar && (!value.IsClass || value.IsAbstract || value.GetConstructor(Type.EmptyTypes) is null || typeof(IEnumerable).IsAssignableFrom(value) || typeof(Def).IsAssignableFrom(value) || !parents.Add(value)))
            throw new NotSupportedException($"Unsupported definition field [{definition.FullName}.{path}] ({value}).");

        _children = _scalar ? [] : DefEntityConfiguration.Fields(value)
            .Where(field => !DefPropertyMapping.IsScalar(field.PropertyType))
            .Select(field => new DefFieldTable(definition, field, $"{path}.{field.Name}", Name, typeof(Guid), new(parents)))
            .ToArray();
    }

    private string Name { get; }
    private string Owner { get; }

    public static DefFieldTable[] For(Type type) => DefEntityConfiguration.Fields(type)
        .Where(field => !DefPropertyMapping.IsScalar(field.PropertyType))
        .Select(field => new DefFieldTable(type, field, field.Name, typeof(Def).FullName!, typeof(DefId), []))
        .ToArray();

    public void Configure(ModelBuilder model)
    {
        var table = model.SharedTypeEntity<Dictionary<string, object>>(Name).ToTable(Name);
      
        table.IndexerProperty<Guid>("RowId")
             .ValueGeneratedNever();
       
        table.HasKey("RowId");
       
        table.IndexerProperty(_ownerKey, "OwnerId")
             .IsRequired();
      
        table.IndexerProperty<DefId>("DefinitionId")
             .IsRequired();
       
        table.HasIndex("DefinitionId");
      
        table.IndexerProperty<int>("Position");
        table.IndexerProperty<bool>("HasValue");
       
        table.HasIndex("OwnerId", "Position")
             .IsUnique();
       
        if (_dictionary)
            table.IndexerProperty<string>("Key");
       
        table.HasOne(Owner, navigationName: null)
             .WithMany()
             .HasForeignKey("OwnerId")
             .OnDelete(DeleteBehavior.Cascade);
       
        if (_referenceType is not null)
        {
            table.IndexerProperty<DefId?>("TargetId");
            table.HasOne(typeof(Def))
                 .WithMany()
                 .HasForeignKey("TargetId")
                 .OnDelete(DeleteBehavior.NoAction);
        }
        else if (_scalar)
        {
            table.IndexerProperty(NullableColumn(_valueType), "Value");
        }
        else
        {
            foreach (var field in DefEntityConfiguration.Fields(_valueType).Where(p => DefPropertyMapping.IsScalar(p.PropertyType)))
                table.IndexerProperty(NullableColumn(field.PropertyType), Column(field));
        }

        foreach (var child in _children)
            child.Configure(model);
    }

    public void Write(DefDbContext context, object source, object owner, DefId definition)
    {
        var value = _property.GetValue(source);
        switch (value)
        {
            case null: return;
            case IList items when _list:
            {
                if (items.Count == 0)
                    AddRow(item: null, -1, key: null);
                for (var index = 0; index < items.Count; index++)
                    AddRow(items[index], index, key: null);
                break;
            }
            case IDictionary entries when _dictionary:
            {
                if (entries.Count == 0)
                    AddRow(item: null, -1, key: null);
                var position = 0;
                foreach (DictionaryEntry entry in entries)
                    AddRow(entry.Value, position++, (string)entry.Key);
                break;
            }
            default:
                AddRow(value, 0, key: null);
                break;
        }

        return;

        void AddRow(object? item, int position, string? key)
        {
            var id = Guid.NewGuid();
            var row = new Dictionary<string, object>
            {
                ["RowId"] = id, ["OwnerId"] = owner, ["DefinitionId"] = definition,
                ["Position"] = position, ["HasValue"] = item is not null
            };
            
            if (_dictionary)
                row["Key"] = key!;
            if (_referenceType is not null)
            {
                var target = item is null ? default : (DefId)item.GetType().GetProperty(nameof(DefRef<Def>.Id))!.GetValue(item)!;
                if (!target.IsEmpty)
                {
                    if (context.Find(_referenceType, target) is null)
                        throw new InvalidOperationException($"Definition [{definition}] references missing [{_referenceType.Name}] [{target}].");
                    row["TargetId"] = target;
                }
            }
            else if (_scalar)
            {
                row["Value"] = item!;
            }
            else if (item is not null)
            {
                foreach (var field in DefEntityConfiguration.Fields(_valueType).Where(p => DefPropertyMapping.IsScalar(p.PropertyType)))
                    row[Column(field)] = field.GetValue(item)!;
                
                foreach (var child in _children)
                    child.Write(context, item, id, definition);
            }

            context.Set<Dictionary<string, object>>(Name).Add(row);
        }
    }

    public void Read(DefDbContext context, IReadOnlyDictionary<object, object> owners)
    {
        if (owners.Count == 0)
            return;

        var rows = context.Set<Dictionary<string, object>>(Name).AsNoTracking();
        var selected = _ownerKey == typeof(DefId)
            ? Select<DefId>(rows, owners.Keys)
            : Select<Guid>(rows, owners.Keys);
       
        var grouped = selected.ToLookup(row => row["OwnerId"]);
        var nested = new Dictionary<object, object>();
       
        foreach (var (id, owner) in owners)
        {
            var entries = grouped[id].OrderBy(row => (int)row["Position"]).ToArray();
           
            if (entries.Length == 0)
            {
                if (!_property.PropertyType.IsValueType || Nullable.GetUnderlyingType(_property.PropertyType) is not null)
                    _property.SetValue(owner, value: null);
                continue;
            }

            if (_list)
            {
                var list = (IList)Activator.CreateInstance(_property.PropertyType)!;
               
                foreach (var row in entries.Where(row => (int)row["Position"] >= 0))
                    list.Add(ReadValue(row));
               
                _property.SetValue(owner, list);
            }
            else if (_dictionary)
            {
                var dictionary = (IDictionary)Activator.CreateInstance(_property.PropertyType)!;
               
                foreach (var row in entries.Where(row => (int)row["Position"] >= 0))
                    dictionary.Add(row["Key"], ReadValue(row));
               
                _property.SetValue(owner, dictionary);
            }
            else
            {
                _property.SetValue(owner, ReadValue(entries.Single()));
            }
        }

        foreach (var child in _children)
            child.Read(context, nested);
       
        return;

        object? ReadValue(Dictionary<string, object> row)
        {
            if (!(bool)row["HasValue"])
                return null;
            
            if (_referenceType is not null)
            {
                var type = Nullable.GetUnderlyingType(_valueType) ?? _valueType;
                var target = row.TryGetValue("TargetId", out var id) && id is DefId reference ? reference : default;
               
                return Activator.CreateInstance(type, target);
            }
            
            if (_scalar)
                return row.GetValueOrDefault("Value");

            var item = Activator.CreateInstance(_valueType)!;
           
            foreach (var field in DefEntityConfiguration.Fields(_valueType).Where(p => DefPropertyMapping.IsScalar(p.PropertyType)))
                field.SetValue(item, row.GetValueOrDefault(Column(field)));
           
            nested.Add(row["RowId"], item);
            return item;
        }
    }

    public async Task DeleteOutgoingReferencesAsync(DefDbContext context, DefId[] definitions, CancellationToken token)
    {
        foreach (var child in _children)
            await child.DeleteOutgoingReferencesAsync(context, definitions, token);
       
        if (_referenceType is not null)
            await context.Set<Dictionary<string, object>>(Name).Where(row => definitions.Contains(EF.Property<DefId>(row, "DefinitionId"))).ExecuteDeleteAsync(token);
    }

    private static Dictionary<string, object>[] Select<T>(IQueryable<Dictionary<string, object>> rows, IEnumerable<object> owners)
    {
        var ids = owners.Cast<T>().ToArray();
        return rows.Where(row => ids.Contains(EF.Property<T>(row, "OwnerId"))).ToArray();
    }

    private static Type NullableColumn(Type type) 
        => type.IsValueType && Nullable.GetUnderlyingType(type) is null 
            ? typeof(Nullable<>).MakeGenericType(type) 
            : type;

    private static string Column(PropertyInfo property) => "Field_" + property.Name;
}
