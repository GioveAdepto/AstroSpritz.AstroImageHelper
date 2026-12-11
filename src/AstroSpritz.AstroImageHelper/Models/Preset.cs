namespace AstroSpritz.AstroImageHelper.Models;

/// <summary>
/// Un "modello di workflow": albero di cartelle + passi consigliati + software da avviare.
/// </summary>
public class Preset
{
    public string Name { get; set; } = "Nuovo preset";
    public string Category { get; set; } = "Deep Sky";
    public string Description { get; set; } = string.Empty;

    /// <summary>Percorsi relativi, una cartella per voce. Usa '\' per le sottocartelle (es. "DARK\DARK_FLAT").</summary>
    public List<string> Folders { get; set; } = new();

    /// <summary>Passi consigliati del workflow, mostrati in UI e scritti in SESSIONE.txt.</summary>
    public List<string> Steps { get; set; } = new();

    /// <summary>Eseguibile da avviare a fine creazione (facoltativo).</summary>
    public string? SoftwarePath { get; set; }

    /// <summary>Argomenti per il software. Token: {session} = cartella della sessione.</summary>
    public string? SoftwareArguments { get; set; }

    /// <summary>Se vero, a fine creazione apre PixInsight (trovato in automatico).</summary>
    public bool OpenWithPixInsight { get; set; }

    /// <summary>Set di process icon di PixInsight (.xpsm) da caricare insieme alla sessione.</summary>
    public string? PixInsightIconSet { get; set; }

    public Preset Clone() => new()
    {
        Name = Name,
        Category = Category,
        Description = Description,
        Folders = new List<string>(Folders),
        Steps = new List<string>(Steps),
        SoftwarePath = SoftwarePath,
        SoftwareArguments = SoftwareArguments,
        OpenWithPixInsight = OpenWithPixInsight,
        PixInsightIconSet = PixInsightIconSet
    };

    public override string ToString() => $"[{Category}] {Name}";
}
