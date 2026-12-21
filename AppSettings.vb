Imports System.IO

''' <summary>Einfache Einstellungen in %APPDATA%\NetScan\settings.ini (Schlüssel=Wert).</summary>
Public Class AppSettings
    Public Property Target As String = "192.168.1.0/24"
    Public Property Ports As String = "22,23,80,443,502,1883,3389,5900,8080,8443,8883"
    Public Property Extra As String = "-PE"
    Public Property ResolveDns As Boolean = False
    Public Property NetBios As Boolean = False
    Public Property ColumnWidths As String = ""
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
                "NmapPath=" & NmapPath,
                "SshUser=" & SshUser
            })
        Catch
        End Try
    End Sub
End Class
