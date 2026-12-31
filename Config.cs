using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace EarthDemoFourthPet;

internal sealed class Config
{
    public int SchemaVersion { get; set; } = 3;
    public bool Enabled { get; set; } = true;
    public int PageSize { get; set; } = 2;
    public int MaxExtraSlots { get; set; } = 1;
    public List<string> ExtraPetIds { get; set; } = new();
}

internal sealed class LegacyConfig
{
    public bool Enabled { get; set; } = true;
    public string PetId { get; set; } = "";
}

internal static class ConfigStore
{
    public static Config Current { get; private set; } = new();
    public static string FilePath { get; private set; } = "";
    public static string LegacyFilePath { get; private set; } = "";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static void Load(string baseDir)
    {
        string userData = Path.Combine(baseDir, "UserData");
        FilePath = Path.Combine(userData, "ExtraPetSlots.json");
        LegacyFilePath = Path.Combine(userData, "FourthPet.json");

        Config loaded = null;
        try
        {
            if (File.Exists(FilePath))
            {
                loaded = JsonSerializer.Deserialize<Config>(File.ReadAllText(FilePath));
            }
            else if (File.Exists(LegacyFilePath))
            {
                var legacy = JsonSerializer.Deserialize<LegacyConfig>(File.ReadAllText(LegacyFilePath))
                    ?? new LegacyConfig();
                loaded = new Config
                {
                    Enabled = legacy.Enabled,
                    MaxExtraSlots = 1,
                    ExtraPetIds = new List<string> { legacy.PetId ?? "" }
                };
            }
        }
        catch
        {
            loaded = null;
        }

        Current = loaded ?? new Config();
        Normalize(Current);
        Save();
    }

    private static void Normalize(Config config)
    {
        config.MaxExtraSlots = Math.Clamp(config.MaxExtraSlots, 0, 16);
        config.PageSize = Math.Clamp(config.PageSize, 1, 6);
        if (config.ExtraPetIds == null)
        {
            config.ExtraPetIds = new List<string>();
        }
        while (config.ExtraPetIds.Count < config.MaxExtraSlots)
        {
            config.ExtraPetIds.Add("");
        }
        if (config.ExtraPetIds.Count > config.MaxExtraSlots)
        {
            config.ExtraPetIds.RemoveRange(config.MaxExtraSlots,
                config.ExtraPetIds.Count - config.MaxExtraSlots);
        }
        config.SchemaVersion = 3;
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, JsonOptions));
        }
        catch
        {
        }
    }
}
