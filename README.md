# DL9LA Zeit

Kleines Programm für Windows, das die Uhr deines PCs im Hintergrund genau hält. Gedacht für FT8 und andere digitale Betriebsarten, bei denen die Zeit stimmen muss.

*Small Windows program that keeps your PC clock accurate in the background via NTP, made for FT8 and other digital modes. The user interface is in German.*

![DL9LA Zeit](bilder/uebersicht.png)

- Zeigt auf einen Blick, wie genau deine Uhr geht und ob das für FT8 reicht
- Uhr mit dem 15-Sekunden-Takt von FT8
- Führt die Uhr sanft nach, ohne Sprünge. Nur bei großen Abweichungen wird sie gestellt
- Fragt mehrere Zeitserver und glaubt nur der Mehrheit. Spinnt einer, wird er übergangen
- Lernt, wie falsch die Uhr deines PCs von allein läuft, und gleicht das aus
- Läuft als Dienst und startet mit dem PC, auch bevor sich jemand anmeldet
- Helles und dunkles Aussehen

## Installieren

1. Unter [Releases](../../releases/latest) die ZIP-Datei herunterladen, zum Beispiel `DL9LA-Zeit-1.2.zip`.
2. ZIP-Datei entpacken (Rechtsklick, „Alle extrahieren“).
3. Die Setup-Datei darin mit Doppelklick öffnen und den Anweisungen folgen.

Das Programm hat noch keine digitale Signatur. Windows kann deshalb vor einem unbekannten Programm warnen: „Weitere Informationen“, dann „Trotzdem ausführen“. Lade es bitte nur hier herunter.

### Wenn schon ein anderes Programm die Uhr stellt

Zwei Programme gleichzeitig arbeiten gegeneinander. Der Installer erkennt NetTime, den Zeitdienst von Windows und Meinberg NTP und fragt, ob er sie abschalten soll. Gelöscht wird dabei nichts. Wenn du DL9LA Zeit wieder deinstallierst, werden sie so eingeschaltet, wie sie vorher waren.

## Bedienen

- **Symbol neben der Uhr:** grün heißt genau, gelb mäßig, rot zu ungenau für FT8. Ein Klick öffnet das Fenster.
- **Fenster schließen:** Der Dienst läuft weiter.
- **Zeitserver:** bis zu acht, die Reihenfolge legst du fest. Genommen wird der oberste, der mit der Mehrheit übereinstimmt.
- **Einstellungen:** wie oft abgeglichen wird, ab wann die Uhr gestellt statt nachgeführt wird, Farben, Symbol beim Anmelden. Beim Speichern fragt Windows nach Administratorrechten, weil die Uhr für alle Benutzer gilt.
- **Protokoll:** zeigt jeden Abgleich.
- **Neue Version:** einfach darüber installieren, die Einstellungen bleiben.
- **Entfernen:** in Windows unter „Apps“ oder „Programme und Features“.

Voreingestellt sind `zeit.dl9la.de`, drei Server der Physikalisch-Technischen Bundesanstalt (`ptbtime1` bis `ptbtime3.ptb.de`) und `time.cloudflare.com`.

## Was getestet ist

- **Windows 11:** läuft
- **Windows Server 2022 und 2025:** Installieren, Nachführen und Deinstallieren im automatischen Test

Ungetestet, also dafür gebaut, aber noch von niemandem ausprobiert:

- **Windows 7, 8.1 und 10.** Bei Windows 7 muss Service Pack 1 drauf sein
- Ruhezustand und Standby

Läuft es bei dir, oder läuft es nicht? Eine kurze Meldung unter [Issues](../../issues) hilft allen weiter.

## Mac und Linux

Das Programm gibt es nur für Windows. Mac und Linux halten die Uhr von Haus aus schon genau genug, dort reicht es, den Zeitserver einzutragen.

**Mac:** Im Terminal eingeben, danach das Mac-Passwort:

    sudo systemsetup -setnetworktimeserver zeit.dl9la.de

Oder von Hand: „Systemeinstellungen“, „Allgemein“, „Datum & Uhrzeit“, „Datum und Uhrzeit automatisch einstellen“ einschalten, daneben auf den Knopf klicken und `zeit.dl9la.de` eintragen.

**Linux** mit systemd-timesyncd, zum Beispiel Debian, Raspberry Pi OS und Ubuntu bis 24.04:

    sudo mkdir -p /etc/systemd/timesyncd.conf.d
    printf '[Time]\nNTP=zeit.dl9la.de ptbtime1.ptb.de\n' | sudo tee /etc/systemd/timesyncd.conf.d/zeit.conf
    sudo systemctl restart systemd-timesyncd

Ob es klappt, zeigt `timedatectl timesync-status`.

**Linux** mit chrony, zum Beispiel Fedora: in `/etc/chrony.conf` (bei Debian und Ubuntu `/etc/chrony/chrony.conf`) diese Zeile ergänzen und chrony neu starten:

    server zeit.dl9la.de iburst prefer

## Datenschutz

Das Programm fragt nur die eingetragenen Zeitserver nach der Uhrzeit. Diese sehen dabei wie bei jeder Internetverbindung deine IP-Adresse. Sonst wird nichts verschickt, auch nicht die Uhrzeit deines PCs. Es sucht nicht selbst nach neuen Versionen.

| Was | Wo |
|---|---|
| Programm und Protokoll | `C:\Program Files\DL9LA Zeit` |
| Einstellungen | Registry, `HKEY_LOCAL_MACHINE\SOFTWARE\DL9LA-Zeit` |
| Farben und Symbol | Registry, `HKEY_CURRENT_USER\Software\DL9LA-Zeit` |

## Selbst bauen

Mit dem .NET SDK (8 oder neuer) und [NSIS](https://nsis.sourceforge.io), unter Linux oder in Git Bash unter Windows:

    bash bauen.sh fertig

Dieselbe Programmdatei läuft mit dem .NET Framework 3.5 von Windows 7 und mit dem .NET Framework 4 von Windows 8 bis 11. Bei jeder Änderung am Quelltext baut GitHub das Programm und probiert den Installer unter Windows Server 2022 und 2025 aus: installieren, nachführen, darüber installieren, deinstallieren (`test/windows.ps1`).

## Lizenz

Der Quelltext steht unter der [MIT-Lizenz](LICENSE), das Programm enthält keine fremden Bibliotheken. Der Installer ist mit NSIS gebaut (zlib/libpng-Lizenz).
