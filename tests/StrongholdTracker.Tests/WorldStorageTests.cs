using StrongholdTracker.Models;
using StrongholdTracker.Services;

namespace StrongholdTracker.Tests;

public sealed class WorldStorageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sht-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void SaveAndLoad_RoundTrips()
    {
        var storage = new WorldStorage(_dir);
        var world = new World
        {
            Name = "Server A",
            PlayerX = -120,
            PlayerZ = 340,
            ToleranceDegrees = 15,
            Strongholds =
            {
                new Stronghold { X = 1500, Z = -900, Name = "Erster", Note = "Bibliothek", Status = StrongholdStatus.Looted },
                new Stronghold { X = 3500, Z = 0, ManualRing = 2, Status = StrongholdStatus.PortalActivated },
            },
        };

        storage.Save(world);
        var loaded = Assert.Single(storage.LoadAll());

        Assert.Equal(world.Id, loaded.Id);
        Assert.Equal("Server A", loaded.Name);
        Assert.Equal(-120, loaded.PlayerX);
        Assert.Equal(340, loaded.PlayerZ);
        Assert.Equal(15, loaded.ToleranceDegrees);
        Assert.Equal(2, loaded.Strongholds.Count);
        Assert.Equal(StrongholdStatus.Looted, loaded.Strongholds[0].Status);
        Assert.Equal("Bibliothek", loaded.Strongholds[0].Note);
        Assert.Equal(2, loaded.Strongholds[1].ManualRing);
    }

    [Fact]
    public void Save_WritesVersionField()
    {
        string json = WorldStorage.Serialize(new World());
        Assert.Contains("\"version\": 1", json);
    }

    [Fact]
    public void Load_FileWithoutVersion_IsMigrated()
    {
        const string json = """
            { "name": "Alt", "strongholds": [ { "x": 2000, "z": 5, "status": "found" } ] }
            """;
        var world = WorldStorage.Deserialize(json);
        Assert.Equal(World.CurrentVersion, world.Version);
        Assert.Equal("Alt", world.Name);
        Assert.Single(world.Strongholds);
        Assert.Equal(10, world.ToleranceDegrees);
    }

    [Fact]
    public void Load_NewerVersion_IsRejectedAndReported()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "future.json"), """{ "version": 99, "name": "X" }""");
        File.WriteAllText(Path.Combine(_dir, "broken.json"), "{ not json");

        var errors = new List<string>();
        var worlds = new WorldStorage(_dir).LoadAll(errors);

        Assert.Empty(worlds);
        Assert.Equal(2, errors.Count);
    }

    [Fact]
    public void Delete_RemovesFile()
    {
        var storage = new WorldStorage(_dir);
        var world = new World();
        storage.Save(world);
        storage.Delete(world);
        Assert.Empty(storage.LoadAll());
    }
}
