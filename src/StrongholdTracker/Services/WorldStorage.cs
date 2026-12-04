using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using StrongholdTracker.Models;

namespace StrongholdTracker.Services;

/// <summary>Loads and saves worlds as JSON files, one file per world.</summary>
public sealed class WorldStorage
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public string Directory { get; }

    public WorldStorage(string directory)
    {
        Directory = directory;
    }

    /// <summary>Default location: %AppData%\StrongholdTracker\</summary>
    public static string DefaultDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StrongholdTracker");

    public string PathFor(World world) => Path.Combine(Directory, $"{world.Id:N}.json");

    /// <summary>Loads all worlds. Files that cannot be read are skipped and reported in <paramref name="errors"/>.</summary>
    public List<World> LoadAll(List<string>? errors = null)
    {
        var worlds = new List<World>();
        if (!System.IO.Directory.Exists(Directory))
            return worlds;

        foreach (string file in System.IO.Directory.EnumerateFiles(Directory, "*.json"))
        {
            try
            {
                worlds.Add(Deserialize(File.ReadAllText(file)));
            }
            catch (Exception ex) when (ex is JsonException or IOException or InvalidOperationException)
            {
                errors?.Add($"{Path.GetFileName(file)}: {ex.Message}");
            }
        }

        return worlds.OrderBy(w => w.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public void Save(World world)
    {
        System.IO.Directory.CreateDirectory(Directory);
        string path = PathFor(world);
        string temp = path + ".tmp";
        File.WriteAllText(temp, Serialize(world));
        File.Move(temp, path, overwrite: true);
    }

    public void Delete(World world)
    {
        string path = PathFor(world);
        if (File.Exists(path))
            File.Delete(path);
    }

    public static string Serialize(World world)
    {
        world.Version = World.CurrentVersion;
        return JsonSerializer.Serialize(world, Options);
    }

    /// <summary>Reads a world and migrates older file versions to the current one.</summary>
    public static World Deserialize(string json)
    {
        var node = JsonNode.Parse(json) as JsonObject
            ?? throw new JsonException("Die Datei enthält kein JSON-Objekt.");

        int version = node["version"]?.GetValue<int>() ?? 0;
        if (version > World.CurrentVersion)
            throw new InvalidOperationException(
                $"Dateiversion {version} ist neuer als diese App (unterstützt bis {World.CurrentVersion}).");

        Migrate(node, version);

        var world = node.Deserialize<World>(Options) ?? throw new JsonException("Leere Welt-Datei.");
        world.Strongholds ??= [];
        world.Name ??= "Unbenannt";
        world.Version = World.CurrentVersion;
        return world;
    }

    /// <summary>
    /// Copy of a world with new ids, for importing a world whose id already exists.
    /// The name gets the given suffix so both can be told apart.
    /// </summary>
    public static World CreateCopy(World world, string nameSuffix = " (Kopie)")
    {
        var copy = Deserialize(Serialize(world));
        copy.Id = Guid.NewGuid();
        copy.Name = world.Name + nameSuffix;
        foreach (var stronghold in copy.Strongholds)
            stronghold.Id = Guid.NewGuid();
        return copy;
    }

    /// <summary>Upgrades the raw JSON step by step from <paramref name="version"/> to the current version.</summary>
    private static void Migrate(JsonObject node, int version)
    {
        // Version 0 = file without a version field. Same layout as version 1.
        if (version < 1)
            node["version"] = 1;
    }
}
