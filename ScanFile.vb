Imports System.Xml.Linq

''' <summary>Speichern und Laden eines Scan-Ergebnisses (.netscan, XML).</summary>
Public Class ScanFile
    Public Property Target As String = ""
    Public Property Ports As String = ""
    Public Property Command As String = ""
    Public Property ScanTime As DateTime = DateTime.Now
    Public Property Hosts As New List(Of HostInfo)

    Public Const FileFilter As String = "NetScan-Scan (*.netscan)|*.netscan|Alle Dateien|*.*"

    Public Sub Save(path As String)
        Dim root As New XElement("netscan",
            New XAttribute("version", "1"),
            New XAttribute("created", ScanTime.ToString("s")),
            New XAttribute("target", Target),
            New XAttribute("ports", Ports),
            New XAttribute("command", Command))
        For Each h In Hosts
            If h.Change = ChangeState.Gone Then Continue For      ' nicht mehr erreichbare gehören nicht zum Stand
            Dim he As New XElement("host", New XAttribute("ip", h.Ip))
            If h.Hostname <> "" Then he.Add(New XAttribute("name", h.Hostname))
            If h.NetBiosName <> "" Then he.Add(New XAttribute("netbios", h.NetBiosName))
            If h.Mac <> "" Then he.Add(New XAttribute("mac", h.Mac))
            If h.Vendor <> "" Then he.Add(New XAttribute("vendor", h.Vendor))
            For Each p In h.Ports
                Dim pe As New XElement("port", New XAttribute("n", p.Port), New XAttribute("proto", p.Protocol))
                If p.Service <> "" Then pe.Add(New XAttribute("service", p.Service))
                If p.Tunnel <> "" Then pe.Add(New XAttribute("tunnel", p.Tunnel))
                If p.Product <> "" Then pe.Add(New XAttribute("product", p.Product))
                If p.FromDetail Then pe.Add(New XAttribute("detail", "1"))
                he.Add(pe)
            Next
            root.Add(he)
        Next
        Call New XDocument(New XDeclaration("1.0", "utf-8", Nothing), root).Save(path)
    End Sub

    Public Shared Function Load(path As String) As ScanFile
        Dim doc = XDocument.Load(path)
        Dim r = doc.Root
        If r Is Nothing OrElse r.Name.LocalName <> "netscan" Then Throw New FormatException("Keine NetScan-Datei.")
        Dim f As New ScanFile With {
            .Target = If(CStr(r.Attribute("target")), ""),
            .Ports = If(CStr(r.Attribute("ports")), ""),
            .Command = If(CStr(r.Attribute("command")), "")}
        Dim t As DateTime
        If DateTime.TryParse(CStr(r.Attribute("created")), t) Then f.ScanTime = t
        For Each he In r.Elements("host")
            Dim h As New HostInfo With {
                .Ip = If(CStr(he.Attribute("ip")), ""),
                .Hostname = If(CStr(he.Attribute("name")), ""),
                .NetBiosName = If(CStr(he.Attribute("netbios")), ""),
                .Mac = If(CStr(he.Attribute("mac")), ""),
                .Vendor = If(CStr(he.Attribute("vendor")), "")}
            For Each pe In he.Elements("port")
                Dim n As Integer
                If Not Integer.TryParse(CStr(pe.Attribute("n")), n) Then Continue For
                h.Ports.Add(New PortInfo With {
                    .Port = n,
                    .Protocol = If(CStr(pe.Attribute("proto")), "tcp"),
                    .Service = If(CStr(pe.Attribute("service")), ""),
                    .Tunnel = If(CStr(pe.Attribute("tunnel")), ""),
                    .Product = If(CStr(pe.Attribute("product")), ""),
                    .FromDetail = CStr(pe.Attribute("detail")) = "1"})
            Next
            If h.Ip <> "" Then f.Hosts.Add(h)
        Next
        Return f
    End Function
End Class
