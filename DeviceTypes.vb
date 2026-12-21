Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Windows.Forms

Public Enum DeviceKind
    Unknown
    Pc
    Server
    Nas
    Network
    Printer
    Camera
    Automation
    Energy
    IoT
    Virtual
End Enum

''' <summary>
''' Grobe Geräteerkennung aus MAC-Hersteller, offenen Ports und Namen.
''' Reine Heuristik: über VPN/Router fehlt die MAC, dann zählen nur Ports und Name.
''' </summary>
Public NotInheritable Class DeviceTypes

    Private Sub New()
    End Sub

    Private Shared ReadOnly VendorRules As (Kind As DeviceKind, Words As String())() = {
        (DeviceKind.Virtual, {"VMware", "QEMU", "Xensource", "Proxmox", "Parallels", "PCS Systemtechnik", "VirtualBox"}),
        (DeviceKind.Automation, {"Loxone", "Weinzierl", "MDT technologies", "Gira", "Albrecht Jung", "Theben", "Hager",
                                 "Schneider Electric", "Phoenix Contact", "WAGO", "Beckhoff", "Siemens", "B&R", "Eaton",
                                 "Elsner", "Zennio", "Busch-Jaeger", "ABB", "Crestron", "KNX"}),
        (DeviceKind.Energy, {"Fronius", "SMA Solar", "Victron", "KEBA", "SolaX", "Kostal", "Growatt", "Sungrow",
                             "GoodWe", "Technische Alternative", "M-TEC", "Huawei Digital Power", "Pramac", "Janitza",
                             "Carlo Gavazzi", "Wallbox", "go-e", "BYD", "sonnen", "E3/DC"}),
        (DeviceKind.Network, {"Ubiquiti", "MikroTik", "Routerboard", "Cisco", "TP-LINK", "TP-Link", "Fortinet", "Teltonika",
                              "AVM", "Netgear", "Juniper", "Aruba", "Zyxel", "LANCOM", "D-Link", "DrayTek", "Ruckus",
                              "Sophos", "Extreme Networks", "Allied Telesis", "Hirschmann", "Moxa", "Edgecore",
                              "Deciso", "Palo Alto", "WatchGuard", "SonicWall", "Cambium", "Mellanox"}),
        (DeviceKind.Nas, {"Synology", "QNAP", "Western Digital", "Buffalo", "ASUSTOR", "TerraMaster", "NetApp"}),
        (DeviceKind.Camera, {"Hikvision", "Hangzhou", "Dahua", "Axis Communications", "Mobotix", "Reolink", "Uniview",
                             "Hanwha", "Bosch Security", "Vivotek", "Doorbird", "2N Telekomunikace"}),
        (DeviceKind.Printer, {"Brother", "Kyocera", "Canon", "Seiko Epson", "Lexmark", "Ricoh", "Konica", "Xerox",
                              "Sharp", "Oki Electric", "Zebra"}),
        (DeviceKind.IoT, {"Espressif", "Shelly", "Allterco", "Raspberry", "Tuya", "ITEAD", "Sonoff", "Particle",
                          "Arduino", "Silicon Labs", "Texas Instruments", "Nordic", "Sonos", "Philips Lighting",
                          "Signify", "Bosch Thermotechnik"}),
        (DeviceKind.Pc, {"Intel", "Dell", "Lenovo", "ASUSTek", "Giga-Byte", "GIGA-BYTE", "Micro-Star", "Hewlett Packard",
                         "HP Inc", "Fujitsu", "Apple", "Microsoft", "Realtek", "Liteon", "AzureWave", "Acer", "Gigabyte"})
    }

    Private Shared ReadOnly NameRules As (Kind As DeviceKind, Words As String())() = {
        (DeviceKind.Automation, {"loxone", "miniserver", "knx", "sps", "plc"}),
        (DeviceKind.Printer, {"printer", "drucker", "prn", "mfp"}),
        (DeviceKind.Nas, {"nas", "synology", "diskstation", "qnap"}),
        (DeviceKind.Camera, {"cam", "nvr", "dvr"}),
        (DeviceKind.Network, {"fritz", "router", "switch", "unifi", "firewall", "opnsense", "pfsense", "gw", "-ap", "ap-", "rut"}),
        (DeviceKind.Energy, {"inverter", "wechselrichter", "fronius", "victron", "cerbo", "wallbox"}),
        (DeviceKind.IoT, {"shelly", "esp", "tasmota", "raspberry", "rpi", "pi-"}),
        (DeviceKind.Server, {"srv", "server", "dc0", "dc1", "hv", "hyperv", "esx", "pve"}),
        (DeviceKind.Pc, {"pc", "nb", "laptop", "desktop", "notebook", "ws"})
    }

    Public Shared Function Classify(h As HostInfo) As DeviceKind
        Dim vendor = If(h.Vendor, "")
        ' Hyper-V-VMs haben das Microsoft-Präfix 00:15:5D
        If h.Mac.StartsWith("00:15:5D", StringComparison.OrdinalIgnoreCase) Then Return DeviceKind.Virtual

        ' 1. Hersteller (außer generischen PC-Herstellern)
        For Each r In VendorRules
            If r.Kind = DeviceKind.Pc Then Continue For
            If r.Words.Any(Function(w) vendor.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) Then Return r.Kind
        Next

        ' 2. Eindeutige Ports
        Dim ports = h.Ports.Select(Function(p) p.Port).ToList()
        If ports.Contains(9100) OrElse ports.Contains(631) OrElse ports.Contains(515) Then Return DeviceKind.Printer
        If ports.Contains(554) Then Return DeviceKind.Camera
        If ports.Contains(502) OrElse ports.Contains(3671) OrElse ports.Contains(47808) Then Return DeviceKind.Automation
        If ports.Contains(5000) AndAlso ports.Contains(5001) Then Return DeviceKind.Nas

        ' 3. Name
        Dim name = h.Name.ToLowerInvariant()
        If name <> "" Then
            For Each r In NameRules
                If r.Words.Any(Function(w) name.Contains(w)) Then Return r.Kind
            Next
        End If

        ' 4. RDP: Windows-Rechner
        If ports.Contains(3389) Then Return DeviceKind.Pc

        ' 5. generische PC-Hersteller
        Dim pcRule = VendorRules.First(Function(r) r.Kind = DeviceKind.Pc)
        If pcRule.Words.Any(Function(w) vendor.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) Then Return DeviceKind.Pc
        If h.NetBiosName <> "" Then Return DeviceKind.Pc
        If ports.Contains(22) AndAlso Not ports.Contains(80) AndAlso Not ports.Contains(443) Then Return DeviceKind.Server

        Return DeviceKind.Unknown
    End Function

    Public Shared Function DisplayName(k As DeviceKind) As String
        Select Case k
            Case DeviceKind.Pc : Return "PC / Windows"
            Case DeviceKind.Server : Return "Server / Linux"
            Case DeviceKind.Nas : Return "NAS / Speicher"
            Case DeviceKind.Network : Return "Netzwerk"
            Case DeviceKind.Printer : Return "Drucker"
            Case DeviceKind.Camera : Return "Kamera / Video"
            Case DeviceKind.Automation : Return "Gebäude-/Automation"
            Case DeviceKind.Energy : Return "Energie / PV"
            Case DeviceKind.IoT : Return "IoT / Embedded"
            Case DeviceKind.Virtual : Return "Virtuelle Maschine"
            Case Else : Return ""
        End Select
    End Function

    ' ------------------------------------------------------------ Icons (zur Laufzeit gezeichnet)

    Public Shared Function CreateImageList(size As Integer) As ImageList
        Dim il As New ImageList With {.ColorDepth = ColorDepth.Depth32Bit, .ImageSize = New Size(size, size)}
        For Each k As DeviceKind In [Enum].GetValues(GetType(DeviceKind))
            il.Images.Add(k.ToString(), DrawIcon(k, size))
        Next
        Return il
    End Function

    Public Shared Function DrawIcon(k As DeviceKind, size As Integer) As Bitmap
        Dim bmp As New Bitmap(size, size)
        Using g = Graphics.FromImage(bmp)
            g.SmoothingMode = SmoothingMode.AntiAlias
            g.ScaleTransform(size / 16.0F, size / 16.0F)
            Select Case k
                Case DeviceKind.Pc
                    Dim c = Color.FromArgb(37, 99, 235)
                    Using b As New SolidBrush(c), p As New Pen(c, 1.4F)
                        g.DrawRectangle(p, 1.5F, 2.5F, 13, 9)
                        g.FillRectangle(Brushes.LightSteelBlue, 2.2F, 3.2F, 11.6F, 7.6F)
                        g.FillRectangle(b, 6.5F, 11.5F, 3, 2)
                        g.FillRectangle(b, 4, 13.5F, 8, 1.5F)
                    End Using
                Case DeviceKind.Server, DeviceKind.Nas
                    Dim c = If(k = DeviceKind.Nas, Color.FromArgb(71, 85, 105), Color.FromArgb(30, 41, 59))
                    Using b As New SolidBrush(c)
                        For i = 0 To 2
                            g.FillRectangle(b, 2, 1.5F + i * 4.6F, 12, 3.8F)
                            g.FillEllipse(Brushes.LimeGreen, 11, 2.6F + i * 4.6F, 1.8F, 1.8F)
                        Next
                    End Using
                Case DeviceKind.Network
                    Dim c = Color.FromArgb(13, 148, 136)
                    Using b As New SolidBrush(c), p As New Pen(c, 1.3F)
                        g.FillRectangle(b, 1, 8, 14, 5.5F)
                        g.DrawLine(p, 4, 8, 3, 2.5F)
                        g.DrawLine(p, 12, 8, 13, 2.5F)
                        For i = 0 To 3
                            g.FillRectangle(Brushes.White, 2.6F + i * 3, 10, 1.6F, 1.6F)
                        Next
                    End Using
                Case DeviceKind.Printer
                    Dim c = Color.FromArgb(82, 82, 91)
                    Using b As New SolidBrush(c)
                        g.FillRectangle(Brushes.White, 4, 1.5F, 8, 5)
                        g.DrawRectangle(Pens.Gray, 4, 1.5F, 8, 5)
                        g.FillRectangle(b, 1.5F, 6, 13, 6)
                        g.FillRectangle(Brushes.White, 4, 10, 8, 4.5F)
                        g.DrawRectangle(Pens.Gray, 4, 10, 8, 4.5F)
                    End Using
                Case DeviceKind.Camera
                    Dim c = Color.FromArgb(124, 58, 237)
                    Using b As New SolidBrush(c)
                        g.FillRectangle(b, 1, 4.5F, 11, 7)
                        g.FillPolygon(b, {New PointF(12, 6.5F), New PointF(15, 4.5F), New PointF(15, 11.5F), New PointF(12, 9.5F)})
                        g.FillEllipse(Brushes.White, 4, 5.5F, 5, 5)
                        g.FillEllipse(b, 5.3F, 6.8F, 2.4F, 2.4F)
                    End Using
                Case DeviceKind.Automation
                    Dim c = Color.FromArgb(22, 163, 74)
                    Using b As New SolidBrush(c)
                        g.FillPolygon(b, {New PointF(8, 1), New PointF(15, 7.5F), New PointF(1, 7.5F)})
                        g.FillRectangle(b, 3, 7, 10, 7.5F)
                        g.FillRectangle(Brushes.White, 6.5F, 9.5F, 3, 5)
                    End Using
                Case DeviceKind.Energy
                    Dim c = Color.FromArgb(234, 138, 0)
                    Using b As New SolidBrush(c), p As New Pen(c, 1.4F)
                        g.FillEllipse(b, 4.5F, 4.5F, 7, 7)
                        For i = 0 To 7
                            Dim a = i * Math.PI / 4
                            g.DrawLine(p, CSng(8 + Math.Cos(a) * 5.3), CSng(8 + Math.Sin(a) * 5.3),
                                          CSng(8 + Math.Cos(a) * 7.3), CSng(8 + Math.Sin(a) * 7.3))
                        Next
                    End Using
                Case DeviceKind.IoT
                    Dim c = Color.FromArgb(8, 145, 178)
                    Using b As New SolidBrush(c), p As New Pen(c, 1.2F)
                        g.FillRectangle(b, 4, 4, 8, 8)
                        For i = 0 To 2
                            Dim o = 5.5F + i * 2.5F
                            g.DrawLine(p, o, 1.5F, o, 4)
                            g.DrawLine(p, o, 12, o, 14.5F)
                            g.DrawLine(p, 1.5F, o, 4, o)
                            g.DrawLine(p, 12, o, 14.5F, o)
                        Next
                        g.FillRectangle(Brushes.White, 6.5F, 6.5F, 3, 3)
                    End Using
                Case DeviceKind.Virtual
                    Dim c = Color.FromArgb(100, 116, 139)
                    Using p As New Pen(c, 1.4F), b As New SolidBrush(Color.FromArgb(203, 213, 225))
                        g.FillRectangle(b, 4.5F, 1.5F, 10, 8)
                        g.DrawRectangle(p, 4.5F, 1.5F, 10, 8)
                        g.FillRectangle(Brushes.White, 1.5F, 6.5F, 10, 8)
                        g.DrawRectangle(p, 1.5F, 6.5F, 10, 8)
                    End Using
                Case Else
                    Using b As New SolidBrush(Color.FromArgb(203, 213, 225))
                        g.FillEllipse(b, 1.5F, 1.5F, 13, 13)
                    End Using
                    Using f As New Font("Arial", 8.5F, FontStyle.Bold, GraphicsUnit.Pixel)
                        Dim sf As New StringFormat With {.Alignment = StringAlignment.Center, .LineAlignment = StringAlignment.Center}
                        g.DrawString("?", f, Brushes.DimGray, New RectangleF(0, 0.5F, 16, 16), sf)
                    End Using
            End Select
        End Using
        Return bmp
    End Function
End Class
