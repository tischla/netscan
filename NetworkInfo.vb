Imports System.Diagnostics
Imports System.Net
Imports System.Net.NetworkInformation
Imports System.Net.Sockets
Imports System.Text.RegularExpressions

''' <summary>Netze dieses PCs (Adapter) und über VPN gerouteten Netze, nach Wichtigkeit sortiert.</summary>
Public NotInheritable Class NetworkInfo

    Private Sub New()
    End Sub

    Public Enum Group
        Local = 0       ' physischer Adapter (LAN/WLAN) oder Adapter mit Gateway
        Vpn = 1         ' Netz, das über einen VPN-Adapter geroutet wird
        Virtual = 2     ' Hyper-V, VMware, WSL, Docker usw. ohne Gateway
    End Enum

    Public Class Entry
        Public Property Cidr As String = ""          ' z. B. 192.168.214.0/24
        Public Property Prefix As Integer
        Public Property OwnIp As String = ""         ' eigene Adresse in diesem Netz (leer bei VPN-Routen)
        Public Property AdapterName As String = ""
        Public Property AdapterDesc As String = ""
        Public Property HasGateway As Boolean
        Public Property Kind As Group
        Public Property Priority As Integer         ' kleiner = wichtiger
        Public Property VpnClient As String = ""    ' z. B. FortiClient, OpenVPN, WireGuard

        Public ReadOnly Property AddressCount As Long
            Get
                Return If(Prefix >= 31, 1L << (32 - Prefix), (1L << (32 - Prefix)) - 2)
            End Get
        End Property

        Public ReadOnly Property Label As String
            Get
                Dim t = Cidr.PadRight(20) & If(VpnClient <> "", VpnClient & " · ", "") & AdapterName
                If OwnIp <> "" Then t &= "  (eigene IP " & OwnIp & ")"
                If HasGateway Then t &= "  ★"
                Return t
            End Get
        End Property
    End Class

    Private Shared ReadOnly VpnWords As String() = {"fortinet", "forticlient", "vpn", "wireguard", "wintun", "tap-windows", "openvpn",
                                                   "anyconnect", "pangp", "globalprotect", "juniper", "pulse", "sonicwall",
                                                   "checkpoint", "zerotier", "tailscale", "ppp", "ras async"}
    Private Shared ReadOnly VirtualWords As String() = {"hyper-v", "vethernet", "vmware", "virtualbox", "virtual", "wsl", "docker",
                                                       "loopback", "npcap", "pseudo", "teredo", "isatap", "bluetooth"}

    Public Shared Function GetNetworks() As List(Of Entry)
        Dim result As New List(Of Entry)
        Dim vpnIfaceIps As New Dictionary(Of String, String)   ' lokale IP des VPN-Adapters -> Adaptername
        Dim vpnClients As New Dictionary(Of String, String)    ' lokale IP des VPN-Adapters -> Clientname
        Dim allIfaceIps As New Dictionary(Of String, String)

        For Each ni In NetworkInterface.GetAllNetworkInterfaces()
            If ni.OperationalStatus <> OperationalStatus.Up Then Continue For
            If ni.NetworkInterfaceType = NetworkInterfaceType.Loopback Then Continue For
            Dim props As IPInterfaceProperties
            Try
                props = ni.GetIPProperties()
            Catch
                Continue For
            End Try
            Dim desc = (ni.Name & " " & ni.Description).ToLowerInvariant()
            Dim isVpn = ni.NetworkInterfaceType = NetworkInterfaceType.Ppp OrElse
                        ni.NetworkInterfaceType = NetworkInterfaceType.Tunnel OrElse VpnWords.Any(Function(w) desc.Contains(w))
            Dim isVirtual = Not isVpn AndAlso VirtualWords.Any(Function(w) desc.Contains(w))
            Dim hasGw = props.GatewayAddresses.Any(Function(g) g.Address.AddressFamily = AddressFamily.InterNetwork AndAlso
                                                                Not g.Address.Equals(IPAddress.Any))
            For Each ua In props.UnicastAddresses
                If ua.Address.AddressFamily <> AddressFamily.InterNetwork Then Continue For
                Dim ip = ua.Address.ToString()
                allIfaceIps(ip) = ni.Name
                If isVpn Then
                    vpnIfaceIps(ip) = ni.Name
                    vpnClients(ip) = VpnClientName(ni.Name, ni.Description)
                End If
                Dim prefix = PrefixOf(ua)
                If prefix < 8 OrElse prefix > 30 Then Continue For      ' /32 u. ä. (typisch bei VPN-Adaptern) -> über Routen
                Dim e As New Entry With {
                    .Cidr = NetworkOf(ua.Address, prefix) & "/" & prefix, .Prefix = prefix, .OwnIp = ip,
                    .AdapterName = ni.Name, .AdapterDesc = ni.Description, .HasGateway = hasGw,
                    .Kind = If(isVpn, Group.Vpn, If(isVirtual AndAlso Not hasGw, Group.Virtual, Group.Local)),
                    .VpnClient = If(isVpn, VpnClientName(ni.Name, ni.Description), "")}
                Dim prio = 0
                If Not hasGw Then prio += 10
                If ip.StartsWith("169.254.") Then prio += 50
                Select Case ni.NetworkInterfaceType
                    Case NetworkInterfaceType.Ethernet, NetworkInterfaceType.GigabitEthernet : prio += 0
                    Case NetworkInterfaceType.Wireless80211 : prio += 1
                    Case Else : prio += 3
                End Select
                If e.Kind = Group.Virtual Then prio += 100
                e.Priority = prio
                ' gleiches Netz über mehrere Adapter (z. B. LAN und WLAN am selben Router): eine Zeile, beide Adapter nennen
                Dim existing = result.FirstOrDefault(Function(x) x.Cidr = e.Cidr)
                If existing Is Nothing Then
                    result.Add(e)
                Else
                    existing.AdapterName &= " + " & e.AdapterName
                    existing.OwnIp &= ", " & e.OwnIp
                    existing.AdapterDesc &= vbCrLf & e.AdapterDesc
                    existing.HasGateway = existing.HasGateway OrElse e.HasGateway
                    existing.Priority = Math.Min(existing.Priority, e.Priority)
                End If
            Next
        Next

        ' Netze, die über einen VPN-Adapter geroutet werden (z. B. FortiClient mit Split-Tunnel)
        Try
            Dim known = New HashSet(Of String)(result.Select(Function(x) x.Cidr))
            For Each r In ParseRoutePrint(RunRoutePrint())
                Dim adapterName As String = Nothing
                If Not vpnIfaceIps.TryGetValue(r.InterfaceIp, adapterName) Then Continue For
                If known.Contains(r.Cidr) Then Continue For
                known.Add(r.Cidr)
                result.Add(New Entry With {.Cidr = r.Cidr, .Prefix = r.Prefix, .AdapterName = adapterName,
                                           .AdapterDesc = "Route über VPN-Adapter " & adapterName & " (" & r.InterfaceIp & ")",
                                           .VpnClient = vpnClients(r.InterfaceIp),
                                           .Kind = Group.Vpn, .Priority = 20 + r.Metric \ 1000})
            Next
        Catch
            ' route nicht verfügbar -> nur Adapter
        End Try

        ' VPN-Netze nach Client gruppiert, sonst nach Priorität
        Return result.OrderBy(Function(x) x.Kind).
                      ThenBy(Function(x) If(x.Kind = Group.Vpn, x.VpnClient & "|" & x.AdapterName, "")).
                      ThenBy(Function(x) x.Priority).ThenBy(Function(x) x.Cidr).ToList()
    End Function

    ' Name des VPN-Clients aus Adaptername/-beschreibung (Heuristik)
    Public Shared Function VpnClientName(name As String, description As String) As String
        Dim d = (name & " " & description).ToLowerInvariant()
        If d.Contains("fortinet") OrElse d.Contains("forticlient") Then Return "FortiClient"
        If d.Contains("openvpn") OrElse d.Contains("tap-windows") OrElse d.Contains("data channel offload") Then Return "OpenVPN"
        If d.Contains("unifi") OrElse d.Contains("teleport") Then Return "UniFi"
        If d.Contains("wireguard") Then Return "WireGuard"
        If d.Contains("wintun") Then Return "OpenVPN/WireGuard"
        If d.Contains("anyconnect") OrElse d.Contains("cisco") Then Return "Cisco AnyConnect"
        If d.Contains("pangp") OrElse d.Contains("globalprotect") Then Return "GlobalProtect"
        If d.Contains("tailscale") Then Return "Tailscale"
        If d.Contains("zerotier") Then Return "ZeroTier"
        If d.Contains("juniper") OrElse d.Contains("pulse") OrElse d.Contains("ivanti") Then Return "Ivanti/Pulse"
        If d.Contains("sonicwall") Then Return "SonicWall"
        If d.Contains("checkpoint") OrElse d.Contains("check point") Then Return "Check Point"
        If d.Contains("ppp") OrElse d.Contains("ras async") OrElse d.Contains("wan miniport") Then Return "Windows-VPN"
        Return "VPN"
    End Function

    Private Shared Function PrefixOf(ua As UnicastIPAddressInformation) As Integer
        Try
            If ua.IPv4Mask IsNot Nothing AndAlso Not ua.IPv4Mask.Equals(IPAddress.Any) Then Return MaskToPrefix(ua.IPv4Mask)
        Catch
        End Try
        Try
            Return ua.PrefixLength
        Catch
            Return 24
        End Try
    End Function

    Public Shared Function MaskToPrefix(mask As IPAddress) As Integer
        Dim b = mask.GetAddressBytes()
        Dim bits = 0
        For Each x In b
            Dim v = CInt(x)
            While v > 0
                bits += v And 1
                v >>= 1
            End While
        Next
        Return bits
    End Function

    Public Shared Function NetworkOf(ip As IPAddress, prefix As Integer) As String
        Dim b = ip.GetAddressBytes()
        Dim v As UInteger = (CUInt(b(0)) << 24) Or (CUInt(b(1)) << 16) Or (CUInt(b(2)) << 8) Or CUInt(b(3))
        Dim mask As UInteger = If(prefix = 0, 0UI, UInteger.MaxValue << (32 - prefix))
        v = v And mask
        Return $"{v >> 24}.{(v >> 16) And 255UI}.{(v >> 8) And 255UI}.{v And 255UI}"
    End Function

    ' ------------------------------------------------------------ Routing-Tabelle ("route print -4")

    Public Class RouteEntry
        Public Property Cidr As String = ""
        Public Property Prefix As Integer
        Public Property InterfaceIp As String = ""
        Public Property Metric As Integer
    End Class

    Private Shared Function RunRoutePrint() As String
        Dim psi As New ProcessStartInfo("route.exe", "print -4") With {
            .UseShellExecute = False, .CreateNoWindow = True, .RedirectStandardOutput = True}
        Using p = Process.Start(psi)
            Dim txt = p.StandardOutput.ReadToEnd()
            p.WaitForExit(3000)
            Return txt
        End Using
    End Function

    ''' <summary>
    ''' Liest die aktiven IPv4-Routen aus "route print -4" (sprachunabhängig: nur die Zahlenspalten).
    ''' Überspringt Standardroute, Hostrouten, Multicast, Broadcast und Loopback.
    ''' </summary>
    Public Shared Function ParseRoutePrint(text As String) As List(Of RouteEntry)
        Dim list As New List(Of RouteEntry)
        Dim rx As New Regex("^\s*(\d{1,3}(?:\.\d{1,3}){3})\s+(\d{1,3}(?:\.\d{1,3}){3})\s+\S.*?\s+(\d{1,3}(?:\.\d{1,3}){3})\s+(\d+)\s*$")
        For Each line In text.Replace(vbCr, "").Split(ChrW(10))
            Dim m = rx.Match(line)
            If Not m.Success Then Continue For
            Dim dest As IPAddress = Nothing, mask As IPAddress = Nothing
            If Not IPAddress.TryParse(m.Groups(1).Value, dest) OrElse Not IPAddress.TryParse(m.Groups(2).Value, mask) Then Continue For
            Dim prefix = MaskToPrefix(mask)
            If prefix < 8 OrElse prefix > 30 Then Continue For
            Dim first = dest.GetAddressBytes()(0)
            If first = 127 OrElse first >= 224 Then Continue For
            list.Add(New RouteEntry With {.Cidr = NetworkOf(dest, prefix) & "/" & prefix, .Prefix = prefix,
                                          .InterfaceIp = m.Groups(3).Value, .Metric = CInt(m.Groups(4).Value)})
        Next
        Return list
    End Function
End Class
