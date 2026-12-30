Imports System.Diagnostics
Imports System.IO
Imports System.Net
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Xml
Imports System.Xml.Linq

Public Enum PortAction
    None
    Http
    Https
    Rdp
    Ssh
    Telnet
End Enum

Public Class PortInfo
    Public Property Port As Integer
    Public Property Protocol As String = "tcp"
    Public Property Service As String = ""
    Public Property Tunnel As String = ""
    ' Produkt/Version aus der Diensterkennung (-sV), z. B. "nginx 1.18.0"
    Public Property Product As String = ""
    ' nur durch einen Detail-Scan gefunden -> beim Vergleich mit dem letzten Scan ignorieren
    Public Property FromDetail As Boolean

    Public ReadOnly Property ServiceText As String
        Get
            Return If(Product <> "", If(Service <> "", Service & " – ", "") & Product, Service)
        End Get
    End Property

    Private Shared ReadOnly HttpsPorts As Integer() = {443, 4443, 8443, 9443}
    Private Shared ReadOnly HttpPorts As Integer() = {80, 81, 8000, 8008, 8080, 8081, 8090, 8888}

    Public ReadOnly Property Action As PortAction
        Get
            If Protocol <> "tcp" Then Return PortAction.None
            If Tunnel = "ssl" AndAlso Service.StartsWith("http") Then Return PortAction.Https
            If Service = "https" OrElse Service.StartsWith("https-") OrElse HttpsPorts.Contains(Port) Then Return PortAction.Https
            If Service.StartsWith("http") OrElse HttpPorts.Contains(Port) Then Return PortAction.Http
            If Port = 3389 OrElse Service = "ms-wbt-server" Then Return PortAction.Rdp
            If Port = 22 OrElse Service = "ssh" Then Return PortAction.Ssh
            If Port = 23 OrElse Service = "telnet" Then Return PortAction.Telnet
            Return PortAction.None
        End Get
    End Property

    Public Function DisplayText(ip As String) As String
        Dim s = $"{Port}/{Protocol}".PadRight(10) & Service
        Select Case Action
            Case PortAction.Http, PortAction.Https
                s &= "   → " & Url(ip)
            Case PortAction.Rdp
                s &= "   → RDP"
            Case PortAction.Ssh
                s &= "   → SSH"
            Case PortAction.Telnet
                s &= "   → Telnet"
        End Select
        Return s
    End Function

    Public Function Url(ip As String) As String
        If Action = PortAction.Https Then
            Return "https://" & ip & If(Port = 443, "", ":" & Port.ToString())
        End If
        Return "http://" & ip & If(Port = 80, "", ":" & Port.ToString())
    End Function
End Class

Public Enum ChangeState
    None        ' unverändert bzw. kein Vergleich
    Pending     ' aus dem letzten Scan, noch nicht wieder gefunden
    [New]       ' neu hinzugekommen
    Changed     ' Ports oder MAC geändert
    Gone        ' nicht mehr erreichbar
End Enum

Public Class HostInfo
    Public Property Change As ChangeState = ChangeState.None
    Public Property ChangeText As String = ""
    Public Property Ip As String = ""
    Public Property Hostname As String = ""
    Public Property Mac As String = ""
    Public Property Vendor As String = ""
    Public Property NetBiosName As String = ""
    Public Property Ports As New List(Of PortInfo)

    ''' <summary>DNS-Name, sonst NetBIOS-Name.</summary>
    Public ReadOnly Property Name As String
        Get
            Return If(Hostname <> "", Hostname, NetBiosName)
        End Get
    End Property

    Public Function Clone() As HostInfo
        Dim c = DirectCast(MemberwiseClone(), HostInfo)
        c.Ports = Ports.Select(Function(p) New PortInfo With {.Port = p.Port, .Protocol = p.Protocol,
                                                               .Service = p.Service, .Tunnel = p.Tunnel,
                                                               .Product = p.Product, .FromDetail = p.FromDetail}).ToList()
        Return c
    End Function

    ' Unterschiede zu einem früheren Stand als Text ("" = keine). Ports nur, wenn gleich gescannt wurde.
    Public Function DiffTo(prev As HostInfo, comparePorts As Boolean) As String
        Dim parts As New List(Of String)
        If comparePorts Then
            Dim curPorts = Ports.Where(Function(p) Not p.FromDetail).ToList()
            Dim prevPorts = prev.Ports.Where(Function(p) Not p.FromDetail).ToList()
            Dim now = curPorts.Select(Function(p) p.Port & "/" & p.Protocol).ToList()
            Dim before = prevPorts.Select(Function(p) p.Port & "/" & p.Protocol).ToList()
            Dim added = curPorts.Where(Function(p) Not before.Contains(p.Port & "/" & p.Protocol)).Select(Function(p) p.Port.ToString()).ToList()
            Dim removed = prevPorts.Where(Function(p) Not now.Contains(p.Port & "/" & p.Protocol)).Select(Function(p) p.Port.ToString()).ToList()
            If added.Count > 0 Then parts.Add("Port +" & String.Join(", +", added))
            If removed.Count > 0 Then parts.Add("Port −" & String.Join(", −", removed))
        End If
        If Mac <> "" AndAlso prev.Mac <> "" AndAlso Not Mac.Equals(prev.Mac, StringComparison.OrdinalIgnoreCase) Then
            parts.Add("MAC geändert (vorher " & prev.Mac & ")")
        End If
        Return String.Join("; ", parts)
    End Function

    Public ReadOnly Property PortList As String
        Get
            Return String.Join(", ", Ports.Select(Function(p) p.Port.ToString()))
        End Get
    End Property

    ''' <summary>Zeile mit festen Spaltenbreiten (Baum nutzt Festbreitenschrift).</summary>
    Public Function FormatLine(nameWidth As Integer, showMac As Boolean, vendorWidth As Integer) As String
        Dim sb As New StringBuilder(Ip.PadRight(17))
        If nameWidth > 0 Then sb.Append(Fit(Name, nameWidth)).Append("  ")
        If showMac Then
            sb.Append(If(Mac <> "", Mac, "-").PadRight(19))
            If vendorWidth > 0 Then sb.Append(Fit(Vendor, vendorWidth)).Append("  ")
        End If
        sb.Append(If(Ports.Count > 0, "Ports: " & PortList, "–"))
        Return sb.ToString()
    End Function

    Private Shared Function Fit(t As String, w As Integer) As String
        t = If(t, "")
        If t.Length > w Then t = t.Substring(0, w - 1) & "…"
        Return t.PadRight(w)
    End Function

    Public ReadOnly Property DisplayText As String
        Get
            Return FormatLine(If(Name <> "", Name.Length, 0), Mac <> "", Vendor.Length).TrimEnd()
        End Get
    End Property

    Public ReadOnly Property SortKey As Long
        Get
            Dim a As IPAddress = Nothing
            If IPAddress.TryParse(Ip, a) AndAlso a.AddressFamily = Sockets.AddressFamily.InterNetwork Then
                Dim b = a.GetAddressBytes()
                Return (CLng(b(0)) << 24) Or (CLng(b(1)) << 16) Or (CLng(b(2)) << 8) Or CLng(b(3))
            End If
            Return Long.MaxValue
        End Get
    End Property
End Class

Public Class NmapResult
    Public Property ExitCode As Integer
    Public Property StdErr As String = ""
    Public Property Cancelled As Boolean
End Class

Public NotInheritable Class NmapRunner

    Private Sub New()
    End Sub

    ''' <summary>Sucht nmap.exe: eingestellter Pfad, PATH, Standard-Installationsordner.</summary>
    Public Shared Function FindNmap(Optional configured As String = "") As String
        If configured <> "" AndAlso File.Exists(configured) Then Return configured
        For Each d In (If(Environment.GetEnvironmentVariable("PATH"), "")).Split(Path.PathSeparator)
            Try
                Dim dir = d.Trim().Trim(""""c)
                If dir = "" Then Continue For
                For Each name In {"nmap.exe", "nmap"}
                    Dim p = Path.Combine(dir, name)
                    If File.Exists(p) Then Return p
                Next
            Catch
            End Try
        Next
        For Each pf In {Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)}
            If pf <> "" Then
                Dim p = Path.Combine(pf, "Nmap", "nmap.exe")
                If File.Exists(p) Then Return p
            End If
        Next
        Return ""
    End Function

    ' Bekannte, harmlose nmap-Meldungen (z. B. fehlender OpenSSL-Legacy-Provider im Windows-Paket von nmap)
    Private Shared ReadOnly HarmlessStderr As String() = {
        "OpenSSL legacy provider failed to load",
        "giving up on port because retransmission cap hit",
        "RTTVAR has grown"}

    ''' <summary>Erste relevante Zeile aus der nmap-Fehlerausgabe, harmlose Meldungen ausgeblendet ("" = nichts).</summary>
    Public Shared Function RelevantStdErr(stdErr As String) As String
        For Each l In If(stdErr, "").Replace(vbCr, "").Split(ChrW(10))
            Dim t = l.Trim()
            If t = "" Then Continue For
            If HarmlessStderr.Any(Function(h) t.IndexOf(h, StringComparison.OrdinalIgnoreCase) >= 0) Then Continue For
            Return t
        Next
        Return ""
    End Function

    Public Shared Function PortsValid(ports As String) As Boolean
        Return ports = "" OrElse Regex.IsMatch(ports, "^[0-9TU:,\-]+$")
    End Function

    ' Mehrere Bereiche: durch Leerzeichen, Zeilenumbruch, ";" oder ", " getrennt.
    ' Ein Komma ohne Leerzeichen bleibt (nmap-Schreibweise 10.1.1.1,5,9).
    ' Kommentar nach # wird ignoriert ("172.20.32.0/24  # Kunde Muster").
    Public Shared Function NormalizeTarget(target As String) As String
        Dim t = If(target, "")
        Dim hash = t.IndexOf("#"c)
        If hash >= 0 Then t = t.Substring(0, hash)
        t = t.Replace(";", " ")
        t = Regex.Replace(t, ",\s+", " ")
        t = Regex.Replace(t, "\s+", " ")
        Return t.Trim().Trim(","c).Trim()
    End Function

    ' Anzahl der Zieladressen über "nmap -sL" (listet nur, sendet keine Pakete). 0 = unbekannt.
    ' Alle Zieladressen über "nmap -sL" (listet nur, sendet keine Pakete). Leer = unbekannt.
    Public Shared Async Function ListTargetsAsync(nmapPath As String, target As String) As Task(Of HashSet(Of String))
        Dim result As New HashSet(Of String)
        Try
            Dim psi As New ProcessStartInfo(nmapPath, "-sL -n " & target) With {
                .UseShellExecute = False, .CreateNoWindow = True,
                .RedirectStandardOutput = True, .RedirectStandardError = True}
            Using p = Process.Start(psi)
                Dim errTask = p.StandardError.ReadToEndAsync()
                Dim output = Await p.StandardOutput.ReadToEndAsync()
                Await errTask
                For Each m As Match In Regex.Matches(output, "Nmap scan report for (?:\S+ \(([^)]+)\)|(\S+))")
                    result.Add(If(m.Groups(1).Success, m.Groups(1).Value, m.Groups(2).Value).Trim())
                Next
            End Using
        Catch
        End Try
        Return result
    End Function

    Public Shared Async Function CountTargetsAsync(nmapPath As String, target As String) As Task(Of Integer)
        Try
            Dim psi As New ProcessStartInfo(nmapPath, "-sL -n " & target) With {
                .UseShellExecute = False, .CreateNoWindow = True,
                .RedirectStandardOutput = True, .RedirectStandardError = True}
            Using p = Process.Start(psi)
                Dim errTask = p.StandardError.ReadToEndAsync()
                Dim output = Await p.StandardOutput.ReadToEndAsync()
                Await errTask
                Dim m = Regex.Match(output, "Nmap done: (\d+) IP address")
                If m.Success Then Return CInt(m.Groups(1).Value)
            End Using
        Catch
        End Try
        Return 0
    End Function

    Public Shared Function TargetValid(target As String) As Boolean
        ' IPs, Bereiche (10.0.0.1-50), CIDR, Hostnamen, mehrere durch Leerzeichen
        Return target <> "" AndAlso Regex.IsMatch(target, "^[A-Za-z0-9\.\-/,:\s]+$")
    End Function

    ' nmap löst selbst keine Namen auf (-n): das macht NetScan parallel über den Windows-Resolver
    ' (DNS, LLMNR, NetBIOS - wie "ping -a"). -v liefert offene Ports sofort ("Discovered open port").
    Public Shared Function BuildArguments(target As String, ports As String, extra As String,
                                          xmlPath As String, Optional netbios As Boolean = False) As String
        Dim parts As New List(Of String) From {"-n", "-v"}
        ' -sn (nur Ping-Scan) würde die Portabfrage verhindern -> entfernen
        Dim extraTokens = extra.Split({" "c}, StringSplitOptions.RemoveEmptyEntries).
                                Where(Function(t) t <> "-sn" AndAlso t <> "-sP")
        parts.AddRange(extraTokens)
        If ports <> "" Then parts.Add("-p " & ports)
        If netbios Then parts.Add("--script nbstat")
        parts.Add("-T4")
        parts.Add("--stats-every 2s")
        parts.Add("-oX """ & xmlPath & """")
        parts.Add(Regex.Replace(target.Trim(), "\s+", " "))
        Return String.Join(" ", parts)
    End Function

    Public Shared Async Function RunAsync(nmapPath As String, arguments As String,
                                          progress As IProgress(Of String),
                                          token As CancellationToken) As Task(Of NmapResult)
        Dim psi As New ProcessStartInfo(nmapPath, arguments) With {
            .UseShellExecute = False,
            .CreateNoWindow = True,
            .RedirectStandardOutput = True,
            .RedirectStandardError = True
        }
        Dim result As New NmapResult()
        Dim err As New StringBuilder()

        Using p As New Process With {.StartInfo = psi, .EnableRaisingEvents = True}
            AddHandler p.OutputDataReceived,
                Sub(s, e)
                    If e.Data IsNot Nothing AndAlso progress IsNot Nothing Then progress.Report(e.Data)
                End Sub
            AddHandler p.ErrorDataReceived,
                Sub(s, e)
                    If e.Data IsNot Nothing Then SyncLock err : err.AppendLine(e.Data) : End SyncLock
                End Sub

            Dim exited As New TaskCompletionSource(Of Boolean)()
            AddHandler p.Exited, Sub(s, e) exited.TrySetResult(True)
            p.Start()
            p.BeginOutputReadLine()
            p.BeginErrorReadLine()

            Using reg = token.Register(Sub()
                                           Try
                                               If Not p.HasExited Then p.Kill()
                                           Catch
                                           End Try
                                       End Sub)
                If Not p.HasExited Then Await exited.Task
            End Using
            p.WaitForExit() ' sicherstellen, dass alle Ausgaben gelesen sind

            result.ExitCode = p.ExitCode
            result.Cancelled = token.IsCancellationRequested
            SyncLock err : result.StdErr = err.ToString() : End SyncLock
        End Using
        Return result
    End Function

    Public Shared Function ParseXml(xmlPath As String) As List(Of HostInfo)
        Dim settings As New XmlReaderSettings With {.DtdProcessing = DtdProcessing.Ignore}
        Dim doc As XDocument
        Using r = XmlReader.Create(xmlPath, settings)
            doc = XDocument.Load(r)
        End Using

        Dim hosts As New List(Of HostInfo)
        For Each h In doc.Root.Elements("host")
            Dim st = h.Element("status")
            If st Is Nothing OrElse CStr(st.Attribute("state")) <> "up" Then Continue For

            Dim hi As New HostInfo()
            For Each a In h.Elements("address")
                Select Case CStr(a.Attribute("addrtype"))
                    Case "ipv4", "ipv6"
                        hi.Ip = CStr(a.Attribute("addr"))
                    Case "mac"
                        hi.Mac = CStr(a.Attribute("addr"))
                        hi.Vendor = If(CStr(a.Attribute("vendor")), "")
                End Select
            Next
            Dim hn = h.Element("hostnames")?.Elements("hostname").FirstOrDefault()
            If hn IsNot Nothing Then hi.Hostname = If(CStr(hn.Attribute("name")), "")

            ' NetBIOS (nmap --script nbstat): Name und MAC, funktioniert auch über geroutete Netze
            Dim nb = h.Element("hostscript")?.Elements("script").FirstOrDefault(Function(x) CStr(x.Attribute("id")) = "nbstat")
            If nb IsNot Nothing Then
                Dim outTxt = If(CStr(nb.Attribute("output")), "")
                Dim mName = Regex.Match(outTxt, "NetBIOS name:\s*([^,\s]+)")
                If mName.Success AndAlso mName.Groups(1).Value <> "<unknown>" Then hi.NetBiosName = mName.Groups(1).Value
                Dim mMac = Regex.Match(outTxt, "NetBIOS MAC:\s*([0-9A-Fa-f]{2}(?::[0-9A-Fa-f]{2}){5})(?:\s*\(([^)]*)\))?")
                If hi.Mac = "" AndAlso mMac.Success AndAlso mMac.Groups(1).Value.Replace(":", "").Trim("0"c) <> "" Then
                    hi.Mac = mMac.Groups(1).Value.ToUpperInvariant()
                    Dim v = mMac.Groups(2).Value
                    hi.Vendor = If(v.Equals("unknown", StringComparison.OrdinalIgnoreCase), "", v)
                End If
            End If

            Dim portsEl = h.Element("ports")
            If portsEl IsNot Nothing Then
                For Each pe In portsEl.Elements("port")
                    If CStr(pe.Element("state")?.Attribute("state")) <> "open" Then Continue For
                    Dim svc = pe.Element("service")
                    hi.Ports.Add(New PortInfo With {
                        .Port = CInt(pe.Attribute("portid")),
                        .Protocol = If(CStr(pe.Attribute("protocol")), "tcp"),
                        .Service = If(CStr(svc?.Attribute("name")), ""),
                        .Tunnel = If(CStr(svc?.Attribute("tunnel")), ""),
                        .Product = String.Join(" ", {CStr(svc?.Attribute("product")), CStr(svc?.Attribute("version")),
                                                     CStr(svc?.Attribute("extrainfo"))}.Where(Function(x) Not String.IsNullOrEmpty(x)))
                    })
                Next
            End If
            If hi.Ip <> "" Then hosts.Add(hi)
        Next
        Return hosts.OrderBy(Function(x) x.SortKey).ThenBy(Function(x) x.Ip).ToList()
    End Function
End Class
