# Logo di PadPeek

Il simbolo è una **P** il cui occhiello è una levetta vista dall'alto. Il cappuccio è spostato in avanti, come un
occhio che sbircia: *pad* + *peek* in un solo segno. Nell'icona di sistema il cappuccio fa anche da spia
della batteria.

Tutta la geometria nasce da `build.py`: modifica i parametri lì e rigenera, non ritoccare gli SVG a mano.

```powershell
python design/logo/build.py
```

## File

| File | Uso |
|---|---|
| `symbol.svg` | Simbolo principale, su fondo chiaro |
| `symbol-on-dark.svg` | Simbolo su fondo scuro |
| `symbol-black.svg`, `symbol-white.svg` | Un colore (stampa, timbri, sovrapposizioni) |
| `symbol-small*.svg` | Disegno per 16–24 px: anello e asta da 2 px, levetta da 4 px, allineati alla griglia |
| `wordmark.svg`, `wordmark-white.svg` | Solo il nome, costruito in tracciati (nessun font) |
| `lockup-horizontal*.svg` | Simbolo + nome affiancati |
| `lockup-stacked*.svg` | Simbolo sopra, nome sotto |
| `icon.svg`, `icon-small.svg` | Icona dell'app su riquadro blu (≥32 px / 16–24 px) |
| `exports/PadPeek.ico` | Icona multi-dimensione (16–256 px), copiata in `src/PadPeek/Assets` |
| `exports/*.png` | PNG pronte all'uso |
| `concepts/` | Le tre direzioni esplorate (A Tilt, B P-levetta scelta, C Angolo) |

Per rigenerare l'icona dopo una modifica:

```powershell
cd design/logo
python build.py
$s = "$env:USERPROFILE\.claude\skills\logo-design\scripts"   # oppure qualsiasi rasterizzatore SVG
foreach ($n in 16,20,24,32,40,48,64,96,128,256) { python "$s\render_png.py" $(if ($n -le 24) {'icon-small.svg'} else {'icon.svg'}) -o "exports\icon\icon-$n.png" --size $n }
python make_ico.py exports\PadPeek.ico (16,20,24,32,40,48,64,96,128,256 | % { "exports\icon\icon-$_.png" })
Copy-Item exports\PadPeek.ico ..\..\src\PadPeek\Assets\PadPeek.ico
```

## Colori

| Nome | HEX | RGB | Uso |
|---|---|---|---|
| Blu PadPeek | `#4C8DFF` | 76 141 255 | Levetta, accento dell'app, riquadro dell'icona |
| Inchiostro | `#0E1320` | 14 19 32 | P su fondo chiaro, levetta nell'icona |
| Bianco | `#FFFFFF` | 255 255 255 | P su fondo scuro e nell'icona |

Il riquadro dell'icona usa una sfumatura verticale `#5E9BFF → #3B78F0`, solo nell'icona. Il simbolo resta a
colore pieno. Il blu su bianco ha un contrasto di 3,3:1: va bene per un elemento grafico, non per testo piccolo.

Spia nell'icona di sistema: blu normale, ambra `#FFB340` sotto il 40%, rosso `#FF5F57` sotto il 20%,
verde `#30D158` in carica, tutto attenuato senza controller.

## Regole

- **Spazio di rispetto**: attorno al simbolo lascia almeno il diametro della levetta (44 su 192, circa 1/4 dell'altezza della P).
- **Dimensioni minime**: simbolo 16 px (sotto i 32 px usa `symbol-small`), lockup orizzontale 120 px di larghezza.
- **Lockup orizzontale**: altezza delle maiuscole del nome = 2/3 dell'altezza del simbolo, distanza = 1/4 dell'altezza.
- **Fondi**: chiari con `symbol.svg`, scuri con `symbol-on-dark.svg`, foto o fondi colorati con la versione a un colore.

Da non fare:

- spostare la levetta al centro o a sinistra (l'idea è lo sguardo in avanti);
- usare la levetta in un colore diverso dal blu (fuori dalla spia di sistema);
- aggiungere ombre, contorni, sfumature al simbolo;
- deformare, ruotare o rifare il nome con un font;
- avvicinarlo ai simboli PlayStation (△○✕□) o al logo PS.

## Note legali

Il nome è disegnato da zero, quindi non ci sono licenze di font da rispettare. Nessuna ricerca di anteriorità sul
marchio è stata fatta: prima di un uso commerciale conviene una verifica professionale (banche dati dei marchi,
ricerca inversa per immagini). Una P costruita con cerchio e asta è una forma già usata da altri; il dettaglio della
levetta decentrata è ciò che rende questo simbolo riconoscibile.
