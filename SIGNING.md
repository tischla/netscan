# Signieren von NetScan.exe

## Automatischer Build (GitHub Actions)
`.github/workflows/build.yml` baut die EXE bei jedem Push auf `main`
(Download unter *Actions → letzter Lauf → Artifacts*).
Ein Tag `v*` erzeugt zusätzlich ein Release mit `NetScan.zip`:

    git tag v1.0.0
    git push origin v1.0.0

Sind die Secrets `SIGN_PFX` und `SIGN_PFX_PASSWORD` gesetzt, wird die EXE dabei signiert
(osslsigncode, SHA-256, Zeitstempel von DigiCert).

## Variante A: selbst ausgestelltes Zertifikat (kostenlos, nur für den Kollegenkreis)

1. Zertifikat erstellen (PowerShell, einmalig):

       cd tools
       .\New-NetScanCert.ps1 -Name "nebukAD"

   Ergebnis: `NetScan-Signing.pfx` (geheim), `NetScan-Signing.cer` (öffentlich), `NetScan-Signing.pfx.b64`.

2. In GitHub unter *Settings → Secrets and variables → Actions* anlegen:
   - `SIGN_PFX` = Inhalt von `NetScan-Signing.pfx.b64`
   - `SIGN_PFX_PASSWORD` = das gewählte Passwort

   Die `.pfx`/`.b64` danach sicher ablegen und **nie** ins Repo committen.

3. Auf den PCs der Kollegen das öffentliche Zertifikat einmalig vertrauen (als Administrator):

       .\Install-NetScanCert.ps1 -Path .\NetScan-Signing.cer

   Alternativ per Gruppenrichtlinie verteilen:
   *Computerkonfiguration → Richtlinien → Windows-Einstellungen → Sicherheitseinstellungen →
   Richtlinien für öffentliche Schlüssel* → „Vertrauenswürdige Stammzertifizierungsstellen“
   und „Vertrauenswürdige Herausgeber“.

Ohne diesen Schritt gilt die Signatur auf fremden PCs als nicht vertrauenswürdig.
Die SmartScreen-Warnung bei aus dem Internet geladenen Dateien kann trotzdem erscheinen –
ein selbst ausgestelltes Zertifikat baut keine SmartScreen-Reputation auf.
Abhilfe: Datei über eine Netzwerkfreigabe weitergeben oder ZIP vor dem Entpacken
unter *Eigenschaften → Zulassen* freigeben.

## Variante B: Certum Open Source Code Signing (öffentlich vertrauenswürdig)

Das Zertifikat liegt auf einer Chipkarte (bzw. in der Cloud-Variante bei Certum) und lässt
sich nicht als PFX exportieren – daher wird lokal unter Windows signiert:

    signtool sign /n "Open Source Developer, Roland Jungreithmayr" /fd sha256 ^
        /tr http://time.certum.pl /td sha256 NetScan.exe

`signtool.exe` gehört zum Windows SDK (wird mit Visual Studio installiert).
Ablauf: Release-ZIP von GitHub laden, EXE signieren, signierte ZIP im Release ersetzen.
Prüfen: `Get-AuthenticodeSignature .\NetScan.exe | Format-List Status, SignerCertificate`
