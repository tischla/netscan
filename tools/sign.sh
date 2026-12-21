#!/bin/sh
# Signiert eine Datei mit dem Zertifikat aus SIGN_PFX (Base64) / SIGN_PFX_PASSWORD (GitHub-Secrets).
set -e
F="$1"
T=${RUNNER_TEMP:-/tmp}
echo "$SIGN_PFX" | base64 -d > "$T/cert.pfx"
printf '%s' "$SIGN_PFX_PASSWORD" > "$T/pass.txt"
osslsigncode sign -pkcs12 "$T/cert.pfx" -readpass "$T/pass.txt" \
  -n "NetScan" -i "https://github.com/tischla/netscan" -h sha256 \
  -ts http://timestamp.digicert.com -in "$F" -out "$F.signed"
mv "$F.signed" "$F"
rm -f "$T/cert.pfx" "$T/pass.txt"
osslsigncode verify -in "$F" || true
