# ASARCON — v0.1.4

ASARCON (ASA + RCON) is the new name of ASA Server Control. An independent English-language Windows 11 desktop application for a single **local or remote ARK: Survival Ascended Dedicated Server**. Written in C# and WPF, targeting .NET 10. It is not ARKON, not affiliated with Studio Wildcard, and does not reuse ARKON assets or interface artwork.

## Anleitung (Deutsch)

### 1. EXE auf Windows 11 erstellen

Dieses Paket enthält den vollständigen Quellcode und ein Build-Skript, **keine fertig kompilierte EXE**. In der Erstellungsumgebung standen weder .NET SDK noch Windows Desktop Runtime zur Verfügung. Die Anwendung konnte daher nicht kompiliert, gerendert oder mit einem realen ASA-Server getestet werden.

1. ZIP vollständig in einen eigenen Ordner entpacken.
2. Das **.NET 10 SDK für Windows x64** von Microsoft installieren: https://dotnet.microsoft.com/download/dotnet/10.0 (SDK, nicht nur Runtime).
3. `Build.cmd` doppelklicken. Es führt zunächst die lokalen Smoke-Tests aus, dann veröffentlicht es die WPF-App als eigenständige Windows-x64-Anwendung. Beim ersten Build benötigt das SDK Internetzugriff auf Microsoft-/NuGet-Paketquellen.
4. Danach `publish\win-x64\ASARCON.exe` starten. Die veröffentlichte EXE enthält die .NET-Laufzeit und benötigt auf dem Zielsystem kein separates SDK. Falls der Publish-Befehl zusätzliche Dateien erzeugt, den gesamten Ausgabeordner behalten.
5. Alternativ das Projekt `src\AsaServerControl\AsaServerControl.csproj` in einer aktuellen Visual Studio-Version mit „.NET desktop development“ öffnen oder `Run-Development.cmd` starten.

Keine Installation des Tools als Dienst nötig. Keine Administratorrechte im Normalfall; falls der Server unter einem anderen Benutzer oder erhöht gestartet wurde, kann der Zugriff auf dessen Prozessdaten eingeschränkt sein. Die EXE ist nicht digital signiert.

### 2. RCON aktivieren

Bei gestopptem ASA-Server in der vorhandenen Datei `ShooterGame\Saved\Config\WindowsServer\GameUserSettings.ini` unter dem vorhandenen Abschnitt `[ServerSettings]` diese Werte setzen bzw. kontrollieren (keinen doppelten Abschnitt erstellen):

```ini
[ServerSettings]
RCONEnabled=True
RCONPort=27020
ServerAdminPassword=DEIN_BESTEHENDES_ADMINPASSWORT
```

Server danach wie bisher starten. RCON nutzt TCP, nicht den UDP-Spielport. Ab v0.1.4 ist der Host bearbeitbar. `127.0.0.1` bleibt der Standard für den lokalen Server; für einen anderen PC im LAN dessen lokale IP-Adresse oder einen auflösbaren Hostnamen eingeben. Der Port wird getrennt eingetragen.

**RCON über LAN:** Auf dem Server-PC mit `ipconfig` die IPv4-Adresse des aktiven Netzwerkadapters ermitteln (z. B. 192.168.1.20). Die Windows-Firewall des Server-PCs muss eingehende TCP-Verbindungen zum eingestellten RCON-Port vom Verwaltungs-PC erlauben. Die Regel auf den Verwaltungs-PC oder das vertrauenswürdige lokale Netzwerk beschränken. Für ein normales LAN ist keine Router-Portweiterleitung erforderlich. **Den RCON-Port nicht ins Internet weiterleiten** – RCON überträgt das Administratorpasswort unverschlüsselt. Für Netzwerkzugriff außerhalb des vertrauenswürdigen LANs ein VPN verwenden.

Bei Verbindungsproblemen auf dem Verwaltungs-PC in PowerShell prüfen: `Test-NetConnection 192.168.1.20 -Port 27020` (Beispiel-IP und Port ersetzen).

### 3. Erstkonfiguration des Tools

- **Settings → Server IP / host:** IP oder Rechnername deines ASA-Servers eintragen (Standard 127.0.0.1). Host und Port sind während der Verbindung schreibgeschützt. Zum Wechsel zuerst „Disconnect“ klicken. Beim Wechsel von Host oder Port wird das Eingabepasswort geleert, um es nicht versehentlich an einen anderen Server zu senden. Danach erneut eingeben.
- **Settings → TCP port:** deinen RCON-Port eintragen (Standard 27020).
- **Admin password:** dein existierendes Server-Adminpasswort eintragen. „Remember RCON password“ ist standardmäßig aktiviert und speichert es verschlüsselt nur für dein aktuelles Windows-Benutzerkonto.
- **Browse (nur bei lokalem Loopback-Host für Start / Restart und lokale Dateiaktionen):** deine `ArkAscendedServer.exe` auswählen, typischerweise unter `ShooterGame\Binaries\Win64`. Wenn der Server bereits läuft, kann „Detect running“ den Pfad ermitteln.
- **Launch arguments:** aus deiner vorhandenen BAT-Datei die echten Argumente *hinter* der EXE übernehmen. Keine vollständige BAT-Zeile, kein `start`, keine Umgebungsvariablen oder externen Shell-Befehle. Bewahre Map, Ports, SessionName und alle sonstigen Optionen. Das Tool kann sie nicht automatisch aus einer BAT ermitteln. Passwörter in der Server-INI halten; Passwortparameter werden beim Speichern/Starten abgelehnt.
- Beispiel **nur als Muster**: `TheIsland_WP?listen -server -log`. Dieses Beispiel ersetzt deinen tatsächlichen Startbefehl nicht.
- **Connect** (speichert nach erfolgreicher Authentifizierung automatisch) oder **Save settings**. Auch beim normalen Schließen speichert ASARCON automatisch. Die RCON-Verbindung und der lokale Prozessstatus sind unabhängig; ein gestarteter Prozess kann noch Mods laden, während RCON nicht bereit ist.

### 4. Funktionsumfang

| Bereich | Funktion |
|---|---|
| Overview | Prozessstatus, PID, CPU, RAM und Uptime nur für lokale Loopback-Verbindungen; Spielerzahl (sofern Antwort erkannt) und Aktivitätsprotokoll auch remote |
| RCON console | Freie Kommandos, Ein-/Ausgaben, 100 Befehle Session-Historie (Pfeiltasten), gespeicherte Favoriten |
| Players | ListPlayers, Aktualisierung, EOS-ID, Kick/Ban/Unban, private Nachricht, Kopieren |
| Chat | GetChat-Polling, ServerChat, Broadcast, ServerChatTo per EOS-ID |
| Administration | SaveWorld, SetTimeOfDay, DestroyWildDinos, Broadcast, SetMessageOfTheDay, GetGameLog |
| Mods | IDs importieren, hinzufügen, entfernen, sortieren, kopieren und Namen mit eigenem CurseForge-API-Key abrufen |
| Lifecycle | Save World & Exit über RCON ohne EXE-Pfad; lokaler Start und geprüfter Restart |

### 5. Mods verwalten

- „Add previous list“ importiert die 13 IDs aus unserem bisherigen Gespräch, inklusive 933975. Namen werden absichtlich nicht aus früheren Zuordnungen übernommen, da diese noch einmal überprüft werden sollten.
- Alternativ „Import -mods“ übernimmt IDs aus deinen Startargumenten. Duplikate werden entfernt, die Reihenfolge bleibt erhalten.
- „Resolve all“ ruft Mod-Metadaten bei der offiziellen CurseForge-API ab. Dazu ist dein eigener API-Key nötig (https://console.curseforge.com/). Nur der Key und die Mod-Projekt-ID gehen an CurseForge. Der Key wird nicht gespeichert. Der Abruf prüft die zurückgelieferte Projekt-ID und dass die CurseForge-Website zu ASA gehört.
- „Use this ordered mod list …“ aktivieren, wenn die Liste beim **nächsten Start durch dieses Tool** den bestehenden `-mods=`-Parameter ersetzen soll. Wenn deaktiviert, bleiben die in Settings eingegebenen Startargumente unverändert. Die Liste ist zunächst leer.
- „Preview launch args“ überprüft die tatsächlichen Startargumente. „Save mod list“ speichert die Auswahl.
- Die Serverinstallation selbst lädt/aktualisiert die Mods beim Start. Es gibt keinen eigenen Mod-Downloader oder Kompatibilitätscheck. Ein extern gestarteter Server wird nicht geändert.
- **Backup erstellen, bevor aktive Mods entfernt werden!** Eine leere Liste bei aktiviertem Override entfernt den bisherigen `-mods`-Parameter vollständig. Bestehende `-passivemods`-Parameter werden bewusst nicht bearbeitet; prüfe diese vor einem Start.

### 6. Sicher herunterfahren / neu starten

**Save World & Exit** funktioniert unabhängig von der ASA-EXE: eine authentifizierte RCON-Verbindung genügt. Kein Zugriff auf die Serverdateien oder den Prozess erforderlich. Das Tool:
1. fordert `SaveWorld` an und wartet auf eine RCON-Antwort;
2. wartet standardmäßig weitere 15 Sekunden (in Settings 5–120 Sekunden);
3. sendet `DoExit` mit derselben RCON-Übertragung wie die manuelle Konsole und wartet bis zu 40 Sekunden auf eine Antwort oder die vom Server geschlossene Verbindung. Die Anwendung schließt den Socket nicht sofort selbst.

Eine Antwort oder geschlossene RCON-Verbindung bestätigt nicht das tatsächliche Prozessende. Das Serverfenster bzw. der Prozessstatus kann dies unabhängig bestätigen. Bei einer Antwort bleibt die Verbindung bis zum serverseitigen Verbindungsverlust verfügbar. Falls SaveWorld keine vollständige Antwort liefert (60 Sekunden Timeout), wird DoExit nicht gesendet. Ein genauer Hinweis erscheint im RCON-Protokoll; prüfe dann den Speicherstand. Bei DoExit-Timeout nicht automatisch erneut senden, sondern zuerst den Serverstatus prüfen.

**Save & restart** ist nur bei einem Loopback-Ziel verfügbar und benötigt weiterhin genau einen laufenden lokalen ASA-Prozess, dessen EXE-Pfad mit Settings übereinstimmt, sowie eine authentifizierte RCON-Verbindung am konfigurierten Port. Nach der gleichen SaveWorld-/DoExit-Sequenz wartet die Anwendung bis zu 3 Minuten auf das bestätigte Prozessende. Sie startet erst neu, wenn der alte Prozess mit Exitcode 0 beendet ist und kein anderer ASA-Prozess existiert.

Ein RCON-Reply ist keine Garantie, dass jeder Schreibvorgang auf Disk abgeschlossen ist. Bei großen Welten die Wartezeit erhöhen. Im Fehlerfall wird **nicht zwangsweise beendet** und kein zweiter Server gestartet. Ein externer Watchdog oder BAT-Restartloop muss vor Nutzung dieser Funktionen abgeschaltet werden. Nach dem Start oder Neustart die Ladezeit abwarten und „Connect“ erneut klicken; es findet kein automatischer RCON-Reconnect statt. Das Schließen des Tools beendet den ASA-Server nicht.


### 7. Daten und Grenzen

Konfiguration: `%LOCALAPPDATA%\ASARCON\profile.json`. Unter Settings → **Open settings folder** wird dieser tatsächliche Windows-Pfad im Explorer geöffnet. Das Profil wird beim ersten Start erstellt (oder vom bisherigen Ordner `%LOCALAPPDATA%\ASA Server Control\profile.json` übernommen, falls vorhanden). Gespeichert wird beim erfolgreichen Verbinden, beim normalen Schließen sowie mit „Save settings“ oder „Save mod list“. Der EXE-Pfad ist für die Speicherung nicht erforderlich. Bestandsprofile ohne Host werden mit 127.0.0.1 übernommen. Der Host wird zusammen mit dem RCON-Port gespeichert; das gespeicherte Passwort gehört jeweils zum gespeicherten Endpunkt. Das Tool speichert weiterhin ein Profil und nicht mehrere Serverprofile. Ungültige Eingaben wie ein ungültiger Port bzw. ein nicht zulässiger Launch-Parameter bleiben beim automatischen Speichern beim letzten gültigen Wert; Hinweise erscheinen im Aktivitätslog.

Das Profil enthält Server-Host, EXE-Pfad, Startargumente ohne bekannte Passwortparameter, Port, Delay, Mods, Favoriten und (wenn „Remember RCON password“ aktiviert) ein DPAPI-verschlüsseltes RCON-Passwort. Es gibt keinen Passwort-Klartext in der Profildatei. Die Windows Data Protection API schützt das Passwort für den aktuellen Benutzer; das Entschlüsseln auf einem anderen Rechner oder mit einem anderen Windows-Konto funktioniert in der Regel nicht. Ein Prozess mit Zugriff auf dasselbe Windows-Konto kann allerdings DPAPI-Daten entschlüsseln; es ist kein Schutz gegenüber Schadsoftware innerhalb deiner eigenen Sitzung. Deaktiviere „Remember RCON password“ und klicke „Save settings“, um das gespeicherte Passwort zu entfernen. Wenn das alte Passwort nicht entschlüsselt werden kann, wird es nicht unbemerkt überschrieben; gib es erneut ein. Ein Fehler beim Laden einer bestehenden Profildatei verhindert automatisches Überschreiben. Der CurseForge-Key und Sitzungsprotokolle/Chat werden weiterhin nicht gespeichert. Keine Telemetrie. Manuell eingegebene beliebige RCON-Befehle können sensible Daten enthalten; diese erscheinen in der Sitzungskonsole. Favoriten speichern ausdrücklich keine Befehle mit erkannten Passwort-/Key-Wörtern; keine geheimen Befehle oder Token als Favorit speichern.

RCON nutzt Source-Protokoll-Frames mit Request-ID, UTF-8 und serialisierten Kommandos. Multipart-Antworten werden bis zu einem 350-ms-Ruhefenster gesammelt. ASA implementiert nicht durchgehend einen zuverlässigen Antwort-Endmarker; sehr spät eintreffende Fragmente können fehlen. Bei Timeout/Protokollfehler wird getrennt, und Kommandos werden nicht automatisch wiederholt. GetChat kann je nach Serverversion unterschiedlich ausfallen; Live polling lässt sich abschalten. Überlappende Chat-Puffer werden dedupliziert; unmittelbar identische Nachrichten können dadurch im Einzelfall unterdrückt werden. Chat und GameLog liefern nur, was der Server über RCON bereitstellt. EOS-Parsing unterstützt das Format „1. Name, EOSID“; unerkannte Antworten werden nicht als null Spieler gewertet und können über Refresh/Console geprüft werden. RCON hat keinen einheitlichen Erfolgsstatus, daher bedeutet eine Antwort nicht automatisch bestätigte Ausführung.

Für Remote-Ziele sind CPU-/RAM-/Uptime-Überwachung, lokaler Start/Restart und lokale Server-Dateiaktionen deaktiviert. RCON-Konsole, Spieler, Chat, Administration und Save World & Exit bleiben verfügbar. Die Mod-Liste ist weiterhin eine lokale Staging-Liste und verändert nicht die Startparameter eines Remote-Servers. Kein automatischer Remote-Prozessstart oder Neustart.

Keine SteamCMD-Updates, Cluster-Profilverwaltung, INI-Editor, Backups, Discord, Whitelist oder Server-Installationsassistent in v0.1.4. Keine zertifizierte Produktionsfreigabe. Mods und Kommandos können sich mit ASA-Updates ändern. Erst an einem Testserver oder nach einem Backup ausprobieren.

### 8. Testen und Weiterentwickeln

```powershell
dotnet run --project tests/AsaServerControl.Tests/AsaServerControl.Tests.csproj -c Release
dotnet build src/AsaServerControl/AsaServerControl.csproj -c Release
dotnet publish src/AsaServerControl/AsaServerControl.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

Der Test-Harness braucht keinen echten ASA-Server und keine Secrets. Das Profil wird in einem temporären Testpfad geprüft. Auf Windows testet er zusätzlich DPAPI-Schutz, Wiederherstellung, JSON ohne Klartext und Löschen des gespeicherten Passworts. Er startet einen temporären lokalen Mock-RCON-Server und prüft Authentifizierung, Fragmentierung, Befehle, Shutdown mit verzögerter serverseitiger Trennung und Shutdown mit RCON-Antwort, falschen Login, EOS-Parsing, Mod-Argumente und Validierung.

Empfohlene Live-Abnahme in dieser Reihenfolge:
1. Tool starten, Settings ohne EXE-Pfad speichern bzw. RCON verbinden, Tool schließen und erneut öffnen. Der Port muss erhalten bleiben und das gespeicherte DPAPI-Passwort muss mit aktiviertem Remember wiederhergestellt werden. Remember deaktivieren, speichern, schließen und erneut öffnen; das Passwort darf dann nicht wiederhergestellt werden. Prüfe „Open settings folder“ und dass profile.json kein Passwort im Klartext enthält.
2. Deinen bereits laufenden Server über 127.0.0.1 oder die LAN-IP verbinden; den Host ändern, Passwort erneut eingeben und prüfen, dass bei einem Remote-Host keine lokalen Prozessdaten oder Start-/Restart-Aktionen verfügbar sind; ListPlayers und GetChat (bei Bedarf deaktivieren) prüfen.
3. SaveWorld auslösen und anhand Serverlog / Zeitstempel der Saves prüfen.
4. Chat, Broadcast und Testnachricht an einen freiwilligen Spieler testen; Kick/Ban nur mit Testkonto.
5. CPU-/RAM-Werte mit Task Manager vergleichen; die CPU-Zahl ist Anteil an der gesamten CPU-Kapazität, der RAM-Wert der Working Set.
6. Startargumente und Mod-Liste mit Preview vergleichen; ein Backup erstellen. Save World & Exit zuletzt ausprobieren, auch bei leerem EXE-Pfad. Für Restart anschließend den EXE-Pfad wieder konfigurieren.

## Source references

- ARK Community Wiki — server configuration and ASA launch arguments: https://ark.wiki.gg/wiki/Server_configuration
- ARK Community Wiki — admin commands and EOS identifiers: https://ark.wiki.gg/wiki/Console_commands and https://ark.wiki.gg/wiki/Server
- Valve Developer Community — Source RCON protocol: https://developer.valvesoftware.com/wiki/Source_RCON_Protocol
- CurseForge API documentation: https://docs.curseforge.com/rest-api/
- Microsoft .NET deployment: https://learn.microsoft.com/en-us/dotnet/core/deploying/deploy-with-cli
- Windows DPAPI: https://learn.microsoft.com/en-us/windows/win32/api/dpapi/nf-dpapi-cryptprotectdata

## Project layout

- `src/AsaServerControl/App.xaml`: theme and WPF application resources
- `src/AsaServerControl/MainWindow.xaml`: navigation, pages, controls
- `src/AsaServerControl/MainWindow.xaml.cs`: UI state and command orchestration
- `src/AsaServerControl/Core/RconClient.cs`: TCP RCON transport
- `src/AsaServerControl/Core/RconTarget.cs`: configurable IP/hostname validation and loopback detection
- `src/AsaServerControl/Core/RconShutdown.cs`: RCON-only save/exit sequence, shared with managed restart
- `src/AsaServerControl/Core/Models.cs`: profile, parsers, arguments
- `src/AsaServerControl/Core/WindowsPasswordProtector.cs`: DPAPI protection for remembered password
- `src/AsaServerControl/Assets/ASARCON.ico`: original multi-resolution Windows application icon
- `src/AsaServerControl/Assets/ASARCON.png`: in-app logo
- `src/AsaServerControl/Core/LocalServer.cs`: process metrics and launch
- `src/AsaServerControl/Core/ModLookup.cs`: official CurseForge metadata client
- `tests/AsaServerControl.Tests`: dependency-free smoke-test executable
- `Build.cmd`: tests and self-contained Windows publication
