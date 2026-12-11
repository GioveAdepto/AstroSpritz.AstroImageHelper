using AstroSpritz.AstroImageHelper.Models;

namespace AstroSpritz.AstroImageHelper.Services;

/// <summary>Modelli di workflow forniti di serie. L'utente li può modificare o ripristinare.</summary>
public static class DefaultPresets
{
    public static List<Preset> Create() => new()
    {
        // ---- I due preset originali dello script "del pigro astrofotografo" ----
        new Preset
        {
            Name = "AstroGiove – Planetario (script V3)",
            Category = "Planetario",
            Description = "Il set di cartelle dello script originale: riprese, PIPP, AutoStakkert, Registax, finite.",
            Folders = { "PIPP", "REGISTAX", "AUTOSTAKKERT", "RIPRESE", "FINITE" },
            Steps =
            {
                "Copia i video (SER/AVI) in RIPRESE",
                "PIPP: centratura/crop e selezione frame → output in PIPP",
                "AutoStakkert!: stacking → output in AUTOSTAKKERT",
                "Registax: wavelet → output in REGISTAX",
                "Ritocco finale (Photoshop/altro) → FINITE"
            }
        },
        new Preset
        {
            Name = "AstroGiove – Deep Sky (script V3)",
            OpenWithPixInsight = true,
            Category = "Deep Sky",
            Description = "Il set di cartelle dello script originale: calibrazione + cartella PIX per PixInsight.",
            Folders = { "LIGHT", "DARK", "DARK\\DARK_FLAT", "FLAT", "BIAS", "PIX", "PIX\\StarAligned" },
            Steps =
            {
                "Copia i frame in LIGHT / DARK / DARK\\DARK_FLAT / FLAT / BIAS",
                "PixInsight: calibrazione e integrazione con output in PIX",
                "Allineamento stelle in PIX\\StarAligned",
                "Post-produzione finale"
            }
        },

        // ---- Deep Sky ----
        new Preset
        {
            Name = "PixInsight WBPP (OSC / DSLR)",
            OpenWithPixInsight = true,
            Category = "Deep Sky",
            Description = "Struttura pensata per WeightedBatchPreprocessing: calibrazioni separate, output WBPP dedicato, progetto e export.",
            Folders = { "01_LIGHT", "02_DARK", "03_FLAT", "04_DARK_FLAT", "05_BIAS", "10_WBPP_OUTPUT", "20_PROCESS", "20_PROCESS\\Projects", "30_FINALI", "30_FINALI\\WEB" },
            Steps =
            {
                "Copia i frame nelle cartelle 01–05",
                "WBPP: aggiungi i file, Output directory = 10_WBPP_OUTPUT",
                "Apri il master da 10_WBPP_OUTPUT\\master e salva il progetto in 20_PROCESS\\Projects",
                "Lineare: crop, gradient removal (GraXpert/DBE), SPCC, BlurX/NoiseX",
                "Stretch e non lineare, export in 30_FINALI"
            }
        },
        new Preset
        {
            Name = "PixInsight Mono LRGB + Narrowband",
            OpenWithPixInsight = true,
            Category = "Deep Sky",
            Description = "Camera mono con ruota portafiltri: light e flat divisi per filtro, ideale per WBPP con keyword FILTER.",
            Folders =
            {
                "LIGHT\\L", "LIGHT\\R", "LIGHT\\G", "LIGHT\\B", "LIGHT\\Ha", "LIGHT\\OIII", "LIGHT\\SII",
                "FLAT\\L", "FLAT\\R", "FLAT\\G", "FLAT\\B", "FLAT\\Ha", "FLAT\\OIII", "FLAT\\SII",
                "DARK", "DARK_FLAT", "BIAS", "WBPP_OUTPUT", "PROCESS", "FINALI"
            },
            Steps =
            {
                "Elimina le cartelle filtro che non usi",
                "WBPP con raggruppamento per FILTER, output in WBPP_OUTPUT",
                "Combinazione canali (LRGB / SHO / HOO) in PROCESS",
                "Export in FINALI"
            }
        },
        new Preset
        {
            Name = "Siril (script di preprocessing)",
            Category = "Deep Sky",
            Description = "Nomi cartella attesi dagli script ufficiali di Siril (OSC_Preprocessing ecc.): imposta la cartella sessione come Home in Siril.",
            Folders = { "lights", "darks", "flats", "biases", "process", "final" },
            Steps =
            {
                "Copia i frame in lights / darks / flats / biases",
                "Siril: cd nella cartella sessione ed esegui lo script di preprocessing",
                "Il risultato (result.fit) viene creato nella cartella sessione; i file intermedi in process",
                "Post-produzione (Siril/Photoshop/GIMP) → final"
            }
        },
        new Preset
        {
            Name = "DeepSkyStacker + Photoshop",
            Category = "Deep Sky",
            Description = "Flusso classico DSLR: stacking con DSS, rifinitura in Photoshop.",
            Folders = { "LIGHT", "DARK", "FLAT", "BIAS", "DSS_OUTPUT", "PHOTOSHOP", "PHOTOSHOP\\PSD", "FINALI" },
            Steps =
            {
                "Copia i frame nelle rispettive cartelle",
                "DSS: carica light e calibrazioni, salva Autosave.tif in DSS_OUTPUT",
                "Photoshop: livelli/curve, gradient (GraXpert), salva PSD in PHOTOSHOP\\PSD",
                "Export in FINALI"
            }
        },
        new Preset
        {
            Name = "Multi-notte (una cartella per notte)",
            OpenWithPixInsight = true,
            Category = "Deep Sky",
            Description = "Più notti sullo stesso soggetto: {night} crea una cartella per ogni notte aggiunta alla sessione, con le sue calibrazioni; l'integrazione finale è comune.",
            Folders =
            {
                "{night}\\LIGHT", "{night}\\FLAT", "{night}\\DARK_FLAT",
                "LIBRERIA_DARK_BIAS", "INTEGRAZIONE", "PROCESS", "FINALI"
            },
            Steps =
            {
                "Aggiungi tutte le notti nella sessione: verrà creata una cartella per ciascuna",
                "Copia light e flat di ogni notte nella sua cartella",
                "Usa master dark/bias da libreria (LIBRERIA_DARK_BIAS)",
                "WBPP/Siril: calibra ogni notte, integra tutto in INTEGRAZIONE",
                "Process e export in FINALI"
            }
        },

        // ---- Planetario / Luna / Sole ----
        new Preset
        {
            Name = "Planetario moderno (AS!4 + WaveSharp/PixInsight)",
            Category = "Planetario",
            Description = "Lucky imaging: acquisizione SER, derotazione opzionale in WinJUPOS, wavelet e composizione finale.",
            Folders = { "01_SER", "02_PIPP", "03_AS_STACK", "04_WAVELET", "05_WINJUPOS", "06_FINALI", "06_FINALI\\GIF" },
            Steps =
            {
                "Acquisizione (FireCapture/SharpCap) in 01_SER",
                "PIPP (facoltativo) in 02_PIPP",
                "AutoStakkert! 4: stack in 03_AS_STACK",
                "Wavelet/deconvoluzione (Registax, WaveSharp, AstroSurface, PixInsight) in 04_WAVELET",
                "WinJUPOS: derotazione immagini/RGB in 05_WINJUPOS",
                "Ritocco e animazioni in 06_FINALI"
            }
        },
        new Preset
        {
            Name = "Luna / Sole (mosaico)",
            Category = "Planetario",
            Description = "Riprese ad alta risoluzione a pannelli, con flat per il Sole e montaggio del mosaico.",
            Folders = { "RIPRESE", "FLAT", "STACK", "WAVELET", "MOSAICO", "FINALI" },
            Steps =
            {
                "Riprese dei pannelli in RIPRESE, flat in FLAT",
                "AutoStakkert!: stack di ogni pannello in STACK",
                "Wavelet in WAVELET",
                "Montaggio (Microsoft ICE / Photoshop Photomerge / PixInsight) in MOSAICO",
                "Ritocco finale in FINALI"
            }
        },

        // ---- Solo post-produzione ----
        new Preset
        {
            Name = "Solo Photoshop (post-produzione)",
            Category = "Post-produzione",
            Description = "Per chi parte da uno stack già pronto e lavora solo in Photoshop/Affinity/GIMP.",
            Folders = { "INPUT", "PSD", "EXPORT\\WEB", "EXPORT\\STAMPA" },
            Steps =
            {
                "Copia lo stack (TIF/FITS) in INPUT",
                "Lavora e salva i livelli in PSD",
                "Export per social in EXPORT\\WEB e alta risoluzione in EXPORT\\STAMPA"
            }
        }
    };
}
