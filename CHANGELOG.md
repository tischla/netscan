# Änderungen

## 1.4.0
- Datei-Menü: Scan speichern (Strg+S) und öffnen (Strg+O) als .netscan-Datei
- „Mit gespeichertem Scan vergleichen“: Unterschiede zwischen angezeigtem Stand und Datei markieren (neu, nicht mehr vorhanden, geändert)
- Verlauf bearbeiten (Datei- und Netzwerke-Menü): Einträge löschen, ändern, Kommentare nach #, Import/Export; Umschalt+Entf in der Auswahlliste entfernt einen Eintrag
- Harmlose nmap-Meldungen (z. B. „OpenSSL legacy provider failed to load“) werden nicht mehr in der Statuszeile angezeigt

## 1.3.0
- Detail-Scan eines Geräts (Rechtsklick „Genauer scannen“ oder Strg+D): Top-1000-Ports mit Dienstversionen, alle Ports, Skripte (Webseitentitel, Zertifikate, SMB …), Betriebssystem, UDP-Dienste (SNMP, KNX, BACnet …)
- Gefundene Ports und Versionen werden in die Liste übernommen; beim Vergleich mit dem letzten Scan zählen sie nicht als Änderung

## 1.2.2
- Netzwerk-Auswahl: VPN-Netze nach Client gruppiert (FortiClient, OpenVPN, WireGuard/UniFi, AnyConnect …) mit Adaptername

## 1.2.1
- Netzwerk-Auswahl: Hängen mehrere Adapter (z. B. LAN und WLAN) im selben Netz, stehen beide in der Zeile

## 1.2.0
- Schaltfläche „Netzwerke“: Netze dieses PCs zur Auswahl – LAN/WLAN zuerst, dann über VPN geroutete Netze, zuletzt virtuelle (Hyper-V, WSL, Docker); Strg+Klick fügt hinzu
- Optional beim Start das aktuelle Netz eintragen
- Leere Zeile in der Eingabeleiste bei schmalem Fenster behoben

## 1.1.0
- Info-Fenster (Version, nmap-Version, Änderungen, Link zu GitHub) – Klick auf die Version rechts unten oder F1
- Prüft beim Start, ob eine neuere Version auf GitHub verfügbar ist, und zeigt das in der Statuszeile an

## 1.0.0
- Scan über nmap mit Live-Anzeige, Fortschrittsbalken und Abbrechen (Esc)
- Mehrere Bereiche, Verlauf mit Vorschlägen beim Tippen, einblendbare Hilfe
- Liste mit verschiebbaren, sortierbaren Spalten (IP und MAC numerisch), Filter (Strg+F)
- Aufklappbare Ports mit Doppelklick-Aktionen: Browser (http/https), RDP, SSH, Telnet
- Namensauflösung über Windows (DNS, LLMNR, NetBIOS) mit Laufanzeige, optional NetBIOS-Abfrage
- MAC-Adresse und Hersteller, Geräteerkennung mit Symbolen
- Vergleich mit dem letzten Scan: neu, nicht mehr erreichbar, geändert
- Bericht zum Drucken bzw. als PDF, Liste kopieren, nmap-XML speichern
- Setup mit Startmenü-Eintrag, optionalem Desktop-Symbol und Deinstallation
