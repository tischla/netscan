# NetScan – kleines nmap-Frontend für Inbetriebnahmen

Scannt einen Adressbereich mit nmap und zeigt aktive Hosts mit offenen Ports in einer aufklappbaren Liste.

![NetScan](docs/screenshot.png)

**Download:** [neueste Version (Setup oder portable ZIP)](https://github.com/tischla/netscan/releases/latest)

Doppelklick auf einen Port öffnet die passende Verbindung:

| Port / Dienst                         | Aktion                      |
|---------------------------------------|-----------------------------|
| 443, 4443, 8443, 9443, `https*`       | Browser `https://ip[:port]` |
| 80, 81, 8000, 8008, 8080, 8081, 8090, 8888, `http*` | Browser `http://ip[:port]` |
| 3389                                  | `mstsc /v:ip`               |
| 22                                    | `ssh user@ip` in cmd        |
| 23                                    | `telnet ip port`            |

Hosts erscheinen schon während des Scans (offene Ports sofort, übrige Hosts gruppenweise).
Am Ende wird das vollständige nmap-XML übernommen.

Die Liste hat verschiebbare Spalten (Adresse, Name, MAC, Hersteller, Ports/Link); die Breiten werden gespeichert.
Hosts sind eingeklappt; ein „+“ gibt es nur bei Hosts mit offenen Ports.
Aufklappen per Klick auf „+“, Doppelklick auf die Host-Zeile, Enter oder Pfeil rechts/links.

Rechtsklick auf einen Host: http/https/RDP auch ohne erkannten Port, `ping -t`, IP kopieren.
"Liste kopieren" legt eine Tabelle (Tab-getrennt) in die Zwischenablage, für Excel oder die Übergabedoku.
"XML speichern" sichert das nmap-Ergebnis.

## Weitere Funktionen
- **Netzwerke ▾:** listet die Netze dieses PCs – LAN/WLAN mit Gateway zuerst (★), dann über VPN geroutete Netze
  (z. B. FortiClient-Split-Tunnel, aus `route print`), zuletzt virtuelle Netze (Hyper-V, WSL, Docker).
  Klick übernimmt das Netz, Strg+Klick fügt es hinzu; bei großen Netzen wird zusätzlich das eigene /24 angeboten.
  Optional wird beim Start das erste Netz eingetragen.
- **Genauer scannen (Rechtsklick oder Strg+D):** Detail-Scan eines Geräts in eigenem Fenster – Top-1000-Ports mit
  Dienstversionen, alle 65535 Ports, Skripte (Webseitentitel, Zertifikate, SMB), Betriebssystem bzw. UDP-Dienste
  (SNMP, KNX, BACnet …; diese beiden brauchen Administratorrechte, NetScan fragt dann nach).
  Gefundene Ports und Versionen kommen in die Liste.
- **Mehrere Bereiche:** durch Leerzeichen, `;` oder `, ` trennen, z. B. `10.1.1.0/24; 10.1.2.0/24`.
- **Verlauf:** die letzten 30 Bereiche werden gespeichert und beim Tippen vorgeschlagen (Pfeil = Liste).
- **Fortschrittsbalken:** Zieladressen werden vorab per `nmap -sL` gezählt (sendet keine Pakete).
- **Erweitert:** nmap-Optionen, nmap-Pfad (ändern) und ausgeführter Befehl, standardmäßig ausgeblendet.
- **Gerätetyp:** Icon + Spalte „Typ“, geschätzt aus MAC-Hersteller, Ports und Name (Heuristik in `DeviceTypes.vb`).
- **Sortieren:** Klick auf einen Spaltenkopf (nochmal = umgekehrt). IP und MAC werden numerisch sortiert.
- **Filter (Strg+F):** blendet alles aus, was nicht passt (IP, Name, MAC, Hersteller, Typ, Port, Dienst);
  mehrere Begriffe = alle müssen passen; Esc leert. Kopieren und Bericht nehmen die gefilterte Liste.
- **Vergleichen:** Liste bleibt beim nächsten Scan stehen; danach grün = neu, rot = nicht mehr erreichbar,
  orange = Ports/MAC geändert (Spalte „Änderung“). Nur Adressen im neuen Bereich; Ports nur bei gleicher Portliste.
- **Info / Version (F1 oder Klick auf die Version rechts unten):** Version, nmap-Version, Änderungen, Link zu GitHub.
  Beim Start wird geprüft, ob auf GitHub eine neuere Version liegt (abschaltbar: `CheckUpdates=0` in der settings.ini).
- **Datei ▾:** Scan speichern (Strg+S) und öffnen (Strg+O) als `.netscan`-Datei; „Mit gespeichertem Scan vergleichen“
  markiert die Unterschiede zwischen angezeigtem Stand und Datei. Ein geöffneter Scan dient auch als Basis für „Vergleichen“.
- **Verlauf bearbeiten:** über Datei oder Netzwerke ▾ – Einträge löschen/ändern, Kommentare nach `#`, Import/Export.
  Umschalt+Entf in der aufgeklappten Auswahlliste entfernt einen Eintrag direkt.
- **Bericht:** HTML-Bericht im Browser, drucken oder als PDF speichern.

## nmap finden
Reihenfolge: eingestellter Pfad → PATH → `C:\Program Files (x86)\Nmap` → `C:\Program Files\Nmap`.
Wird nichts gefunden, fragt NetScan: nmap.exe auswählen (wird gespeichert) oder Download-Seite öffnen.

## Voraussetzungen
- nmap für Windows inkl. Npcap (der Zenmap-Installer bringt beides mit).
  nmap.exe wird im PATH bzw. unter `C:\Program Files (x86)\Nmap` gesucht, sonst fragt das Programm danach.
- Visual Studio mit .NET-Desktop-Workload. Das Projekt zielt auf **.NET 10**.
  Bei einer älteren VS-Version in `NetScan.vbproj` `net10.0-windows` durch `net8.0-windows` ersetzen.

## Bauen
- Ohne Visual Studio (.NET Framework 4.8, eine EXE): `./build.sh` (siehe Skript).
- `NetScan.vbproj` in Visual Studio öffnen, F5.
- Oder auf der Kommandozeile eine einzelne EXE erzeugen:
  `dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true`
  (Ergebnis unter `bin\Release\net10.0-windows\win-x64\publish\NetScan.exe`)

## Aufruf
Der ausgeführte nmap-Befehl steht in der Zeile über dem Baum, z. B.:

    nmap -n -PE -p 22,23,80,443,502,1883,3389,5900,8080,8443,8883 -T4 --stats-every 2s -oX "%TEMP%\netscan_….xml" 10.1.1.0/24

- **nmap-Optionen** (Standard `-PE`): legt fest, wie Hosts erkannt werden. Tooltip zeigt Beispiele.
  `-PE` = nur ICMP-Echo, über FortiClient/VPN zuverlässig. Für Geräte ohne Ping-Antwort `-PE -PS80,443,502`
  (nicht verwenden, wenn die Firewall TCP-Handshakes selbst beantwortet).
  `-sn` wird automatisch entfernt, weil sonst keine Ports geprüft werden.
- **Namen:** nmap selbst läuft immer mit `-n`. Ist „Namen auflösen“ aktiv, fragt NetScan die Namen
  parallel über den Windows-Resolver ab (DNS-PTR, LLMNR, NetBIOS – wie `ping -a`).
  Geräte ohne DNS-Eintrag (z. B. statische IPs, Router ohne DHCP-Registrierung) bleiben ohne Namen.
- **MAC/Hersteller:** nmap liefert die MAC nur im selben Layer-2-Netz (ARP, z. B. vor Ort am Switch).
  Über VPN/Router kommt keine MAC an. Die Option **NetBIOS (Name/MAC)** (`--script nbstat`, UDP 137)
  holt Name und MAC trotzdem, aber nur von Windows-/Samba-Geräten.
- Nur TCP-Ports. KNXnet/IP (UDP 3671) wird nicht erfasst.

Einstellungen (letzter Bereich, Ports, Optionen, SSH-Benutzer) liegen in `%APPDATA%\NetScan\settings.ini`.

## Signieren / automatischer Build
Siehe [SIGNING.md](SIGNING.md).

## Installation
Im Release liegen zwei Varianten:
- **NetScan-Setup-x.y.z.exe** – Installer: Startmenü-Eintrag, optional Desktop-Symbol, Deinstallation über
  *Einstellungen → Apps*. Ohne Adminrechte installierbar (nur für den aktuellen Benutzer) oder für alle Benutzer.
  Stille Installation, z. B. für Softwareverteilung: `NetScan-Setup-x.y.z.exe /VERYSILENT /ALLUSERS /TASKS=desktopicon`
- **NetScan-x.y.z-portable.zip** – nur die EXE, ohne Installation.

Neues Release: `git tag v1.0.0 && git push origin v1.0.0` – der Workflow baut EXE und Setup und legt das Release an.
