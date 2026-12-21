<#
  Erstellt ein selbst ausgestelltes Code-Signing-Zertifikat für NetScan.
  Ausführen in PowerShell (keine Adminrechte nötig):
      .\New-NetScanCert.ps1 -Name "nebukAD"
  Ergebnis im aktuellen Ordner:
      NetScan-Signing.pfx      privater Schlüssel (geheim halten!) -> GitHub-Secret SIGN_PFX
      NetScan-Signing.cer      öffentliches Zertifikat -> an Kollegen verteilen
      NetScan-Signing.pfx.b64  PFX als Base64 zum Einfügen in das GitHub-Secret
#>
param(
    [string]$Name = "nebukAD",
    [int]$Years = 5
)

$cert = New-SelfSignedCertificate -Type CodeSigningCert `
    -Subject "CN=$Name NetScan Code Signing" `
    -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 `
    -KeyExportPolicy Exportable `
    -NotAfter (Get-Date).AddYears($Years) `
    -CertStoreLocation Cert:\CurrentUser\My

$pw = Read-Host "Passwort für die PFX-Datei" -AsSecureString
Export-PfxCertificate -Cert $cert -FilePath .\NetScan-Signing.pfx -Password $pw | Out-Null
Export-Certificate    -Cert $cert -FilePath .\NetScan-Signing.cer | Out-Null
[Convert]::ToBase64String([IO.File]::ReadAllBytes("$PWD\NetScan-Signing.pfx")) | Set-Content .\NetScan-Signing.pfx.b64 -NoNewline

Write-Host "Fertig. Fingerabdruck: $($cert.Thumbprint)"
Write-Host "Zertifikat aus dem eigenen Speicher entfernen (optional): Remove-Item Cert:\CurrentUser\My\$($cert.Thumbprint)"
