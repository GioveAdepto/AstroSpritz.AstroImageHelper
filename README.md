# AstroSpritz · AstroImageHelper

App Windows (WPF, .NET 8) che prepara le cartelle di una sessione astrofotografica prima dell'elaborazione
in PixInsight, Siril, DeepSkyStacker, AutoStakkert!, Registax, Photoshop o qualunque altro software.
Nasce dallo script *"del pigro astrofotografo" V3* (`NewSessionAP_AstroGiove.BAT`) e ne porta la logica in C#.

## Cosa fa
- **Modelli di workflow**: albero di cartelle + passi consigliati + (facoltativo) software da avviare.
- **Struttura d'archivio** a token, predefinita:
  `{categoria}\{tipo}\{target}\{strumento}\{date}` →
  `D:\Astro\DeepSky\Galassie\M31\RedCat51\2026-12-05\LIGHT …`
  Categoria/tipo (DeepSky › Galassie, Nebulose… · SistemaSolare › Luna, Giove…) e strumenti
  (incluso `TerzeParti` per scatti ceduti) sono menu modificabili: i valori nuovi vengono ricordati.
- **Più notti di integrazione**, tre formati per il nome della cartella data:
  | Formato | Esempio (5, 6, 8 dicembre) | Quando usarlo |
  |---|---|---|
  | Elenco notti | `2026-12-05+06+08` | poche notti, vuoi vederle tutte |
  | Intervallo + n° notti | `2026-12-05~08_3N` | progetti lunghi, nome compatto |
  | Mese + n° notti | `2026-12_3N` | progetti che coprono un mese |

  Tutti iniziano con la data della prima notte, quindi in Esplora risorse restano in ordine cronologico.
  Nei modelli, una cartella con `{night}` viene creata una volta per notte (es. `{night}\LIGHT`).
- **Disattivando la struttura d'archivio** crea le cartelle direttamente nella radice scelta, esattamente come lo script.
- **Anteprima** prima di creare; le cartelle già esistenti non vengono toccate.
- Al termine: apre Esplora risorse, crea `SESSIONE.txt` (scheda con soggetto, notti, passi del workflow e spazio note)
  e può avviare il software associato al modello.
- Modelli e impostazioni in JSON in `%AppData%\AstroSpritz\AstroImageHelper\`.

## PixInsight e set di icone
- L'app **trova da sola PixInsight** (registro di Windows, poi `C:\Program Files\PixInsight\bin`).
  Se non lo trova, indicalo con *Sfoglia…* nella sezione PixInsight; *Rileva* torna alla ricerca automatica.
- Ogni modello può avere un **set di process icon** (`.xpsm`, quello che salvi da PixInsight con
  *Process Icons › Save Process Icons*) e l'opzione **Apri PixInsight a fine creazione**.
- Alla creazione il set viene **copiato nella cartella della sessione** (una copia già presente non viene
  sovrascritta), poi PixInsight viene avviato aprendo quella copia: le icone compaiono già pronte e le modifiche
  restano legate alla sessione, senza toccare il set originale.
- I modelli predefiniti che usano PixInsight (AstroGiove Deep Sky, WBPP, Mono, Multi-notte) hanno già l'apertura
  attiva: basta associare il tuo `.xpsm`.

## Interfaccia e personalizzazione grafica
Tema scuro "cielo notturno" senza librerie esterne, pensato per essere ritoccato:
- `Themes/Colors.xaml` → **palette** (sfondo, superfici, accento, sfumatura, font). Cambiando qui cambia tutta l'app.
- `Themes/Controls.xaml` → **forma dei controlli** (pulsanti, campi, combo, tab a pillola, checkbox, scrollbar, card).
- `MainWindow.xaml` → layout a card.
- `Assets/app.ico` e `Assets/logo.png` → icona dell'eseguibile/finestra e logo nell'intestazione.

## Modelli inclusi
| Modello | Categoria | Cartelle principali |
|---|---|---|
| AstroGiove – Planetario (script V3) | Planetario | PIPP, REGISTAX, AUTOSTAKKERT, RIPRESE, FINITE |
| AstroGiove – Deep Sky (script V3) | Deep Sky | LIGHT, DARK\DARK_FLAT, FLAT, BIAS, PIX\StarAligned |
| PixInsight WBPP (OSC / DSLR) | Deep Sky | 01_LIGHT…05_BIAS, 10_WBPP_OUTPUT, 20_PROCESS, 30_FINALI |
| PixInsight Mono LRGB + Narrowband | Deep Sky | LIGHT\L,R,G,B,Ha,OIII,SII · FLAT per filtro |
| Siril (script di preprocessing) | Deep Sky | lights, darks, flats, biases, process, final |
| DeepSkyStacker + Photoshop | Deep Sky | LIGHT…BIAS, DSS_OUTPUT, PHOTOSHOP\PSD, FINALI |
| Multi-notte (una cartella per notte) | Deep Sky | {night}\LIGHT, {night}\FLAT, LIBRERIA_DARK_BIAS, INTEGRAZIONE |
| Planetario moderno (AS!4 + WaveSharp/PixInsight) | Planetario | 01_SER…06_FINALI, WinJUPOS |
| Luna / Sole (mosaico) | Planetario | RIPRESE, FLAT, STACK, WAVELET, MOSAICO |
| Solo Photoshop (post-produzione) | Post-produzione | INPUT, PSD, EXPORT\WEB, EXPORT\STAMPA |

Tutti modificabili dalla scheda **Modelli di workflow** (Nuovo / Duplica / Elimina / Ripristina predefiniti).

## Requisiti e build
- Windows 10/11, **.NET 8 SDK** (o Visual Studio 2022 17.8+ con il workload ".NET desktop").
- Visual Studio: apri `AstroSpritz.AstroImageHelper.sln` e premi F5.
- Da riga di comando:
  ```
  dotnet build -c Release
  dotnet run --project src\AstroSpritz.AstroImageHelper
  ```
- Exe singolo da distribuire (senza .NET installato sul PC di destinazione):
  ```
  dotnet publish src\AstroSpritz.AstroImageHelper -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
  ```

La GitHub Action `build` compila a ogni push e allega l'exe pronto tra gli artifact della run.

## Struttura
```
src/AstroSpritz.AstroImageHelper/
  Models/Preset.cs, AppSettings.cs
  Services/DefaultPresets.cs   ← i modelli di serie
  Services/SessionBuilder.cs   ← la logica dello script .bat
  Services/JsonStore.cs        ← salvataggio JSON in %AppData%
  Themes/Colors.xaml, Controls.xaml ← tema grafico
  MainWindow.xaml(.cs)         ← UI
```

## Idee per le prossime versioni
- Import automatico dei frame dalla cartella di acquisizione (NINA/ASIAIR/SharpCap) smistando per IMAGETYP/FILTER dagli header FITS.
- Libreria di master dark/bias collegata alla sessione.
- Esporta/importa modelli per condividerli con altri astrofotografi.

## Logo
Il logo ("Controluce") è generato da `tools/render_logo.py` (Python + numpy + Pillow):
`python tools/render_logo.py <cartella_output> B` crea `logo_B.png` a 1024 px, da cui derivano
`Assets/logo.png` e `Assets/app.ico`.
