# PadPeek

Popup di stato e statistiche per i controller PlayStation su Windows, nello stile di WPods per le AirPods.
Premi il tasto **PS** e nell'angolo dello schermo compare un riquadro con batteria, connessione e tempo rimanente.

Controller supportati: **DualSense**, **DualSense Edge**, **DualShock 4** (v1 e v2), via USB o Bluetooth.

## Funzionalità

**Popup**
- Si apre premendo PS (pressione singola, doppia o prolungata, a scelta), quando un controller si connette e quando la batteria è scarica
- Non ruba il focus al gioco; si chiude da solo, resta aperto finché il mouse ci passa sopra, si chiude con Esc
- Posizione configurabile (angoli o in basso al centro)

**Panoramica**
- Batteria con anello colorato, stato di carica e stima del tempo rimanente o del tempo alla carica completa
- Connessione (USB/Bluetooth), frequenza dei report, jack audio, MAC, firmware e versione hardware
- Nome personalizzato per ogni controller
- Colore della lightbar e indicatore giocatore (DualSense), con opzione per riapplicarli a ogni connessione
- Spegnimento del controller Bluetooth con un clic

**Statistiche**
- Sessione corrente, tempo di gioco totale, numero di sessioni, sessione più lunga
- Grafico del livello batteria nelle ultime 24 ore
- Consumo medio e velocità di ricarica, appresi dall'uso reale
- Tasti più usati e conteggio totale delle pressioni

**Test input**
- Controller disegnato dal vivo: tasti, levette, grilletti e tocchi sul touchpad
- Posizione delle levette e controllo del drift, pressione dei grilletti, frequenza dei report

**Impostazioni**
- Modalità Bluetooth estesa (necessaria per leggere la batteria via Bluetooth)
- Spegnimento automatico dei controller Bluetooth inattivi
- Livello batteria disegnato nell'icona dell'area di notifica
- Avvio con Windows (ridotto nell'area di notifica)

## Requisiti

- Windows 10 o 11 (x64)
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (o l'SDK per compilare)

Nessun driver: PadPeek legge il controller come normale dispositivo HID.

## Compilazione

```powershell
dotnet build -c Release
```

Eseguibile autonomo in un unico file:

```powershell
dotnet publish src/PadPeek -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish
```

Avvio ridotto nell'area di notifica: `PadPeek.exe --tray`.

### Installer

Serve [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup`). Poi:

```powershell
.\installer\build.ps1
```

Crea `publish\installer\PadPeek-Setup-<versione>.exe`. L'installazione è per utente, senza permessi di amministratore, in `%LocalAppData%\Programs\PadPeek`. La casella "Avvia PadPeek all'avvio di Windows" è selezionata di default e si può cambiare in seguito dalle Impostazioni dell'app.

## Note

- **Steam**: se Steam Input usa il tasto PS per aprire Big Picture, scegli "Doppia pressione" o "Tieni premuto" come gesto.
- **Bluetooth**: in modalità base il controller non comunica la batteria. La modalità estesa la attiva, ma alcuni vecchi giochi DirectInput potrebbero non riconoscere il controller finché non lo spegni e riaccendi.
- **Lightbar**: giochi e Steam possono sovrascrivere colore e LED impostati da PadPeek.
- La batteria è riportata dal controller a passi del 10%, quindi le stime sono indicative e migliorano con l'uso.
- Dati e statistiche: `%AppData%\PadPeek` (`settings.json`, `profiles.json`).

## Struttura

```
src/PadPeek/
  Core/        lettura HID, parsing dei report, output (lightbar/LED), Bluetooth
  Services/    impostazioni, profili e statistiche, stima batteria, avvio automatico
  ViewModels/  stato esposto all'interfaccia
  UI/          finestra principale, popup, icona di notifica, controlli disegnati
  Assets/      icona dell'app (PadPeek.ico)
design/logo/   logo, icone e guida d'uso (generati da build.py)
installer/     script Inno Setup
```

I formati dei report seguono il driver Linux `hid-playstation`.

## Licenza

MIT. PadPeek è un progetto indipendente, non affiliato né approvato da Sony Interactive Entertainment.
DualSense, DualShock e PlayStation sono marchi dei rispettivi proprietari.
