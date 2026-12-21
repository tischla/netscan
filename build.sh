#!/bin/sh
# Baut NetScan.exe (.NET Framework 4.8) ohne Visual Studio, z. B. unter Linux mit .NET-SDK + Mono-Referenzassemblies.
M=${MONO_REF:-/usr/lib/mono/4.8-api}
DOTNET_ROOT_DIR=$(dirname "$(readlink -f "$(command -v dotnet)")")
VBC=${VBC:-$(ls -d "$DOTNET_ROOT_DIR"/sdk/*/Roslyn/bincore/vbc.dll 2>/dev/null | sort -V | tail -1)}
[ -f "$VBC" ] || { echo "vbc.dll nicht gefunden (dotnet SDK installiert?)"; exit 1; }
[ -f "$M/System.Windows.Forms.dll" ] || { echo "Referenzassemblies fehlen: $M (Paket mono-devel)"; exit 1; }
set -e
OUT=${1:-bin/net48}
ICON=${ICON:-NetScan.ico}
mkdir -p "$OUT"
dotnet "$VBC" -nologo -noconfig -nostdlib -target:winexe -out:"$OUT/NetScan.exe" -optimize+ \
 -optionstrict+ -optioninfer+ -optionexplicit+ -langversion:latest -nowarn:42351 \
 -sdkpath:$M -r:$M/mscorlib.dll -r:$M/System.dll -r:$M/System.Core.dll -r:$M/System.Xml.dll -r:$M/System.Xml.Linq.dll \
 -r:$M/System.Drawing.dll -r:$M/System.Windows.Forms.dll -vbruntime* \
 -imports:Microsoft.VisualBasic,System,System.Collections.Generic,System.Linq,System.Threading.Tasks,System.Xml.Linq \
 -resource:CHANGELOG.md,NetScan.CHANGELOG.md -resource:icons/netscan_256.png,NetScan.logo256.png -win32manifest:app.manifest ${ICON:+-win32icon:$ICON} -rootnamespace:NetScan -main:NetScan.Program *.vb && cp NetScan.exe.config "$OUT/"
