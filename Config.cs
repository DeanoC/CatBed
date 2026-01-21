using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

internal sealed class Config
{
    public static readonly string ConfigPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "CatBed",
        "config.json");

    public bool RequireBluetoothKeyboardAndMouse { get; set; } = true;

    public List<string> InternalKeyboardIdPrefixes { get; set; } = new()
    {
        "ACPI\\PNP0303",
        "ACPI\\PNP030B"
    };

    public List<string> InternalMouseIdPrefixes { get; set; } = new()
    {
        "ACPI\\PNP0F13",
        "ACPI\\PNP0F03"
    };

    public bool DisableParentDevices { get; set; } = true;

    public bool UseHidHideForKeyboard { get; set; } = false;

    public bool UseInterceptionForKeyboard { get; set; } = false;

    public bool EnableDiagnostics { get; set; } = true;

    public bool AutoStart { get; set; } = false;

    public static Config LoadOrCreate()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                var loaded = JsonSerializer.Deserialize<Config>(json, new JsonSerializerOptions
                {
                    AllowTrailingCommas = true,
                    ReadCommentHandling = JsonCommentHandling.Skip
                });
                if (loaded != null)
                {
                    return loaded;
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Log($"Config load failed: {ex}");
            // Preserve the user's file on parse errors; don't overwrite it.
            return new Config();
        }

        var config = new Config();
        if (!File.Exists(ConfigPath))
        {
            Save(config);
        }
        return config;
    }

    public static void Save(Config config)
    {
        try
        {
            var folder = Path.GetDirectoryName(ConfigPath);
            if (folder != null)
            {
                Directory.CreateDirectory(folder);
            }

            var json = JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(ConfigPath, json);
        }
        catch (Exception ex)
        {
            Logger.Log($"Config save failed: {ex}");
        }
    }
}
