using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using AstroSpritz.AstroImageHelper.Models;

namespace AstroSpritz.AstroImageHelper.Services;

public record SessionRequest(
    Preset Preset,
    string BaseFolder,
    string Target,
    string Category,
    string ObjectType,
    string Instrument,
    IReadOnlyList<DateTime> Nights,
    MultiNightFormat MultiNightFormat,
    bool UseArchiveStructure,
    string PathPattern,
    bool WriteSessionInfo);

public class SessionResult
{
    public string SessionFolder { get; set; } = string.Empty;
    /// <summary>Copia del set di icone PixInsight nella cartella della sessione (se presente).</summary>
    public string? IconSetCopy { get; set; }
    public List<string> Log { get; } = new();
}

/// <summary>Logica dello script .bat, portata in C# ed estesa con la struttura d'archivio.</summary>
public static class SessionBuilder
{
    public const string NightToken = "{night}";

    // ------------------------------------------------------------------ date

    public static List<DateTime> NormalizeNights(IEnumerable<DateTime> nights)
    {
        var list = nights.Select(d => d.Date).Distinct().OrderBy(d => d).ToList();
        if (list.Count == 0) list.Add(DateTime.Today);
        return list;
    }

    public static string NightName(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>
    /// Una notte: 2026-12-05.
    /// Più notti: Elenco 2026-12-05+06+08 · Intervallo 2026-12-05~08_3N · Mese 2026-12_3N.
    /// </summary>
    public static string FormatDates(IEnumerable<DateTime> nights, MultiNightFormat format)
    {
        var n = NormalizeNights(nights);
        if (n.Count == 1) return NightName(n[0]);

        var first = n[0];
        var last = n[^1];
        return format switch
        {
            MultiNightFormat.Intervallo => $"{NightName(first)}~{Short(first, last)}_{n.Count}N",
            MultiNightFormat.Mese => $"{first:yyyy-MM}_{n.Count}N",
            _ => NightName(first) + string.Concat(n.Skip(1).Select((d, i) => "+" + Short(n[i], d)))
        };
    }

    /// <summary>Scrive solo la parte di data che cambia rispetto alla precedente.</summary>
    private static string Short(DateTime previous, DateTime d) =>
        previous.Year != d.Year ? NightName(d)
        : previous.Month != d.Month ? d.ToString("MM-dd", CultureInfo.InvariantCulture)
        : d.ToString("dd", CultureInfo.InvariantCulture);

    // ------------------------------------------------------------------ percorsi

    public static string ResolveSessionFolder(SessionRequest r)
    {
        if (!r.UseArchiveStructure) return r.BaseFolder;

        var nights = NormalizeNights(r.Nights);
        var pattern = string.IsNullOrWhiteSpace(r.PathPattern) ? AppSettings.DefaultPathPattern : r.PathPattern;

        // Ogni segmento del pattern viene risolto e ripulito; i segmenti vuoti (es. tipo non indicato) spariscono.
        var segments = pattern.Replace('/', '\\')
            .Split('\\', StringSplitOptions.RemoveEmptyEntries)
            .Select(seg => seg
                .Replace("{categoria}", Token(r.Category))
                .Replace("{tipo}", Token(r.ObjectType))
                .Replace("{target}", Token(string.IsNullOrWhiteSpace(r.Target) ? "Sessione" : r.Target))
                .Replace("{strumento}", Token(r.Instrument))
                .Replace("{date}", FormatDates(nights, r.MultiNightFormat))
                .Replace("{year}", nights[0].ToString("yyyy", CultureInfo.InvariantCulture))
                .Replace("{preset}", Token(r.Preset.Name)))
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .Select(Sanitize);

        return segments.Aggregate(r.BaseFolder, (acc, seg) => System.IO.Path.Combine(acc, seg));
    }

    /// <summary>Elenco delle cartelle che verranno create (per l'anteprima).</summary>
    public static IEnumerable<string> PreviewPaths(SessionRequest r)
    {
        var root = ResolveSessionFolder(r);
        yield return root;
        foreach (var f in ExpandFolders(r.Preset.Folders, r.Nights))
            yield return "   " + f;
    }

    public static SessionResult Create(SessionRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.BaseFolder) || !Directory.Exists(r.BaseFolder))
            throw new DirectoryNotFoundException("Attenzione! Il percorso indicato non esiste.");

        var result = new SessionResult { SessionFolder = ResolveSessionFolder(r) };

        if (!Directory.Exists(result.SessionFolder))
        {
            Directory.CreateDirectory(result.SessionFolder);
            result.Log.Add($"Cartella sessione creata: {result.SessionFolder}");
        }
        else
        {
            result.Log.Add($"Cartella sessione già esistente: {result.SessionFolder}");
        }

        foreach (var f in ExpandFolders(r.Preset.Folders, r.Nights))
        {
            var full = System.IO.Path.Combine(result.SessionFolder, f);
            if (Directory.Exists(full))
            {
                result.Log.Add($"Attenzione! La cartella {f} esiste già");
            }
            else
            {
                Directory.CreateDirectory(full);
                result.Log.Add($"Cartella {f} creata");
            }
        }

        result.IconSetCopy = CopyIconSet(r.Preset, result.SessionFolder, result.Log);

        if (r.WriteSessionInfo)
        {
            var infoFile = System.IO.Path.Combine(result.SessionFolder, "SESSIONE.txt");
            if (File.Exists(infoFile))
            {
                result.Log.Add("SESSIONE.txt esiste già: non sovrascritto");
            }
            else
            {
                File.WriteAllText(infoFile, BuildSessionInfo(r), Encoding.UTF8);
                result.Log.Add("Creato SESSIONE.txt con i passi del workflow");
            }
        }

        return result;
    }

    /// <summary>
    /// Copia il set di icone .xpsm nella sessione: così puoi modificare le icone per questa sessione
    /// senza toccare il set originale. Una copia già presente non viene sovrascritta.
    /// </summary>
    private static string? CopyIconSet(Preset preset, string sessionFolder, List<string> log)
    {
        if (string.IsNullOrWhiteSpace(preset.PixInsightIconSet)) return null;
        if (!File.Exists(preset.PixInsightIconSet))
        {
            log.Add($"Attenzione! Set di icone non trovato: {preset.PixInsightIconSet}");
            return null;
        }

        var target = System.IO.Path.Combine(sessionFolder, System.IO.Path.GetFileName(preset.PixInsightIconSet));
        if (File.Exists(target))
        {
            log.Add($"Set di icone già presente nella sessione: {System.IO.Path.GetFileName(target)}");
        }
        else
        {
            File.Copy(preset.PixInsightIconSet, target);
            log.Add($"Set di icone PixInsight copiato: {System.IO.Path.GetFileName(target)}");
        }
        return target;
    }

    public static void OpenInExplorer(string folder) =>
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });

    public static void LaunchSoftware(Preset preset, string sessionFolder)
    {
        if (string.IsNullOrWhiteSpace(preset.SoftwarePath)) return;
        if (!File.Exists(preset.SoftwarePath))
            throw new FileNotFoundException($"Software non trovato: {preset.SoftwarePath}");

        var args = (preset.SoftwareArguments ?? string.Empty).Replace("{session}", sessionFolder);
        Process.Start(new ProcessStartInfo(preset.SoftwarePath, args)
        {
            UseShellExecute = true,
            WorkingDirectory = sessionFolder
        });
    }

    private static string BuildSessionInfo(SessionRequest r)
    {
        var nights = NormalizeNights(r.Nights);
        var sb = new StringBuilder();
        sb.AppendLine("AstroSpritz AstroImageHelper – Scheda sessione");
        sb.AppendLine("==============================================");
        sb.AppendLine($"Soggetto  : {r.Target}");
        sb.AppendLine($"Categoria : {r.Category} / {r.ObjectType}");
        sb.AppendLine($"Strumento : {r.Instrument}");
        sb.AppendLine($"Notti     : {string.Join(", ", nights.Select(NightName))} ({nights.Count})");
        sb.AppendLine($"Workflow  : {r.Preset.Name}");
        if (!string.IsNullOrWhiteSpace(r.Preset.PixInsightIconSet))
            sb.AppendLine($"Icone PI  : {System.IO.Path.GetFileName(r.Preset.PixInsightIconSet)}");
        sb.AppendLine($"Creato il : {DateTime.Now:yyyy-MM-dd HH:mm}");
        sb.AppendLine();
        if (!string.IsNullOrWhiteSpace(r.Preset.Description))
        {
            sb.AppendLine(r.Preset.Description);
            sb.AppendLine();
        }
        if (r.Preset.Steps.Count > 0)
        {
            sb.AppendLine("Passi del workflow:");
            for (int i = 0; i < r.Preset.Steps.Count; i++)
                sb.AppendLine($"  {i + 1}. {r.Preset.Steps[i]}");
            sb.AppendLine();
        }
        sb.AppendLine("Note (autore se TerzeParti, setup, meteo, seeing, esposizioni):");
        sb.AppendLine();
        return sb.ToString();
    }

    /// <summary>Ripulisce l'elenco e moltiplica le voci con {night} per ogni notte della sessione.</summary>
    private static IEnumerable<string> ExpandFolders(IEnumerable<string> folders, IEnumerable<DateTime> nights)
    {
        var nightNames = NormalizeNights(nights).Select(NightName).ToList();
        return folders
            .Select(f => f.Trim().Replace('/', '\\').Trim('\\'))
            .Where(f => f.Length > 0)
            .SelectMany(f => f.Contains(NightToken, StringComparison.OrdinalIgnoreCase)
                ? nightNames.Select(n => f.Replace(NightToken, n, StringComparison.OrdinalIgnoreCase))
                : new[] { f })
            .Select(f => string.Join('\\', f.Split('\\', StringSplitOptions.RemoveEmptyEntries).Select(Sanitize)))
            .Where(f => f.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Valore di un token: niente separatori, così non crea livelli extra.</summary>
    private static string Token(string? value) =>
        (value ?? string.Empty).Trim().Replace('\\', '-').Replace('/', '-');

    private static string Sanitize(string name)
    {
        var invalid = System.IO.Path.GetInvalidFileNameChars();
        var clean = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.');
        return clean.Length == 0 ? "_" : clean;
    }
}
