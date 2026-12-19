using Grekov.Abstractions;
using Grekov.Abstractions.Definitions;
using Grekov.Tests.Shared.Definitions;
using Grekov.Tests.Shared.Storages;
using Grekov.Storages.EntityFramework.Mapping;

namespace Grekov.Tests;

[Trait("Category", "Integration")]
public sealed class DatabaseStorageTests : DatabaseTestBase
{
    [Fact]
    public async Task CachedStartupReusesIdenticalDefinitionsAndKeepsConflictingRows()
    {
        var source = DefinitionTestData.Create<DatabaseSampleDef>(DefId.Parse("restart"));
        source.Numbers = [9, 2];
        await Storage.AddAsync(source);

        var conflicting = OpenCachedStorage();
        await conflicting.LoadAsync(DefinitionTypes);
        var changed = DefinitionTestData.Create<DatabaseSampleDef>(source.Id);
        changed.Numbers = [2, 9];
       
        await Assert.ThrowsAsync<InvalidOperationException>(() => conflicting.AddRangeAsync([changed]));
        await conflicting.RemovePackageAsync(source.PackageId);
        await conflicting.UnloadAsync();
        Assert.Equal(source.Numbers, Storage.Get<DatabaseSampleDef>(source.Id).Numbers);

        var restored = OpenCachedStorage();
        await restored.LoadAsync(DefinitionTypes);
        await restored.AddRangeAsync([source]);
        Assert.Equal(source.Numbers, restored.Get<DatabaseSampleDef>(source.Id).Numbers);
    }

    [Fact]
    public async Task ValueAndReferenceListsRoundTripWithForeignKeys()
    {
        var first = DefinitionTestData.Create<DatabaseSampleDef>(DefId.Parse("first"));
        var second = DefinitionTestData.Create<DatabaseSampleDef>(DefId.Parse("second"));
        first.Numbers = [9, 2, 9];
        first.References = [new((DefId)second.Id), default, new((DefId)first.Id)];
        second.References = [new((DefId)first.Id)];

        await Storage.AddRangeAsync([first, second]);
        var read = Storage.Get<DatabaseSampleDef>(first.Id);
        var links = DefTableNaming.GetName(typeof(DatabaseSampleDef), nameof(DatabaseSampleDef.References));

        Assert.Equal(first.Numbers, read.Numbers);
        Assert.Equal(first.References, read.References);
        Assert.Equal(2, await ReadScalarAsync($"SELECT count(*) AS Value FROM pragma_foreign_key_list('{links}')"));
        await Assert.ThrowsAsync<Microsoft.Data.Sqlite.SqliteException>(() =>
            ExecuteSqlAsync($"UPDATE \"{links}\" SET \"TargetId\" = 'missing'"));
        await Storage.RemovePackageAsync(first.PackageId);
        Assert.Empty(Storage.All<DatabaseSampleDef>());
    }

    [Fact]
    public async Task NestedCollectionRestoresStoredOrder()
    {
        var source = DefinitionTestData.Create<DatabaseSampleDef>(DefId.Parse("parts"));
        source.Parts.Add(new DatabaseSampleDef.SampleSettings { Value = 17 });
        source.Parts.Add(new DatabaseSampleDef.SampleSettings { Value = 42 });
        await Storage.AddAsync(source);
        var table = DefTableNaming.GetName(typeof(DatabaseSampleDef), "Parts");
        var foreignKeys = await ReadScalarAsync($"SELECT count(*) AS Value FROM pragma_foreign_key_list('{table}')");
        await ExecuteSqlAsync($"UPDATE \"{table}\" SET \"Position\" = \"Position\" + 2");
        await ExecuteSqlAsync($"UPDATE \"{table}\" SET \"Position\" = 3 - \"Position\"");

        var result = Storage.Get<DatabaseSampleDef>(source.Id);

        Assert.True(foreignKeys > 0);
        Assert.Equal(new[] { 42, 17 }, result.Parts.Select(part => part.Value));
    }

    [Fact]
    public async Task NestedObjectRoundTrips()
    {
        var source = DefinitionTestData.Create<DatabaseSampleDef>(DefId.Parse("nested"));
        source.Settings = new DatabaseSampleDef.SampleSettings { Value = 42 };

        await Storage.AddAsync(source);
        var result = Storage.Get<DatabaseSampleDef>(source.Id);

        Assert.NotNull(result.Settings);
        Assert.Equal(42, result.Settings!.Value);
    }

    [Fact]
    public async Task OriginTracksStoredInstancesAndIsRemovedWithPackage()
    {
        var id = DefId.Parse("origin-test");
        var original = DefinitionTestData.Create<DatabaseSampleDef>(id);
        var unrelated = DefinitionTestData.Create<DatabaseSampleDef>(id);
        await Storage.AddAsync(original);
        var loaded = Storage.Get<DatabaseSampleDef>(id);

        Assert.True(Storage.TryGetOrigin(original, out var packageId, out var resourcePath));
        Assert.Equal("test", packageId);
        Assert.Equal("origin-test.json", resourcePath);
        Assert.True(Storage.TryGetOrigin(loaded, out _, out _));
        Assert.False(Storage.TryGetOrigin(unrelated, out _, out _));

        await Storage.RemovePackageAsync("test");

        Assert.False(Storage.TryGetOrigin(original, out _, out _));
        Assert.False(Storage.TryGetOrigin(loaded, out _, out _));
    }

    [Fact]
    public async Task EmptyAndNonEmptyReferencesRoundTrip()
    {
        var empty = DefinitionTestData.Create<DatabaseSampleDef>(DefId.Parse("empty-reference"));
        var linked = DefinitionTestData.Create<DatabaseSampleDef>(DefId.Parse("linked-reference"));
        linked.Related = new DefRef<DatabaseSampleDef>(empty.Id);
        linked.OptionalRelated = new DefRef<DatabaseSampleDef>(empty.Id);
        await Storage.AddRangeAsync([empty, linked]);

        var storedEmpty = Storage.Get<DatabaseSampleDef>(empty.Id);
        var storedLinked = Storage.Get<DatabaseSampleDef>(linked.Id);

        Assert.True(storedEmpty.Related.Id.IsEmpty);
        Assert.Null(storedEmpty.OptionalRelated);
        Assert.Equal(empty.Id, storedLinked.Related.Id);
        Assert.Equal(empty.Id, storedLinked.OptionalRelated!.Value.Id);
    }

    [Fact]
    public async Task LoadingPreservesExistingDatabase()
    {
        // Arrange
        await ExecuteSqlAsync("CREATE TABLE marker (value INTEGER)");
        await ExecuteSqlAsync("INSERT INTO marker VALUES (42)");

        // Act
        await Storage.LoadAsync(DefinitionTypes);

        // Assert
        var value = await ReadScalarAsync("SELECT value AS Value FROM marker");
        Assert.Equal(42, value);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TryGetReportsWhetherDefinitionExists(bool exists)
    {
        // Arrange
        var id = DefId.Parse("sample");

        if (exists)
        {
            await Storage.AddAsync(DefinitionTestData.Create<DatabaseSampleDef>(id));
        }

        // Act
        var genericFound = Storage.TryGet<DatabaseSampleDef>(id, out var generic);
        var untypedFound = Storage.TryGet(typeof(DatabaseSampleDef), id, out var untyped);

        // Assert
        Assert.Equal(exists, genericFound);
        Assert.Equal(exists, untypedFound);
        Assert.Equal(exists, generic is not null);
        Assert.Equal(exists, untyped is not null);
    }
}
