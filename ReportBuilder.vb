Imports System.Net
Imports System.Text

''' <summary>Erzeugt einen druckbaren HTML-Bericht (Browser: Drucken bzw. "Als PDF speichern").</summary>
Public NotInheritable Class ReportBuilder

    Private Sub New()
    End Sub

    Public Shared Function Build(title As String, target As String, command As String, scanTime As DateTime,
                                 hosts As List(Of HostInfo), Optional filter As String = "") As String
        Dim sb As New StringBuilder()
        sb.AppendLine("<!DOCTYPE html><html lang=""de""><head><meta charset=""utf-8"">")
        sb.AppendLine("<title>" & E(If(title <> "", title, "Netzwerkscan")) & "</title>")
        sb.AppendLine("<style>
@page { size: A4 landscape; margin: 12mm; }
body { font-family: 'Segoe UI', Arial, sans-serif; font-size: 10pt; color: #1f2937; margin: 24px; }
h1 { font-size: 16pt; margin: 0 0 4px 0; }
.meta { color: #4b5563; margin-bottom: 14px; }
.meta td { padding: 1px 14px 1px 0; vertical-align: top; }
.meta code { font-size: 8.5pt; word-break: break-all; }
table.hosts { border-collapse: collapse; width: 100%; }
table.hosts th { text-align: left; background: #e5e7eb; border-bottom: 2px solid #9ca3af; padding: 4px 6px; }
table.hosts td { border-bottom: 1px solid #e5e7eb; padding: 3px 6px; vertical-align: top; }
table.hosts tr { page-break-inside: avoid; }
td.ip, td.mac { font-family: Consolas, monospace; white-space: nowrap; }
.port { white-space: nowrap; }
.muted { color: #9ca3af; }
.summary { margin-top: 12px; color: #4b5563; }
.noprint { margin-bottom: 14px; }
tr.new td { background: #dcfce7; } tr.gone td { background: #fee2e2; color: #991b1b; } tr.changed td { background: #fef3c7; }
@media print { tr.new td, tr.gone td, tr.changed td { -webkit-print-color-adjust: exact; print-color-adjust: exact; } }
@media print { .noprint { display: none; } body { margin: 0; } }
</style></head><body>")
        sb.AppendLine("<div class=""noprint""><button onclick=""window.print()"">Drucken / als PDF speichern</button></div>")
        sb.AppendLine("<h1>" & E(If(title <> "", title, "Netzwerkscan")) & "</h1>")
        sb.AppendLine("<table class=""meta"">")
        sb.AppendLine("<tr><td>Datum</td><td>" & scanTime.ToString("dd.MM.yyyy HH:mm") & "</td></tr>")
        sb.AppendLine("<tr><td>Bereich</td><td>" & E(target) & "</td></tr>")
        sb.AppendLine("<tr><td>Aktive Hosts</td><td>" & hosts.Count & If(filter <> "", " (gefiltert: " & E(filter) & ")", "") & "</td></tr>")
        sb.AppendLine("<tr><td>Befehl</td><td><code>" & E(command) & "</code></td></tr>")
        sb.AppendLine("</table>")

        Dim withChange = hosts.Any(Function(x) x.Change <> ChangeState.None)
        sb.AppendLine("<table class=""hosts""><thead><tr><th>IP-Adresse</th><th>Typ</th><th>Name</th><th>MAC</th><th>Hersteller</th><th>Offene Ports</th>" &
                      If(withChange, "<th>Änderung</th>", "") & "</tr></thead><tbody>")
        For Each h In hosts
            Dim portsHtml = If(h.Ports.Count = 0, "<span class=""muted"">–</span>",
                String.Join(", ", h.Ports.Select(Function(p) "<span class=""port"">" & p.Port & If(p.Service <> "", " " & E(p.Service), "") & "</span>")))
            Dim cls = Select_Class(h.Change)
            sb.Append("<tr" & If(cls <> "", " class=""" & cls & """", "") & "><td class=""ip"">").Append(E(h.Ip)).Append("</td>")
            sb.Append("<td>").Append(E(DeviceTypes.DisplayName(DeviceTypes.Classify(h)))).Append("</td>")
            sb.Append("<td>").Append(E(h.Name)).Append("</td>")
            sb.Append("<td class=""mac"">").Append(E(h.Mac)).Append("</td>")
            sb.Append("<td>").Append(E(h.Vendor)).Append("</td>")
            sb.Append("<td>").Append(portsHtml).Append("</td>")
            If withChange Then sb.Append("<td>").Append(E(h.ChangeText)).Append("</td>")
            sb.AppendLine("</tr>")
        Next
        sb.AppendLine("</tbody></table>")

        Dim byKind = hosts.GroupBy(Function(h) DeviceTypes.Classify(h)).
                           Where(Function(g) g.Key <> DeviceKind.Unknown).
                           OrderByDescending(Function(g) g.Count()).
                           Select(Function(g) $"{DeviceTypes.DisplayName(g.Key)}: {g.Count()}")
        If byKind.Any() Then sb.AppendLine("<div class=""summary"">" & E(String.Join("  ·  ", byKind)) & "</div>")
        sb.AppendLine("<div class=""summary"">Gerätetyp ist eine Schätzung aus Hersteller, Ports und Name. Erstellt mit NetScan.</div>")
        sb.AppendLine("</body></html>")
        Return sb.ToString()
    End Function

    Private Shared Function Select_Class(c As ChangeState) As String
        Select Case c
            Case ChangeState.New : Return "new"
            Case ChangeState.Gone : Return "gone"
            Case ChangeState.Changed : Return "changed"
            Case Else : Return ""
        End Select
    End Function

    Private Shared Function E(s As String) As String
        Return WebUtility.HtmlEncode(If(s, ""))
    End Function
End Class
