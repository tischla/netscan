Imports System.Text.RegularExpressions

''' <summary>Eine Information aus der laufenden nmap-Ausgabe.</summary>
Public Class LiveUpdate
    Public Property Ip As String = ""
    Public Property Hostname As String = ""
    Public Property Mac As String = ""
    Public Property Vendor As String = ""
    Public Property Port As PortInfo
    Public Property Percent As String = ""
    ' aus "Stats:"-Zeilen: fertige Hosts und Hosts in Bearbeitung (-1 = keine Angabe)
    Public Property Completed As Integer = -1
    Public Property Undergoing As Integer = -1
End Class

''' <summary>Wertet die normale nmap-Ausgabe (mit -v) Zeile für Zeile aus.</summary>
Public Class NmapLiveParser
    Private currentIp As String = ""

    Private Shared ReadOnly RxPercent As New Regex("About ([\d\.]+)% done")
    Private Shared ReadOnly RxStats As New Regex("(\d+) hosts completed \(\d+ up\), (\d+) undergoing")
    Private Shared ReadOnly RxDiscovered As New Regex("^Discovered open port (\d+)/(tcp|udp) on (\S+)")
    Private Shared ReadOnly RxReport As New Regex("^Nmap scan report for (?:(\S+) \(([^)]+)\)|(\S+))\s*$")
    Private Shared ReadOnly RxMac As New Regex("^MAC Address: ([0-9A-Fa-f:]{17})(?: \((.*)\))?")
    Private Shared ReadOnly RxPort As New Regex("^(\d+)/(tcp|udp)\s+open\s+(\S+)?")

    ''' <summary>Liefert Nothing, wenn die Zeile nichts Verwertbares enthält.</summary>
    Public Function Parse(line As String) As LiveUpdate
        If String.IsNullOrEmpty(line) Then
            currentIp = ""
            Return Nothing
        End If

        Dim m = RxPercent.Match(line)
        If m.Success Then Return New LiveUpdate With {.Percent = m.Groups(1).Value}

        m = RxStats.Match(line)
        If m.Success Then
            Return New LiveUpdate With {.Completed = CInt(m.Groups(1).Value), .Undergoing = CInt(m.Groups(2).Value)}
        End If

        m = RxDiscovered.Match(line)
        If m.Success Then
            Return New LiveUpdate With {
                .Ip = m.Groups(3).Value,
                .Port = New PortInfo With {.Port = CInt(m.Groups(1).Value), .Protocol = m.Groups(2).Value}}
        End If

        If line.StartsWith("Nmap scan report for ") Then
            currentIp = ""
            If line.Contains("[host down") Then Return Nothing
            m = RxReport.Match(line)
            If Not m.Success Then Return Nothing
            If m.Groups(2).Success AndAlso m.Groups(2).Value <> "" Then
                currentIp = m.Groups(2).Value
                Return New LiveUpdate With {.Ip = currentIp, .Hostname = m.Groups(1).Value}
            End If
            currentIp = m.Groups(3).Value
            Return New LiveUpdate With {.Ip = currentIp}
        End If

        If currentIp = "" Then Return Nothing

        m = RxMac.Match(line)
        If m.Success Then
            Dim v = m.Groups(2).Value
            Return New LiveUpdate With {
                .Ip = currentIp,
                .Mac = m.Groups(1).Value.ToUpperInvariant(),
                .Vendor = If(v.Equals("Unknown", StringComparison.OrdinalIgnoreCase), "", v)}
        End If

        m = RxPort.Match(line)
        If m.Success Then
            Return New LiveUpdate With {
                .Ip = currentIp,
                .Port = New PortInfo With {.Port = CInt(m.Groups(1).Value), .Protocol = m.Groups(2).Value,
                                           .Service = m.Groups(3).Value}}
        End If
        Return Nothing
    End Function
End Class
