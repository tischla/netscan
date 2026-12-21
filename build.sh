#!/bin/sh
# Baut NetScan.exe (.NET Framework 4.8) ohne Visual Studio, z. B. unter Linux mit .NET-SDK + Mono-Referenzassemblies.
M=${MONO_REF:-/usr/lib/mono/4.8-api}
VBC=$(ls -d /usr/lib/dotnet/sdk/*/Roslyn/bincore/vbc.dll 2>/dev/null | tail -1)
OUT=${1:-bin/net48}
ICON=${ICON:-NetScan.ico}
mkdir -p "$OUT"
dotnet "$VBC" -nologo -noconfig -nostdlib -target:winexe -out:"$OUT/NetScan.exe" -optimize+ \
 -optionstrict+ -optioninfer+ -optionexplicit+ -langversion:latest -nowarn:42351 \
 -sdkpath:$M -r:$M/mscorlib.dll -r:$M/System.dll -r:$M/System.Core.dll -r:$M/System.Xml.dll -r:$M/System.Xml.Linq.dll \
 -r:$M/System.Drawing.dll -r:$M/System.Windows.Forms.dll -vbruntime* \
 -imports:Microsoft.VisualBasic,System,System.Collections.Generic,System.Linq,System.Threading.Tasks,System.Xml.Linq \
 -win32manifest:app.manifest ${ICON:+-win32icon:$ICON} -rootnamespace:NetScan -main:NetScan.Program *.vb && cp NetScan.exe.config "$OUT/"
