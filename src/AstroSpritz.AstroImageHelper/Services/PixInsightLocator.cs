using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace AstroSpritz.AstroImageHelper.Services;

/// <summary>Trova l'installazione di PixInsight e la avvia, eventualmente con un set di icone (.xpsm).</summary>
public static class PixInsightLocator
{
    private const string ExeName = "PixInsight.exe";

    /// <summary>Restituisce il percorso di PixInsight.exe, oppure null se non trovato.</summary>
    public static string? Find(string? configuredPath = null)
    {
        if (IsValid(configuredPath)) return configuredPath;

        foreach (var candidate in FromRegistry().Concat(FromCommonFolders()))
            if (IsValid(candidate)) return candidate;

        return null;
    }

    public static bool IsValid(string? path) =>
        !string.IsNullOrWhiteSpace(path)
        && File.Exists(path)
        && string.Equals(Path.GetFileName(path), ExeName, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Avvia PixInsight. Se iconSet è indicato, viene passato come file da aprire:
    /// PixInsight carica così le process icon del set (come col doppio clic sul file .xpsm).
    /// </summary>
    public static void Launch(string pixInsightExe, string? iconSet, string workingFolder)
    {
        var psi = new ProcessStartInfo(pixInsightExe)
        {
            UseShellExecute = false,
            WorkingDirectory = workingFolder
        };
        if (!string.IsNullOrWhiteSpace(iconSet)) psi.ArgumentList.Add(iconSet);
        Process.Start(psi);
    }

    private static IEnumerable<string> FromRegistry()
    {
        var results = new List<string>();

        // 1) App Paths
        foreach (var hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
        {
            try
            {
                using var key = hive.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + ExeName);
                if (key?.GetValue(null) is string p) results.Add(p.Trim('"'));
            }
            catch { /* accesso negato: ignora */ }
        }

        // 2) Programmi installati (Uninstall)
        var uninstallRoots = new[]
        {
            (Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")
        };
        foreach (var (hive, path) in uninstallRoots)
        {
            try
            {
                using var root = hive.OpenSubKey(path);
                if (root == null) continue;
                foreach (var name in root.GetSubKeyNames())
                {
                    using var app = root.OpenSubKey(name);
                    if (app?.GetValue("DisplayName") is not string display
                        || !display.Contains("PixInsight", StringComparison.OrdinalIgnoreCase)) continue;

                    if (app.GetValue("InstallLocation") is string location && location.Length > 0)
                    {
                        results.Add(Path.Combine(location.Trim('"'), "bin", ExeName));
                        results.Add(Path.Combine(location.Trim('"'), ExeName));
                    }
                    if (app.GetValue("DisplayIcon") is string icon && icon.Length > 0)
                        results.Add(icon.Split(',')[0].Trim('"'));
                }
            }
            catch { /* ignora */ }
        }
        return results;
    }

    private static IEnumerable<string> FromCommonFolders()
    {
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + @"\Programs"
        };
        foreach (var root in roots.Where(r => !string.IsNullOrEmpty(r)))
        {
            yield return Path.Combine(root, "PixInsight", "bin", ExeName);
            yield return Path.Combine(root, "PixInsight", ExeName);
        }
    }
}
