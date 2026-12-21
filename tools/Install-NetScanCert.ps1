<#
  Macht das selbst ausgestellte NetScan-Zertifikat auf einem PC vertrauenswürdig.
  Als Administrator ausführen:
      .\Install-NetScanCert.ps1 -Path .\NetScan-Signing.cer
  Danach zeigt Windows bei NetScan.exe den Herausgeber und eine gültige Signatur.
#>
param([Parameter(Mandatory)][string]$Path)
Import-Certificate -FilePath $Path -CertStoreLocation Cert:\LocalMachine\Root            | Out-Null
Import-Certificate -FilePath $Path -CertStoreLocation Cert:\LocalMachine\TrustedPublisher | Out-Null
Write-Host "Zertifikat als Stammzertifikat und vertrauenswürdiger Herausgeber installiert."
