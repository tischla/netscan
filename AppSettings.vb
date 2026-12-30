Imports System.IO

''' <summary>Einfache Einstellungen in %APPDATA%\NetScan\settings.ini (Schlüssel=Wert).</summary>
Public Class AppSettings
    Public Property Target As String = "192.168.1.0/24"
    Public Property Ports As String = "22,23,80,443,502,1883,3389,5900,8080,8443,8883"
    Public Property Extra As String = "-PE"
    Public Property ResolveDns As Boolean = False
    Public Property NetBios As Boolean = False
    Public Property ColumnWidths As String = ""
    Public Property ShowAdvanced As Boolean = False
    Public Property CompareWithLast As Boolean = True
    Public Property CheckUpdates As Boolean = True
    Public Property PrefillNetwork As Boolean = False
    Public Property ReportTitle As String = ""
    ' zuletzt gescannte Bereiche, neueste zuerst
    Public Property History As New List(Of String)
    Public Const MaxHistory As Integer = 30

    Public Sub AddHistory(target As String)
        If String.IsNullOrWhiteSpace(target) Then Return
        ' gleicher Bereich schon vorhanden (evtl. mit Kommentar)? Dann diesen Eintrag nach oben holen
        Dim norm = NmapRunner.NormalizeTarget(target)
        If Not target.Contains("#") Then
            Dim existing = History.FirstOrDefault(Function(x) NmapRunner.NormalizeTarget(x) = norm)
            If existing IsNot Nothing Then target = existing
        End If
        History.RemoveAll(Function(x) NmapRunner.NormalizeTarget(x) = norm)
        History.Insert(0, target)
        If History.Count > MaxHistory Then History.RemoveRange(MaxHistory, History.Count - MaxHistory)
    End Sub
    Public Property NmapPath As String = ""
    Public Property SshUser As String = ""

    Private Shared ReadOnly Property FilePath As String
        Get
            Return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                "NetScan", "settings.ini")
        End Get
    End Property

    Public Shared Function Load() As AppSettings
        Dim s As New AppSettings()
        Try
            If Not File.Exists(FilePath) Then Return s
            For Each line In File.ReadAllLines(FilePath)
                Dim i = line.IndexOf("="c)
                If i <= 0 Then Continue For
                Dim k = line.Substring(0, i).Trim()
                Dim v = line.Substring(i + 1).Trim()
                Select Case k
                    Case "Target" : s.Target = v
                    Case "Ports" : s.Ports = v
                    Case "Extra" : s.Extra = v
                    Case "ResolveDns" : s.ResolveDns = (v = "1")
                    Case "NetBios" : s.NetBios = (v = "1")
                    Case "ColumnWidths" : s.ColumnWidths = v
                    Case "ShowAdvanced" : s.ShowAdvanced = (v = "1")
                    Case "CompareWithLast" : s.CompareWithLast = (v = "1")
                    Case "CheckUpdates" : s.CheckUpdates = (v = "1")
                    Case "PrefillNetwork" : s.PrefillNetwork = (v = "1")
                    Case "ReportTitle" : s.ReportTitle = v
                    Case "History" : s.History = v.Split({"|"c}, StringSplitOptions.RemoveEmptyEntries).ToList()
                    Case "NmapPath" : s.NmapPath = v
                    Case "SshUser" : s.SshUser = v
                End Select
            Next
        Catch
            ' defekte Datei -> Standardwerte
        End Try
        Return s
    End Function

    Public Sub Save()
        Try
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath))
            File.WriteAllLines(FilePath, {
                "Target=" & Target,
                "Ports=" & Ports,
                "Extra=" & Extra,
                "ResolveDns=" & If(ResolveDns, "1", "0"),
                "NetBios=" & If(NetBios, "1", "0"),
                "ColumnWidths=" & ColumnWidths,
                "ShowAdvanced=" & If(ShowAdvanced, "1", "0"),
                "CompareWithLast=" & If(CompareWithLast, "1", "0"),
                "CheckUpdates=" & If(CheckUpdates, "1", "0"),
                "PrefillNetwork=" & If(PrefillNetwork, "1", "0"),
                "ReportTitle=" & ReportTitle,
                "History=" & String.Join("|", History),
                "NmapPath=" & NmapPath,
                "SshUser=" & SshUser
            })
        Catch
        End Try
    End Sub
End Class
