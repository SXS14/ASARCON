# ASARCON v0.1.5 in das bestehende GitHub-Repository übernehmen

Diese Anleitung ist für SXS14 und das bereits vorhandene Repository gedacht. Sie veröffentlicht nichts automatisch.

1. Öffne das bestehende ASARCON-Repository in GitHub Desktop. Klicke **Fetch origin** (und nötigenfalls **Pull origin**) und kontrolliere, dass du keine ungesicherten lokalen Änderungen hast. Sichere bei Bedarf deine eigenen Änderungen.
2. Entpacke dieses Quellcode-ZIP in einen separaten temporären Ordner. Es enthält den Ordner ASARCON. Kopiere **dessen Inhalt** (einschliesslich versteckter Ordner/Dateien wie .github, .gitignore und .gitattributes) in deinen bestehenden Repository-Ordner. Bestätige das Überschreiben der enthaltenen Projektdateien. Kopiere nicht den übergeordneten ASARCON-Ordner als zusätzlichen Unterordner. Verändere oder lösche niemals den vorhandenen .git-Ordner.
3. Prüfe unter **Changes** alle Änderungen in GitHub Desktop. Kontrolliere, dass keine privaten Dateien, Zugangsdaten, Profile, Serverkonfigurationen oder fertigen Binärdateien enthalten sind. Die .gitignore schliesst diese nur aus, wenn sie nicht bereits getrackt werden.
4. Führe Build.cmd lokal aus. Teste insbesondere den Verbindungsaufbau und die Darstellung der Oberfläche, bevor du diese Version als stabil freigibst.
5. Committe die Änderungen, z. B. mit `Prepare ASARCON v0.1.5 for GitHub release`, und klicke auf **Push origin**. Falls du lieber auf einem separaten Branch prüfen möchtest, erstelle diesen vorher und führe ihn nach Prüfung über einen Pull Request in main.
6. Im Browser unter **Actions → Windows build** kontrollieren, ob der neue Workflow erfolgreich läuft. Falls Actions deaktiviert ist, in den Repository-Einstellungen aktivieren. Der Workflow benötigt keine privaten RCON-Daten, keine API-Schlüssel und keine Schreibberechtigung für Releases.
7. Wenn der Build und die Tests passen, erstelle den passenden Git-Tag v0.1.5 und pushe ihn. Lade die Artefakte des erfolgreichen **Tag-Builds** herunter. Darin befinden sich das Windows-ZIP und die SHA256SUMS.txt.
8. Lege unter Releases ein neues Release zum vorhandenen Tag an, füge das Windows-ZIP und die SHA256SUMS.txt aus genau diesem Lauf hinzu, und kennzeichne die Version bis zur Live-Abnahme als Pre-release. Die für GitHub automatisch erzeugten Quellcodearchive musst du nicht selbst hochladen.

Die detaillierte englische [Release-Checkliste](RELEASING.md) erklärt Versionsabgleich, Hash-Prüfung, Build-Metadaten und die Freigabe. Die drei eingebundenen echten Screenshots zeigen v0.1.4, nicht einen frisch geprüften v0.1.5-Build. Bei Gelegenheit durch neue, anonymisierte Screenshots ersetzen.

Die bisherige .git-Historie bleibt bestehen. Falls jemals echte Credentials veröffentlicht wurden, diese sofort rotieren und die betroffenen historischen Commits nach GitHub-Anleitung bereinigen. Entfernen einer Datei im neuen Commit macht alte Commits nicht privat.
