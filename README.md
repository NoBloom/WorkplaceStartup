# Workplace Startup

Ein kleines Windows-Programm, das deinen Arbeitstag per Sprachbefehl startet:
Tastenkürzel drücken, **„Guten Morgen“** sagen, und alle Apps, die du zum Arbeiten brauchst,
gehen auf. Dazu gibt es eine kurze Ansage mit dem Wetter.

> *„Guten Morgen! In Hamburg sind es 3 Grad und bedeckt, heute bis 6 Grad. Deine Apps starten.“*

- Läuft unsichtbar im Hintergrund, mit einem kleinen Stern-Symbol in der Taskleiste.
- Spracherkennung und Sprachausgabe laufen **offline** über Windows selbst.
- Keine Installation, kein API-Schlüssel, keine zusätzlichen Programme.
- Apps, die schon laufen, werden übersprungen.

## Voraussetzungen

- Windows 10 oder 11 (bringt .NET Framework 4 mit)
- Ein Mikrofon
- Deutsches Sprachpaket mit **Spracherkennung** und **Stimme**
  (bei deutschem Windows meist schon da, sonst:
  *Einstellungen → Zeit und Sprache → Sprache → Deutsch → Optionen*)

## Bauen

1. Repository klonen oder herunterladen.
2. `build.bat` doppelklicken.
3. Fertig: `WorkplaceStartup.exe` liegt im selben Ordner.

`build.bat` nutzt den C#-Compiler, der in Windows schon eingebaut ist
(`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`). Du musst nichts installieren.

## Benutzen

1. `WorkplaceStartup.exe` starten. Unten rechts in der Taskleiste erscheint ein orangefarbener Stern
   (eventuell hinter dem kleinen Pfeil **^** neben der Uhr).
2. **Strg+Umschalt+J** drücken oder mit links auf den Stern klicken.
3. Nach dem kurzen Doppelton **„Guten Morgen“** sagen.

Rechtsklick auf den Stern öffnet das Menü:

| Eintrag | Was passiert |
| --- | --- |
| Zuhören | wie das Tastenkürzel |
| Apps jetzt starten | startet die Apps ohne Sprachbefehl |
| Einstellungen öffnen | öffnet `workplace-startup.ini` im Editor |
| Beenden | schließt das Programm |

## Einstellungen

Beim ersten Start legt das Programm `workplace-startup.ini` neben der `.exe` an.
Änderungen gelten **sofort nach dem Speichern**, ein Neustart ist nicht nötig.

```ini
# Tastenkürzel zum Zuhören
Taste=Strg+Umschalt+J

# Was du sagen kannst, durch Komma getrennt
Sprachbefehle=Guten Morgen, Moin, Morgen

# Ort fürs Wetter (leer lassen = kein Wetter)
Ort=Hamburg

# App=Name | Pfad oder Befehl | Prozessname im Task-Manager (ohne .exe)
App=Docker Desktop | C:\Program Files\Docker\Docker\Docker Desktop.exe | Docker Desktop
App=Teams | msteams: | ms-teams
App=Outlook | outlook.exe | OUTLOOK
App=VS Code | %LOCALAPPDATA%\Programs\Microsoft VS Code\Code.exe | Code
# App=GitHub im Browser | https://github.com |
```

### Tastenkürzel ändern

Zusatztasten `Strg`, `Umschalt`, `Alt`, `Win` mit `+` verbinden, dann **eine** Taste:
`A`–`Z`, `0`–`9`, `F1`–`F24`, `Leertaste`, `Pause`, `Einfg`, `Entf`, `Pos1`, `Ende`, `Rollen`.

| Beispiel | Bedeutung |
| --- | --- |
| `Taste=Strg+Umschalt+J` | Standard |
| `Taste=Alt+F9` | Alt und F9 |
| `Taste=F8` | nur F8 (Achtung: F8 funktioniert dann in keinem anderen Programm mehr) |
| `Taste=Strg+Alt+Leertaste` | Strg, Alt und Leertaste |

Ist ein Kürzel schon von einem anderen Programm belegt, meldet sich das Programm. Dann einfach ein anderes nehmen.

### Apps eintragen

- **Pfad:** Rechtsklick auf die App im Startmenü → *Dateispeicherort öffnen* → Rechtsklick auf die Verknüpfung → *Eigenschaften* → *Ziel*.
- **Prozessname:** steht im Task-Manager unter *Details*, ohne `.exe`. Damit erkennt das Programm, ob die App schon läuft.
  Leer lassen heißt: Die App wird immer gestartet.
- Auch Webseiten (`https://…`) und App-Links wie `msteams:` funktionieren.
- Umgebungsvariablen wie `%LOCALAPPDATA%` werden aufgelöst.

## Automatisch beim Hochfahren starten

`Win+R` → `shell:startup` → Verknüpfung zu `WorkplaceStartup.exe` in den Ordner legen.

## Wenn etwas nicht klappt

| Problem | Lösung |
| --- | --- |
| „Nichts verstanden“ | Standard-Mikrofon prüfen (*Einstellungen → System → Sound → Eingabe*), direkt nach dem Ton deutlich sprechen |
| „Keine deutsche Spracherkennung“ | Sprachpaket installieren (siehe Voraussetzungen) |
| Englische Stimme liest Deutsch vor | deutsche Stimme im Sprachpaket installieren |
| Eine App startet nicht | Pfad in den Einstellungen prüfen |
| „Das Wetter konnte ich gerade nicht abrufen“ | Internet bzw. Firmen-Proxy blockiert `open-meteo.com` |
| Windows warnt beim Start („Der Computer wurde durch Windows geschützt“) | Programm ist nicht signiert: *Weitere Informationen → Trotzdem ausführen* |
| `System.Speech.dll` nicht gefunden beim Bauen | .NET Framework 4.x muss installiert sein (bei Windows 10/11 Standard) |

## Datenschutz

- Spracherkennung und Sprachausgabe laufen komplett lokal über Windows. Es werden keine Audiodaten verschickt.
- Das Mikrofon ist nur nach dem Tastendruck für ein paar Sekunden aktiv.
- Fürs Wetter wird nur der eingetragene **Ort** an [open-meteo.com](https://open-meteo.com) geschickt.
  Wer das nicht möchte, lässt `Ort=` leer.

## Auf einem Firmenrechner

Selbst gebaute, nicht signierte Programme sind in manchen Firmen gesperrt.
Im Zweifel vorher mit der IT abklären.
