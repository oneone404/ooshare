using System.Text.Json;

namespace HostPC.Core.Configuration;

/// <summary>
/// Quan ly doc/ghi config tu file JSON.
/// </summary>
public static class ConfigManager
{
    private static readonly string ConfigDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "HostPC");

    private static readonly string ConfigFile = Path.Combine(ConfigDir, "config.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>
    /// Doc config tu file. Neu chua co thi tao config mac dinh.
    /// </summary>
    public static HostConfig Load()
    {
        try
        {
            if (File.Exists(ConfigFile))
            {
                var json = File.ReadAllText(ConfigFile);
                return JsonSerializer.Deserialize<HostConfig>(json, JsonOptions) ?? new HostConfig();
            }
        }
        catch
        {
            // Neu doc loi thi tra ve config mac dinh
        }

        var defaultConfig = new HostConfig();
        Save(defaultConfig);
        return defaultConfig;
    }

    /// <summary>
    /// Ghi config ra file JSON.
    /// </summary>
    public static void Save(HostConfig config)
    {
        try
        {
            Directory.CreateDirectory(ConfigDir);
            var json = JsonSerializer.Serialize(config, JsonOptions);
            File.WriteAllText(ConfigFile, json);
        }
        catch
        {
            // Silent fail khi ghi config
        }
    }
}
