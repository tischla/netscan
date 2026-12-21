Imports System.Diagnostics
Imports System.Drawing
Imports System.IO
Imports System.Text
Imports System.Threading
Imports System.Windows.Forms

Public Class MainForm
    Inherits Form

    Private ReadOnly txtTarget As New TextBox With {.Width = 230}
    Private ReadOnly txtPorts As New TextBox With {.Width = 420}
    Private ReadOnly txtExtra As New TextBox With {.Width = 230}
    Private ReadOnly chkDns As New CheckBox With {.Text = "Namen auflösen", .AutoSize = True, .Margin = New Padding(6, 6, 6, 0)}
    Private ReadOnly chkNetBios As New CheckBox With {.Text = "NetBIOS (Name/MAC)", .AutoSize = True, .Margin = New Padding(6, 6, 6, 0)}
    Private ReadOnly btnScan As New Button With {.Text = "Scannen", .AutoSize = True}
    Private ReadOnly btnCancel As New Button With {.Text = "Abbrechen", .AutoSize = True, .Enabled = False}
    Private ReadOnly btnCopy As New Button With {.Text = "Liste kopieren", .AutoSize = True, .Enabled = False}
    Private ReadOnly btnSaveXml As New Button With {.Text = "XML speichern …", .AutoSize = True, .Enabled = False}
    Private ReadOnly txtCmd As New TextBox With {.ReadOnly = True, .Dock = DockStyle.Fill}
    Private ReadOnly list As New HostList With {.Dock = DockStyle.Fill}
    Private ReadOnly lblStatus As New ToolStripStatusLabel With {.Spring = True, .TextAlign = ContentAlignment.MiddleLeft, .Text = "Bereit"}
    Private ReadOnly ctxMenu As New ContextMenuStrip()
    Private ReadOnly tips As New ToolTip()

    Private ReadOnly settings As AppSettings = AppSettings.Load()
    Private cts As CancellationTokenSource
    Private lastXml As String = ""
    Private lastHosts As New List(Of HostInfo)

    Public Sub New()
        Text = "NetScan – nmap-Frontend"
        Width = 1150
        Height = 680
        StartPosition = FormStartPosition.CenterScreen

        Dim row1 As New FlowLayoutPanel With {.Dock = DockStyle.Top, .AutoSize = True, .Padding = New Padding(4, 4, 4, 0)}
        row1.Controls.AddRange(New Control() {MkLabel("Bereich:"), txtTarget, MkLabel("Ports:"), txtPorts})

        Dim row2 As New FlowLayoutPanel With {.Dock = DockStyle.Top, .AutoSize = True, .Padding = New Padding(4, 0, 4, 0)}
        row2.Controls.AddRange(New Control() {MkLabel("nmap-Optionen:"), txtExtra, chkDns, chkNetBios, btnScan, btnCancel, btnCopy, btnSaveXml})

        Dim row3 As New Panel With {.Dock = DockStyle.Top, .Height = 30, .Padding = New Padding(6, 3, 6, 3)}
        row3.Controls.Add(txtCmd)

        Dim status As New StatusStrip()
        status.Items.Add(lblStatus)

        ' Reihenfolge wichtig: Fill zuerst, oberste Zeile zuletzt
        Controls.Add(list)
        Controls.Add(status)
        Controls.Add(row3)
        Controls.Add(row2)
        Controls.Add(row1)

        ' Enter in einem Eingabefeld startet den Scan (kein AcceptButton, damit Enter im Baum frei bleibt)
        For Each tb In {txtTarget, txtPorts, txtExtra}
            AddHandler tb.KeyDown, AddressOf OnInputKeyDown
        Next

        tips.SetToolTip(txtTarget, "z. B. 10.1.1.0/24   oder   10.1.1.1-50   oder mehrere durch Leerzeichen")
        tips.SetToolTip(txtPorts, "TCP-Ports, Komma-getrennt, Bereiche mit -   (leer = nmap-Standard Top 1000)")
        tips.SetToolTip(txtExtra,
            "Zusätzliche nmap-Optionen (Host-Erkennung)" & vbCrLf &
            "-PE                 nur ICMP-Echo (zuverlässig über VPN)" & vbCrLf &
            "-PE -PS80,443,502   zusätzlich TCP-SYN-Ping für Geräte ohne Ping-Antwort" & vbCrLf &
            "-Pn                 alle Adressen als aktiv annehmen (langsam!)" & vbCrLf &
            "-sV                 Dienst-/Versionserkennung (langsamer)")
        tips.SetToolTip(chkDns,
            "Namen über Windows auflösen (DNS-PTR, LLMNR, NetBIOS – wie ""ping -a"")," & vbCrLf &
            "parallel zum Scan. Geräte ohne DNS-Eintrag und ohne NetBIOS bleiben ohne Namen.")
        tips.SetToolTip(chkNetBios,
            "Fragt NetBIOS (UDP 137) ab: liefert Name und MAC auch über VPN/Router," & vbCrLf &
            "aber nur von Windows-/Samba-Geräten. Im lokalen LAN kommt die MAC ohnehin per ARP.")
        tips.SetToolTip(txtCmd, "Der ausgeführte nmap-Befehl – kann direkt in Zenmap/cmd verwendet werden")

        txtTarget.Text = settings.Target
        txtPorts.Text = settings.Ports
        txtExtra.Text = settings.Extra
        chkDns.Checked = settings.ResolveDns
        chkNetBios.Checked = settings.NetBios
        list.ColumnWidths = settings.ColumnWidths

        AddHandler btnScan.Click, AddressOf OnScan
        AddHandler btnCancel.Click, Sub() cts?.Cancel()
        AddHandler btnCopy.Click, AddressOf OnCopy
        AddHandler btnSaveXml.Click, AddressOf OnSaveXml
        AddHandler list.PortActivated, AddressOf Execute
        AddHandler list.MouseUp, AddressOf OnListMouseUp
        AddHandler list.KeyDown, AddressOf OnListKeyDown
        AddHandler FormClosing, AddressOf MainForm_FormClosing
    End Sub

    Private Sub OnInputKeyDown(sender As Object, e As KeyEventArgs)
        If e.KeyCode = Keys.Enter Then
            e.SuppressKeyPress = True
            OnScan(sender, EventArgs.Empty)
        End If
    End Sub

    Private Sub AddMenu(caption As String, action As Action)
        Dim item = ctxMenu.Items.Add(caption)
        AddHandler item.Click, Sub() action()
    End Sub

    Private Shared Function MkLabel(t As String) As Label
        Return New Label With {.Text = t, .AutoSize = True, .Margin = New Padding(3, 7, 3, 0)}
    End Function

    ' ------------------------------------------------------------ Scan

    Private Async Sub OnScan(sender As Object, e As EventArgs)
        If cts IsNot Nothing Then Return ' läuft bereits

        Dim nmap = NmapRunner.FindNmap(settings.NmapPath)
        If nmap = "" Then
            Using dlg As New OpenFileDialog With {.Title = "nmap.exe nicht gefunden – bitte auswählen",
                                                 .Filter = "nmap.exe|nmap.exe|Programme|*.exe"}
                If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
                nmap = dlg.FileName
                settings.NmapPath = nmap
            End Using
        End If

        Dim target = txtTarget.Text.Trim()
        Dim ports = txtPorts.Text.Replace(" ", "")
        If Not NmapRunner.TargetValid(target) Then
            MessageBox.Show(Me, "Bitte einen gültigen Bereich angeben, z. B. 10.1.1.0/24", Text)
            Return
        End If
        If Not NmapRunner.PortsValid(ports) Then
            MessageBox.Show(Me, "Ports bitte als Liste angeben, z. B. 22,80,443,8000-8100", Text)
            Return
        End If

        Dim xmlPath = Path.Combine(Path.GetTempPath(), $"netscan_{DateTime.Now:yyyyMMdd_HHmmss}.xml")
        Dim args = NmapRunner.BuildArguments(target, ports, txtExtra.Text.Trim(), xmlPath, chkNetBios.Checked)
        txtCmd.Text = $"""{nmap}"" {args}"

        SetBusy(True)
        list.ClearHosts()
        live.Clear()
        lastHosts.Clear()
        lastXml = ""
        scanPercent = ""
        resolveNames = chkDns.Checked
        scanId += 1
        pendingNames = 0
        namesFound = 0
        scanSummary = ""
        scanHint = ""
        Dim parser As New NmapLiveParser()
        cts = New CancellationTokenSource()
        Dim sw = Stopwatch.StartNew()
        Dim prog As New Progress(Of String)(Sub(line) OnNmapLine(parser, line))

        Try
            lblStatus.Text = "Scan läuft …"
            Dim res = Await NmapRunner.RunAsync(nmap, args, prog, cts.Token)
            sw.Stop()
            Await Task.Delay(150) ' letzte Live-Meldungen abarbeiten lassen

            If res.Cancelled Then
                lastHosts = live.Values.OrderBy(Function(x) x.SortKey).ToList()
                scanSummary = $"Abgebrochen – {lastHosts.Count} Hosts bis dahin gefunden"
                Return
            End If
            If Not File.Exists(xmlPath) OrElse New FileInfo(xmlPath).Length = 0 Then
                lblStatus.Text = "Fehler."
                MessageBox.Show(Me, "nmap hat kein Ergebnis geliefert (Exitcode " & res.ExitCode & ")." &
                                vbCrLf & vbCrLf & res.StdErr, Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
                Return
            End If

            ' Endergebnis aus dem XML übernehmen (Dienstnamen, NetBIOS usw.)
            For Each h In NmapRunner.ParseXml(xmlPath)
                MergeHost(h)
            Next
            lastXml = xmlPath
            lastHosts = live.Values.OrderBy(Function(x) x.SortKey).ToList()
            scanSummary = $"Scan fertig: {lastHosts.Count} Hosts aktiv – Dauer {sw.Elapsed.TotalSeconds:0} s – {DateTime.Now:HH:mm:ss}"
            If res.StdErr.Trim() <> "" Then
                scanHint = "   (nmap-Hinweis: " & res.StdErr.Trim().Split({vbLf}, StringSplitOptions.None)(0).Trim() & ")"
            End If
        Catch ex As Exception
            lblStatus.Text = "Fehler."
            MessageBox.Show(Me, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        Finally
            cts.Dispose()
            cts = Nothing
            SetBusy(False)
            If scanSummary <> "" Then UpdateStatus()
        End Try
    End Sub

    Private Sub SetBusy(busy As Boolean)
        btnScan.Enabled = Not busy
        btnCancel.Enabled = busy
        btnCopy.Enabled = Not busy AndAlso lastHosts.Count > 0
        btnSaveXml.Enabled = Not busy AndAlso lastXml <> ""
    End Sub

    ' ------------------------------------------------------------ Live-Baum

    Private ReadOnly live As New Dictionary(Of String, HostInfo)
    Private scanPercent As String = ""
    Private resolveNames As Boolean
    Private scanId As Integer
    Private ReadOnly dnsLimit As New SemaphoreSlim(16)

    Private Sub OnNmapLine(parser As NmapLiveParser, line As String)
        Dim u = parser.Parse(line)
        If u Is Nothing Then Return
        If u.Percent <> "" Then
            scanPercent = u.Percent
            UpdateStatus()
            Return
        End If
        Dim h As New HostInfo With {.Ip = u.Ip, .Hostname = u.Hostname, .Mac = u.Mac, .Vendor = u.Vendor}
        If u.Port IsNot Nothing Then h.Ports.Add(u.Port)
        MergeHost(h)
        UpdateStatus()
    End Sub

    Private pendingNames As Integer
    Private namesFound As Integer
    Private scanSummary As String = ""
    Private scanHint As String = ""

    ''' <summary>Statuszeile: Scan-Fortschritt bzw. Ergebnis, dazu Stand der Namensauflösung.</summary>
    Private Sub UpdateStatus()
        Dim t As String
        If cts IsNot Nothing Then
            t = "Scan läuft … " & If(scanPercent <> "", scanPercent & " %  –  ", "") & live.Count & " Hosts gefunden"
        ElseIf scanSummary <> "" Then
            t = scanSummary
        Else
            Return
        End If
        If resolveNames AndAlso live.Count > 0 Then
            If pendingNames > 0 Then
                t &= $"  –  Namensauflösung läuft … ({pendingNames} offen)"
            ElseIf cts Is Nothing Then
                t &= $"  –  Namensauflösung fertig: {namesFound} von {live.Count} Namen gefunden"
            End If
        End If
        lblStatus.Text = t & scanHint
    End Sub

    ''' <summary>Host anlegen oder ergänzen und in der Liste aktualisieren.</summary>
    Private Sub MergeHost(src As HostInfo)
        Dim h As HostInfo = Nothing
        If Not live.TryGetValue(src.Ip, h) Then
            h = New HostInfo With {.Ip = src.Ip}
            live(src.Ip) = h
            If resolveNames Then
                pendingNames += 1
                ResolveName(h, scanId)
            End If
        End If

        If src.Hostname <> "" Then h.Hostname = src.Hostname
        If src.NetBiosName <> "" Then h.NetBiosName = src.NetBiosName
        If src.Mac <> "" AndAlso h.Mac = "" Then
            h.Mac = src.Mac
            h.Vendor = src.Vendor
        ElseIf src.Vendor <> "" AndAlso h.Vendor = "" AndAlso src.Mac = h.Mac Then
            h.Vendor = src.Vendor
        End If

        For Each p In src.Ports
            Dim pp = p
            Dim existing = h.Ports.FirstOrDefault(Function(x) x.Port = pp.Port AndAlso x.Protocol = pp.Protocol)
            If existing Is Nothing Then
                h.Ports.Add(p)
                h.Ports.Sort(Function(a, b) a.Port.CompareTo(b.Port))
            ElseIf p.Service <> "" Then
                existing.Service = p.Service
                existing.Tunnel = p.Tunnel
            End If
        Next
        list.RefreshHost(h)
    End Sub

    ''' <summary>
    ''' Name über den Windows-Resolver (DNS-PTR, LLMNR, NetBIOS - wie "ping -a").
    ''' nmap fragt selbst nur die DNS-Server direkt ab und findet im LAN daher oft nichts.
    ''' </summary>
    Private Async Sub ResolveName(h As HostInfo, forScan As Integer)
        Dim found = False
        Await dnsLimit.WaitAsync()
        Try
            Dim lookup = Net.Dns.GetHostEntryAsync(Net.IPAddress.Parse(h.Ip))
            Dim done = Await Task.WhenAny(lookup, Task.Delay(5000))
            If done IsNot lookup OrElse lookup.IsFaulted OrElse lookup.IsCanceled Then Return
            Dim name = lookup.Result.HostName
            If String.IsNullOrEmpty(name) OrElse name = h.Ip Then Return
            If forScan <> scanId Then Return ' inzwischen neuer Scan gestartet
            h.Hostname = name
            found = True
            list.RefreshHost(h)
        Catch
            ' kein Name gefunden
        Finally
            dnsLimit.Release()
            If forScan = scanId Then
                pendingNames -= 1
                If found Then namesFound += 1
                UpdateStatus()
            End If
        End Try
    End Sub

    ' ------------------------------------------------------------ Listen-Bedienung

    Private Sub OnListKeyDown(sender As Object, e As KeyEventArgs)
        Dim r = list.SelectedRow
        If r Is Nothing Then Return
        If e.Control AndAlso e.KeyCode = Keys.C Then
            Clipboard.SetText(r.Host.Ip)
            e.Handled = True
        End If
    End Sub

    Private Sub OnListMouseUp(sender As Object, e As MouseEventArgs)
        If e.Button <> MouseButtons.Right Then Return
        Dim r = list.RowAt(e.Location)
        If r Is Nothing Then Return
        Dim h = r.Host
        Dim selPort = r.Port

        ctxMenu.Items.Clear()
        For Each p In h.Ports.Where(Function(x) x.Action <> PortAction.None)
            Dim caption As String
            Select Case p.Action
                Case PortAction.Http, PortAction.Https : caption = "Öffnen: " & p.Url(h.Ip)
                Case PortAction.Rdp : caption = $"RDP-Verbindung ({p.Port})"
                Case PortAction.Ssh : caption = $"SSH-Verbindung ({p.Port})"
                Case Else : caption = $"Telnet ({p.Port})"
            End Select
            Dim item = ctxMenu.Items.Add(caption)
            If p Is selPort Then item.Font = New Font(item.Font, FontStyle.Bold)
            Dim port = p
            AddHandler item.Click, Sub() Execute(h, port)
        Next
        If ctxMenu.Items.Count > 0 Then ctxMenu.Items.Add(New ToolStripSeparator())

        AddMenu("Im Browser öffnen (http)", Sub() OpenShell("http://" & h.Ip))
        AddMenu("Im Browser öffnen (https)", Sub() OpenShell("https://" & h.Ip))
        AddMenu("RDP-Verbindung", Sub() StartProc("mstsc.exe", "/v:" & h.Ip))
        AddMenu("Ping -t", Sub() StartProc("cmd.exe", "/k ping -t " & h.Ip))
        ctxMenu.Items.Add(New ToolStripSeparator())
        AddMenu("Alle aufklappen", Sub() list.ExpandAll(True))
        AddMenu("Alle zuklappen", Sub() list.ExpandAll(False))
        ctxMenu.Items.Add(New ToolStripSeparator())
        AddMenu("IP kopieren", Sub() Clipboard.SetText(h.Ip))
        If h.Name <> "" Then AddMenu("Name kopieren", Sub() Clipboard.SetText(h.Name))
        If h.Mac <> "" Then AddMenu("MAC kopieren", Sub() Clipboard.SetText(h.Mac))
        AddMenu("Zeile kopieren", Sub() Clipboard.SetText(String.Join(vbTab, h.Ip, h.Name, h.Mac, h.Vendor, h.PortList)))
        ctxMenu.Show(list, e.Location)
    End Sub

    Private Sub Execute(h As HostInfo, p As PortInfo)
        Select Case p.Action
            Case PortAction.Http, PortAction.Https
                OpenShell(p.Url(h.Ip))
            Case PortAction.Rdp
                StartProc("mstsc.exe", "/v:" & h.Ip & If(p.Port = 3389, "", ":" & p.Port.ToString()))
            Case PortAction.Ssh
                Dim user = AskText($"Benutzername für SSH auf {h.Ip} (leer = Windows-Benutzer):", "SSH", settings.SshUser)
                If user Is Nothing Then Return ' abgebrochen
                settings.SshUser = user.Trim()
                Dim dest = If(settings.SshUser <> "", settings.SshUser & "@", "") & h.Ip
                StartProc("cmd.exe", $"/k ssh {dest} -p {p.Port}")
            Case PortAction.Telnet
                StartProc("cmd.exe", $"/k telnet {h.Ip} {p.Port}")
        End Select
    End Sub

    ''' <summary>Kleiner Eingabedialog; Nothing bei Abbrechen.</summary>
    Private Function AskText(prompt As String, title As String, defaultValue As String) As String
        Using f As New Form With {.Text = title, .FormBorderStyle = FormBorderStyle.FixedDialog, .MinimizeBox = False,
                                  .MaximizeBox = False, .StartPosition = FormStartPosition.CenterParent,
                                  .ClientSize = New Size(380, 110), .ShowInTaskbar = False}
            Dim lbl As New Label With {.Text = prompt, .Left = 10, .Top = 10, .Width = 360, .Height = 20}
            Dim tb As New TextBox With {.Text = defaultValue, .Left = 10, .Top = 36, .Width = 360}
            Dim ok As New Button With {.Text = "OK", .DialogResult = DialogResult.OK, .Left = 214, .Top = 72, .Width = 75}
            Dim cancel As New Button With {.Text = "Abbrechen", .DialogResult = DialogResult.Cancel, .Left = 295, .Top = 72, .Width = 75}
            f.Controls.AddRange(New Control() {lbl, tb, ok, cancel})
            f.AcceptButton = ok
            f.CancelButton = cancel
            If f.ShowDialog(Me) <> DialogResult.OK Then Return Nothing
            Return tb.Text
        End Using
    End Function

    Private Sub OpenShell(target As String)
        Try
            Process.Start(New ProcessStartInfo(target) With {.UseShellExecute = True})
        Catch ex As Exception
            MessageBox.Show(Me, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning)
        End Try
    End Sub

    Private Sub StartProc(file As String, args As String)
        Try
            Process.Start(New ProcessStartInfo(file, args) With {.UseShellExecute = True})
        Catch ex As Exception
            MessageBox.Show(Me, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning)
        End Try
    End Sub

    ' ------------------------------------------------------------ Export

    Private Sub OnCopy(sender As Object, e As EventArgs)
        Dim sb As New StringBuilder()
        sb.AppendLine("IP" & vbTab & "Name" & vbTab & "MAC" & vbTab & "Hersteller" & vbTab & "Offene Ports")
        For Each h In lastHosts
            sb.AppendLine(String.Join(vbTab, h.Ip, h.Name, h.Mac, h.Vendor,
                                      String.Join(", ", h.Ports.Select(Function(p) $"{p.Port} {p.Service}".Trim()))))
        Next
        Clipboard.SetText(sb.ToString())
        lblStatus.Text = $"{lastHosts.Count} Zeilen in die Zwischenablage kopiert (für Excel/Doku)."
    End Sub

    Private Sub OnSaveXml(sender As Object, e As EventArgs)
        If lastXml = "" OrElse Not File.Exists(lastXml) Then Return
        Using dlg As New SaveFileDialog With {.Filter = "nmap-XML|*.xml", .FileName = Path.GetFileName(lastXml)}
            If dlg.ShowDialog(Me) = DialogResult.OK Then File.Copy(lastXml, dlg.FileName, True)
        End Using
    End Sub

    Private Sub MainForm_FormClosing(sender As Object, e As FormClosingEventArgs)
        cts?.Cancel()
        settings.Target = txtTarget.Text.Trim()
        settings.Ports = txtPorts.Text.Trim()
        settings.Extra = txtExtra.Text.Trim()
        settings.ResolveDns = chkDns.Checked
        settings.NetBios = chkNetBios.Checked
        settings.ColumnWidths = list.ColumnWidths
        settings.Save()
    End Sub
End Class
