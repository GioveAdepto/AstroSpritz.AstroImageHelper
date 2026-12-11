using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using AstroSpritz.AstroImageHelper.Models;

namespace AstroSpritz.AstroImageHelper.Services;

/// <summary>Salva preset e impostazioni in %AppData%\AstroSpritz\AstroImageHelper.</summary>
public static class JsonStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string DataFolder { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "AstroSpritz", "AstroImageHelper");

    public static string PresetsFile => System.IO.Path.Combine(DataFolder, "presets.json");
    public static string SettingsFile => System.IO.Path.Combine(DataFolder, "settings.json");

    public static List<Preset> LoadPresets()
    {
        var presets = Load<List<Preset>>(PresetsFile);
        if (presets == null || presets.Count == 0)
        {
            presets = DefaultPresets.Create();
            SavePresets(presets);
        }
        else if (!File.ReadAllText(PresetsFile).Contains(nameof(Preset.OpenWithPixInsight)))
        {
            // File della v0.1: attiva PixInsight sui modelli predefiniti che lo usano.
            var defaults = DefaultPresets.Create().Where(d => d.OpenWithPixInsight).Select(d => d.Name).ToHashSet();
            foreach (var p in presets.Where(p => defaults.Contains(p.Name))) p.OpenWithPixInsight = true;
            SavePresets(presets);
        }
        return presets;
    }

    public static void SavePresets(IEnumerable<Preset> presets) => Save(PresetsFile, presets.ToList());

    public static AppSettings LoadSettings() => Load<AppSettings>(SettingsFile) ?? new AppSettings();

    public static void SaveSettings(AppSettings settings) => Save(SettingsFile, settings);

    private static T? Load<T>(string file) where T : class
    {
        try
        {
            if (!File.Exists(file)) return null;
            return JsonSerializer.Deserialize<T>(File.ReadAllText(file, Encoding.UTF8), Options);
        }
        catch
        {
            // File corrotto: ne teniamo una copia e ripartiamo dai valori predefiniti.
            try { File.Copy(file, file + ".bak", overwrite: true); } catch { /* ignorato */ }
            return null;
        }
    }

    private static void Save<T>(string file, T value)
    {
        Directory.CreateDirectory(DataFolder);
        File.WriteAllText(file, JsonSerializer.Serialize(value, Options), Encoding.UTF8);
    }
}
