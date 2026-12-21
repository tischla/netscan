Imports System.IO
Imports System.Net
Imports System.Reflection
Imports System.Text.RegularExpressions

''' <summary>Version des Programms, Änderungsliste und Abfrage der neuesten Version auf GitHub.</summary>
Public NotInheritable Class UpdateChecker

    Private Sub New()
    End Sub

    Public Const RepoUrl As String = "https://github.com/tischla/netscan"
    Public Const ReleasesUrl As String = RepoUrl & "/releases"
    Private Const ApiLatest As String = "https://api.github.com/repos/tischla/netscan/releases/latest"

    ''' <summary>Anzeigeversion, z. B. "1.1.0" (aus dem Git-Tag beim Build).</summary>
    Public Shared ReadOnly Property CurrentVersionText As String
        Get
            Dim a = Assembly.GetExecutingAssembly()
            Dim info = a.GetCustomAttributes(GetType(AssemblyInformationalVersionAttribute), False).
                         Cast(Of AssemblyInformationalVersionAttribute)().FirstOrDefault()
            Return If(info IsNot Nothing, info.InformationalVersion, a.GetName().Version.ToString(3))
        End Get
    End Property

    Public Shared ReadOnly Property CurrentVersion As Version
        Get
            Return Assembly.GetExecutingAssembly().GetName().Version
        End Get
    End Property

    Public Shared ReadOnly Property IsDevBuild As Boolean
        Get
            Return CurrentVersion.Major = 0 AndAlso CurrentVersion.Minor = 0
        End Get
    End Property

    ''' <summary>Eingebettete CHANGELOG.md als Text.</summary>
    Public Shared Function Changelog() As String
        Try
            Using s = Assembly.GetExecutingAssembly().GetManifestResourceStream("NetScan.CHANGELOG.md")
                If s Is Nothing Then Return ""
                Using r As New StreamReader(s, Text.Encoding.UTF8)
                    Return r.ReadToEnd()
                End Using
            End Using
        Catch
            Return ""
        End Try
    End Function

    Public Class LatestRelease
        Public Property Version As Version
        Public Property Tag As String = ""
        Public Property Url As String = ""
        Public Property Notes As String = ""
    End Class

    ''' <summary>Neueste Version von GitHub; Nothing bei Fehler/kein Netz. Zeitlimit 6 s.</summary>
    Public Shared Async Function GetLatestAsync() As Task(Of LatestRelease)
        Try
            ServicePointManager.SecurityProtocol = ServicePointManager.SecurityProtocol Or SecurityProtocolType.Tls12
            Dim req = DirectCast(WebRequest.Create(ApiLatest), HttpWebRequest)
            req.UserAgent = "NetScan/" & CurrentVersionText
            req.Accept = "application/vnd.github+json"
            req.Timeout = 6000
            Dim respTask = req.GetResponseAsync()
            If Await Task.WhenAny(respTask, Task.Delay(6000)) IsNot respTask Then
                req.Abort()
                Return Nothing
            End If
            Using resp = Await respTask
                Using r As New StreamReader(resp.GetResponseStream(), Text.Encoding.UTF8)
                    Dim json = Await r.ReadToEndAsync()
                    Dim tag = JsonString(json, "tag_name")
                    Dim v As Version = Nothing
                    If Not Version.TryParse(tag.TrimStart("v"c, "V"c), v) Then Return Nothing
                    Return New LatestRelease With {.Version = v, .Tag = tag, .Url = JsonString(json, "html_url"),
                                                   .Notes = JsonString(json, "body")}
                End Using
            End Using
        Catch
            Return Nothing
        End Try
    End Function

    Public Shared Function IsNewer(latest As LatestRelease) As Boolean
        If latest Is Nothing OrElse latest.Version Is Nothing Then Return False
        Dim cur = CurrentVersion
        Return New Version(latest.Version.Major, latest.Version.Minor, Math.Max(0, latest.Version.Build)) >
               New Version(cur.Major, cur.Minor, Math.Max(0, cur.Build))
    End Function

    ' einfacher JSON-Feldleser (genügt für die GitHub-Antwort, kein JSON-Paket nötig)
    Private Shared Function JsonString(json As String, key As String) As String
        Dim m = Regex.Match(json, """" & Regex.Escape(key) & """\s*:\s*""((?:\\.|[^""\\])*)""")
        If Not m.Success Then Return ""
        Return Regex.Unescape(m.Groups(1).Value)
    End Function
End Class
