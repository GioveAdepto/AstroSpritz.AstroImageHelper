namespace AstroSpritz.AstroImageHelper.Models;

public enum MultiNightFormat
{
    /// <summary>2026-12-05+06+08 – ogni notte elencata, anno/mese ripetuti solo se cambiano.</summary>
    Elenco,
    /// <summary>2026-12-05~08_3N – prima~ultima notte + numero di notti.</summary>
    Intervallo,
    /// <summary>2026-12_3N – solo il mese della prima notte + numero di notti.</summary>
    Mese
}

public class AppSettings
{
    public string? LastBaseFolder { get; set; }
    public string? LastPresetName { get; set; }
    public string? LastCategory { get; set; }
    public string? LastInstrument { get; set; }

    /// <summary>Percorso di PixInsight.exe scelto a mano; se vuoto viene cercato in automatico.</summary>
    public string? PixInsightPath { get; set; }

    /// <summary>Struttura archivio. Token: {categoria} {tipo} {target} {strumento} {date} {year} {preset}</summary>
    public string PathPattern { get; set; } = DefaultPathPattern;
    public const string DefaultPathPattern = @"{categoria}\{tipo}\{target}\{strumento}\{date}";

    public bool UseArchiveStructure { get; set; } = true;
    public MultiNightFormat MultiNightFormat { get; set; } = MultiNightFormat.Elenco;
    public bool OpenExplorer { get; set; } = true;
    public bool LaunchSoftware { get; set; } = false;
    public bool WriteSessionInfo { get; set; } = true;

    /// <summary>Tubi/obiettivi usati. "TerzeParti" per scatti ceduti da altri.</summary>
    public List<string> Instruments { get; set; } = new() { "TerzeParti" };

    /// <summary>Categoria → tipi di oggetto. Si arricchisce da sola con i valori nuovi digitati.</summary>
    public Dictionary<string, List<string>> Taxonomy { get; set; } = DefaultTaxonomy();

    public static Dictionary<string, List<string>> DefaultTaxonomy() => new()
    {
        ["DeepSky"] = new()
        {
            "Galassie", "Nebulose", "Nebulose planetarie", "Resti di supernova",
            "Ammassi aperti", "Ammassi globulari", "Nebulose oscure", "Widefield"
        },
        ["SistemaSolare"] = new()
        {
            "Sole", "Luna", "Mercurio", "Venere", "Marte", "Giove", "Saturno",
            "Urano", "Nettuno", "Comete", "Asteroidi"
        },
        ["Paesaggio notturno"] = new() { "Via Lattea", "Star trail", "Aurore", "Congiunzioni" }
    };
}
