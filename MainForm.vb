Imports System.Diagnostics
Imports System.Drawing
Imports System.IO
Imports System.Text
Imports System.Threading
Imports System.Windows.Forms

Public Class MainForm
    Inherits Form

    ' ------------------------------------------------------------ Steuerelemente

    Private ReadOnly cboTarget As New ComboBox With {.Width = 290, .DropDownStyle = ComboBoxStyle.DropDown,
                                                     .AutoCompleteMode = AutoCompleteMode.SuggestAppend,
                                                     .AutoCompleteSource = AutoCompleteSource.ListItems,
                                                     .MaxDropDownItems = 15}
    Private ReadOnly btnNetworks As New Button With {.Text = "Netzwerke ▾", .AutoSize = True, .Margin = New Padding(0, 2, 6, 0)}
    Private ReadOnly netMenu As New ContextMenuStrip With {.ShowCheckMargin = True, .ShowImageMargin = False}
    Private ReadOnly txtPorts As New TextBox With {.Width = 260}
    Private ReadOnly txtFilter As New TextBox With {.Width = 170}
    Private ReadOnly lblFilterCount As New Label With {.AutoSize = True, .Visible = False, .Margin = New Padding(3, 7, 3, 0), .ForeColor = Color.DimGray}
    Private ReadOnly chkDns As New CheckBox With {.Text = "Namen auflösen", .AutoSize = True, .Margin = New Padding(6, 6, 6, 0)}
    Private ReadOnly chkNetBios As New CheckBox With {.Text = "NetBIOS (Name/MAC)", .AutoSize = True, .Margin = New Padding(6, 6, 6, 0)}
    Private ReadOnly chkCompare As New CheckBox With {.Text = "Vergleichen", .AutoSize = True, .Margin = New Padding(6, 6, 6, 0)}
    Private ReadOnly btnScan As New Button With {.Text = "Scannen", .AutoSize = True}
    Private ReadOnly btnCancel As New Button With {.Text = "Abbrechen", .AutoSize = True, .Enabled = False}
    Private ReadOnly btnCopy As New Button With {.Text = "Liste kopieren", .AutoSize = True, .Enabled = False}
    Private ReadOnly btnReport As New Button With {.Text = "Bericht …", .AutoSize = True, .Enabled = False}
    Private ReadOnly btnFile As New Button With {.Text = "Datei ▾", .AutoSize = True}
    Private ReadOnly fileMenu As New ContextMenuStrip()
    Private ReadOnly chkAdvanced As New CheckBox With {.Text = "Erweitert", .AutoSize = True, .Appearance = Appearance.Button}
    Private ReadOnly chkHelp As New CheckBox With {.Text = "Hilfe", .AutoSize = True, .Appearance = Appearance.Button}
    Private ReadOnly lblHelp As New Label With {.Dock = DockStyle.Top, .AutoSize = True, .Visible = False,
                                                .BackColor = Color.FromArgb(255, 251, 235), .Padding = New Padding(10, 6, 10, 6),
                                                .Font = New Font("Consolas", 9.0F)}

    ' Erweitert-Bereich
    Private ReadOnly pnlAdvanced As New TableLayoutPanel With {.Dock = DockStyle.Top, .AutoSize = True, .ColumnCount = 1,
                                                               .Padding = New Padding(4, 0, 4, 2)}
    Private ReadOnly txtExtra As New TextBox With {.Width = 300}
    Private ReadOnly lblNmap As New Label With {.AutoSize = True, .Margin = New Padding(3, 7, 3, 0)}
    Private ReadOnly btnNmapPath As New Button With {.Text = "Ändern …", .AutoSize = True}
    Private ReadOnly txtCmd As New TextBox With {.ReadOnly = True, .Dock = DockStyle.Fill}

    Private ReadOnly list As New HostList With {.Dock = DockStyle.Fill}
    Private ReadOnly lblStatus As New ToolStripStatusLabel With {.Spring = True, .TextAlign = ContentAlignment.MiddleLeft, .Text = "Bereit"}
    Private ReadOnly progBar As New ToolStripProgressBar With {.Width = 220, .Maximum = 1000, .Visible = False}
    Private ReadOnly lblVersion As New ToolStripStatusLabel With {.IsLink = True, .LinkBehavior = LinkBehavior.HoverUnderline,
                                                                  .Margin = New Padding(12, 3, 4, 2)}
    Private latestRelease As UpdateChecker.LatestRelease
    Private ReadOnly lblNames As New ToolStripStatusLabel With {.Text = "Namen", .Visible = False}
    Private ReadOnly namesBar As New ToolStripProgressBar With {.Width = 90, .Style = ProgressBarStyle.Marquee,
                                                                .MarqueeAnimationSpeed = 30, .Visible = False}
    Private ReadOnly ctxMenu As New ContextMenuStrip()
    Private ReadOnly tips As New ToolTip()

    Private ReadOnly settings As AppSettings = AppSettings.Load()
    Private cts As CancellationTokenSource
    Private lastXml As String = ""
    Private lastHosts As New List(Of HostInfo)
    Private lastTarget As String = ""
    Private lastCmd As String = ""
    Private lastScanTime As DateTime

    Public Sub New()
        Text = "NetScan " & UpdateChecker.CurrentVersionText & " – nmap-Frontend"
        Width = 1200
        Height = 720
        StartPosition = FormStartPosition.CenterScreen
        Try
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath)
        Catch
        End Try

        Dim row1 As New FlowLayoutPanel With {.Dock = DockStyle.Top, .AutoSize = True, .Padding = New Padding(4, 4, 4, 0)}
        row1.Controls.AddRange(New Control() {MkLabel("Bereich:"), cboTarget, btnNetworks, MkLabel("Ports:"), txtPorts,
                                              MkLabel("   Filter:"), txtFilter, lblFilterCount})

        Dim row2 As New FlowLayoutPanel With {.Dock = DockStyle.Top, .AutoSize = True, .Padding = New Padding(4, 0, 4, 2)}
        row2.Controls.AddRange(New Control() {chkDns, chkNetBios, chkCompare, btnScan, btnCancel, btnCopy, btnReport, btnFile, chkAdvanced, chkHelp})

        Dim advRow As New FlowLayoutPanel With {.AutoSize = True, .Dock = DockStyle.Fill, .Margin = New Padding(0)}
        advRow.Controls.AddRange(New Control() {MkLabel("nmap-Optionen:"), txtExtra, MkLabel("   nmap:"), lblNmap, btnNmapPath})
        pnlAdvanced.Controls.Add(advRow, 0, 0)
        Dim cmdRow As New Panel With {.Height = 26, .Dock = DockStyle.Fill, .Padding = New Padding(2, 2, 2, 2)}
        cmdRow.Controls.Add(txtCmd)
        pnlAdvanced.Controls.Add(cmdRow, 0, 1)

        Dim status As New StatusStrip()
        status.Items.Add(lblStatus)
        status.Items.Add(lblNames)
        status.Items.Add(namesBar)
        status.Items.Add(progBar)
        status.Items.Add(lblVersion)

        ' Reihenfolge wichtig: Fill zuerst, oberste Zeile zuletzt
        Controls.Add(list)
        Controls.Add(status)
        Controls.Add(lblHelp)
        Controls.Add(pnlAdvanced)
        Controls.Add(row2)
        Controls.Add(row1)

        For Each c As Control In New Control() {cboTarget, txtPorts, txtExtra}
            AddHandler c.KeyDown, AddressOf OnInputKeyDown
        Next

        tips.SetToolTip(cboTarget,
            "z. B. 10.1.1.0/24   oder   10.1.1.1-50" & vbCrLf &
            "Mehrere Bereiche mit Leerzeichen oder ; trennen: 10.1.1.0/24; 10.1.2.0/24" & vbCrLf &
            "Frühere Bereiche werden beim Tippen vorgeschlagen (Liste über den Pfeil).")
        tips.SetToolTip(btnNetworks, "Netze dieses PCs auswählen (LAN/WLAN zuerst, dann VPN, dann virtuelle Netze)." & vbCrLf &
                                     "Strg+Klick auf ein Netz fügt es zum Bereich hinzu.")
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
        tips.SetToolTip(txtFilter,
            "Liste filtern (Strg+F): IP, Name, MAC, Hersteller, Typ, Port oder Dienst." & vbCrLf &
            "Mehrere Begriffe mit Leerzeichen = alle müssen passen. Esc leert das Feld.")
        tips.SetToolTip(btnCancel, "Laufenden Scan abbrechen (Esc) – bis dahin gefundene Hosts bleiben stehen")
        tips.SetToolTip(chkCompare,
            "Liste beim nächsten Scan stehen lassen und Änderungen markieren:" & vbCrLf &
            "grün = neu, rot = nicht mehr erreichbar, orange = Ports/MAC geändert." & vbCrLf &
            "Verglichen werden nur Adressen, die im neuen Bereich liegen; Ports nur bei gleicher Portliste.")
        tips.SetToolTip(chkHelp, "Hinweise zur Eingabe von Bereichen, Ports und Filter ein-/ausblenden")
        tips.SetToolTip(chkAdvanced, "nmap-Optionen, nmap-Pfad und ausgeführten Befehl ein-/ausblenden")
        tips.SetToolTip(btnReport, "Druckbaren Bericht im Browser öffnen (Drucken oder als PDF speichern)")
        tips.SetToolTip(txtCmd, "Der ausgeführte nmap-Befehl – kann direkt in Zenmap/cmd verwendet werden")

        SetupButtonIcons()
        lblHelp.AutoSize = False   ' volle Breite; Höhe wird beim Einblenden aus dem Text berechnet
        lblHelp.Text = HelpText
        LoadHistory()
        cboTarget.Text = settings.Target
        If settings.PrefillNetwork Then
            Try
                Dim first = NetworkInfo.GetNetworks().FirstOrDefault(Function(n) n.Kind = NetworkInfo.Group.Local)
                If first IsNot Nothing Then cboTarget.Text = first.Cidr
            Catch
            End Try
        End If
        txtPorts.Text = settings.Ports
        txtExtra.Text = settings.Extra
        chkDns.Checked = settings.ResolveDns
        chkNetBios.Checked = settings.NetBios
        chkCompare.Checked = settings.CompareWithLast
        chkAdvanced.Checked = settings.ShowAdvanced
        pnlAdvanced.Visible = settings.ShowAdvanced
        list.ColumnWidths = settings.ColumnWidths
        UpdateNmapLabel()
        lblVersion.Text = "Version " & UpdateChecker.CurrentVersionText
        lblVersion.ToolTipText = "Info, Änderungen und Update-Prüfung (F1)"
        AddHandler lblVersion.Click, Sub() ShowAbout()
        AddHandler Shown, Async Sub() Await CheckForUpdateAsync()

        AddHandler btnScan.Click, AddressOf OnScan
        AddHandler btnCancel.Click, Sub() cts?.Cancel()
        AddHandler btnCopy.Click, AddressOf OnCopy
        AddHandler btnReport.Click, AddressOf OnReport
        AddHandler btnFile.Click, AddressOf OnFileClick
        AddHandler chkAdvanced.CheckedChanged, Sub() pnlAdvanced.Visible = chkAdvanced.Checked
        AddHandler chkHelp.CheckedChanged, Sub()
                                               lblHelp.Height = TextRenderer.MeasureText(lblHelp.Text, lblHelp.Font).Height +
                                                                lblHelp.Padding.Vertical + 4
                                               lblHelp.Visible = chkHelp.Checked
                                           End Sub
        AddHandler btnNmapPath.Click, AddressOf OnChooseNmap
        AddHandler btnNetworks.Click, AddressOf OnNetworksClick
        AddHandler list.PortActivated, AddressOf Execute
        AddHandler list.MouseUp, AddressOf OnListMouseUp
        AddHandler list.KeyDown, AddressOf OnListKeyDown
        AddHandler FormClosing, AddressOf MainForm_FormClosing
        AddHandler txtFilter.TextChanged, Sub() list.FilterText = txtFilter.Text
        AddHandler txtFilter.KeyDown, AddressOf OnFilterKeyDown
        AddHandler list.VisibleCountChanged, AddressOf OnVisibleCountChanged
        KeyPreview = True
        AddHandler KeyDown, AddressOf OnFormKeyDown
    End Sub

    Private Sub OnInputKeyDown(sender As Object, e As KeyEventArgs)
        ' Umschalt+Entf in der aufgeklappten Verlaufsliste: Eintrag entfernen (wie im Browser)
        If sender Is cboTarget AndAlso e.KeyCode = Keys.Delete AndAlso e.Shift AndAlso cboTarget.DroppedDown AndAlso
           cboTarget.SelectedIndex >= 0 Then
            Dim entry = CStr(cboTarget.SelectedItem)
            settings.History.RemoveAll(Function(x) String.Equals(x, entry, StringComparison.OrdinalIgnoreCase))
            Dim idx = cboTarget.SelectedIndex
            cboTarget.Items.RemoveAt(idx)
            If cboTarget.Items.Count > 0 Then cboTarget.SelectedIndex = Math.Min(idx, cboTarget.Items.Count - 1)
            settings.Save()
            e.SuppressKeyPress = True
            e.Handled = True
            Return
        End If
        If e.KeyCode = Keys.Enter Then
            If sender Is cboTarget AndAlso cboTarget.DroppedDown Then Return
            e.SuppressKeyPress = True
            OnScan(sender, EventArgs.Empty)
        End If
    End Sub

    Private Sub OnFilterKeyDown(sender As Object, e As KeyEventArgs)
        If e.KeyCode = Keys.Escape Then
            txtFilter.Clear()
            e.SuppressKeyPress = True
        ElseIf e.KeyCode = Keys.Enter OrElse e.KeyCode = Keys.Down Then
            list.Focus()
            If list.Items.Count > 0 AndAlso list.SelectedItems.Count = 0 Then
                list.Items(0).Selected = True
                list.Items(0).Focused = True
            End If
            e.SuppressKeyPress = True
        End If
    End Sub

    Private Sub OnFormKeyDown(sender As Object, e As KeyEventArgs)
        If e.Control AndAlso e.KeyCode = Keys.S AndAlso cts Is Nothing Then
            SaveScan()
            e.SuppressKeyPress = True
            Return
        End If
        If e.Control AndAlso e.KeyCode = Keys.O AndAlso cts Is Nothing Then
            OpenScan(compare:=False)
            e.SuppressKeyPress = True
            Return
        End If
        If e.KeyCode = Keys.F1 Then
            ShowAbout()
            e.SuppressKeyPress = True
            Return
        End If
        If e.KeyCode = Keys.Escape AndAlso cts IsNot Nothing AndAlso Not txtFilter.Focused AndAlso Not cboTarget.DroppedDown Then
            cts.Cancel()
            e.SuppressKeyPress = True
        ElseIf e.Control AndAlso e.KeyCode = Keys.F Then
            txtFilter.Focus()
            txtFilter.SelectAll()
            e.SuppressKeyPress = True
        End If
    End Sub

    ' ------------------------------------------------------------ Netzwerk-Auswahl

    Private Sub OnNetworksClick(sender As Object, e As EventArgs)
        Dim nets As List(Of NetworkInfo.Entry)
        Try
            Cursor = Cursors.WaitCursor
            nets = NetworkInfo.GetNetworks()
        Catch ex As Exception
            nets = New List(Of NetworkInfo.Entry)
        Finally
            Cursor = Cursors.Default
        End Try

        netMenu.Items.Clear()
        Dim mono As New Font("Consolas", 9.0F)
        Dim groups = {
            (NetworkInfo.Group.Local, "Netze dieses PCs (LAN / WLAN)"),
            (NetworkInfo.Group.Vpn, "Über VPN erreichbar"),
            (NetworkInfo.Group.Virtual, "Virtuelle Netze (Hyper-V, WSL, Docker …)")}
        For Each grp In groups
            Dim items = nets.Where(Function(n) n.Kind = grp.Item1).ToList()
            If items.Count = 0 Then Continue For
            If netMenu.Items.Count > 0 Then netMenu.Items.Add(New ToolStripSeparator())
            netMenu.Items.Add(New ToolStripMenuItem(grp.Item2) With {.Enabled = False, .Font = New Font(netMenu.Font, FontStyle.Bold)})
            Dim lastClient As String = Nothing
            For Each n In items
                ' bei VPN: Untertitel je Client (FortiClient, OpenVPN, WireGuard …)
                If grp.Item1 = NetworkInfo.Group.Vpn AndAlso n.VpnClient & n.AdapterName <> lastClient Then
                    lastClient = n.VpnClient & n.AdapterName
                    netMenu.Items.Add(New ToolStripMenuItem("  " & n.VpnClient & " – Adapter " & n.AdapterName) With {
                                      .Enabled = False, .Font = New Font(netMenu.Font, FontStyle.Italic)})
                End If
                AddNetItem(n.Label & If(n.AddressCount > 1024, $"  ({n.AddressCount:N0} Adressen!)", ""),
                           n.Cidr, $"{n.AdapterDesc}{vbCrLf}{n.AddressCount:N0} Adressen", mono,
                           If(grp.Item1 = NetworkInfo.Group.Virtual, Color.Gray, SystemColors.ControlText))
                ' großes Netz: zusätzlich nur das eigene /24 anbieten
                If n.Prefix < 24 AndAlso n.OwnIp <> "" Then
                    Dim own24 = NetworkInfo.NetworkOf(Net.IPAddress.Parse(n.OwnIp), 24) & "/24"
                    AddNetItem("   └ nur eigenes /24: " & own24, own24, "254 Adressen", mono, SystemColors.ControlText)
                End If
            Next
        Next
        If netMenu.Items.Count = 0 Then
            netMenu.Items.Add(New ToolStripMenuItem("Keine aktiven IPv4-Netze gefunden") With {.Enabled = False})
        End If

        netMenu.Items.Add(New ToolStripSeparator())
        Dim prefill As New ToolStripMenuItem("Beim Start das erste Netz eintragen") With {.Checked = settings.PrefillNetwork, .CheckOnClick = True}
        AddHandler prefill.CheckedChanged, Sub() settings.PrefillNetwork = prefill.Checked
        netMenu.Items.Add(prefill)
        netMenu.Items.Add(New ToolStripMenuItem("Strg+Klick: Netz zum Bereich hinzufügen") With {.Enabled = False})
        netMenu.Items.Add(New ToolStripSeparator())
        Dim hist As New ToolStripMenuItem("Verlauf bearbeiten …")
        AddHandler hist.Click, Sub() EditHistory()
        netMenu.Items.Add(hist)
        netMenu.Show(btnNetworks, New Point(0, btnNetworks.Height))
    End Sub

    Private Sub AddNetItem(text As String, cidr As String, tip As String, f As Font, color As Color)
        Dim it As New ToolStripMenuItem(text) With {.Font = f, .ToolTipText = tip, .ForeColor = color}
        AddHandler it.Click, Sub()
                                 Dim current = cboTarget.Text.Trim()
                                 If (ModifierKeys And Keys.Control) = Keys.Control AndAlso current <> "" Then
                                     If Not NmapRunner.NormalizeTarget(current).Split(" "c).Contains(cidr) Then
                                         cboTarget.Text = current & "; " & cidr
                                     End If
                                 Else
                                     cboTarget.Text = cidr
                                 End If
                                 cboTarget.Focus()
                                 cboTarget.SelectionStart = cboTarget.Text.Length
                             End Sub
        netMenu.Items.Add(it)
    End Sub

    ' ------------------------------------------------------------ Detail-Scan

    Private Sub StartDetailScan(h As HostInfo, prof As DetailProfile)
        Dim nmap = EnsureNmap()
        If nmap = "" Then Return
        Dim f As New DetailScanForm(nmap, h, prof)
        AddHandler f.ResultReady, AddressOf OnDetailResult
        f.Show(Me)
    End Sub

    ' Ergebnis eines Detail-Scans in die Liste übernehmen (zusätzliche Ports, Dienstversionen)
    Private Sub OnDetailResult(result As HostInfo)
        Dim known As HostInfo = Nothing
        If live.TryGetValue(result.Ip, known) Then
            For Each p In result.Ports
                If Not known.Ports.Any(Function(x) x.Port = p.Port AndAlso x.Protocol = p.Protocol) Then p.FromDetail = True
            Next
        Else
            For Each p In result.Ports
                p.FromDetail = True
            Next
        End If
        If result.Mac = "" AndAlso known IsNot Nothing Then result.Mac = known.Mac
        MergeHost(result)
        lastHosts = list.Hosts
        SetBusy(cts IsNot Nothing)
    End Sub

    Private Sub ShowAbout()
        Using f As New AboutForm(NmapRunner.FindNmap(settings.NmapPath), latestRelease)
            f.ShowDialog(Me)
        End Using
    End Sub

    ' Beim Start einmal auf GitHub nach einer neueren Version sehen (still, ohne Meldung bei Fehlern)
    Private Async Function CheckForUpdateAsync() As Task
        If Not settings.CheckUpdates Then Return
        latestRelease = Await UpdateChecker.GetLatestAsync()
        If UpdateChecker.IsNewer(latestRelease) Then
            lblVersion.Text = $"Update verfügbar: {latestRelease.Tag}"
            lblVersion.LinkColor = Color.FromArgb(194, 65, 12)
            lblVersion.Font = New Font(lblVersion.Font, FontStyle.Bold)
            lblVersion.ToolTipText = $"Installiert: {UpdateChecker.CurrentVersionText} – klicken für Details und Download"
        End If
    End Function

    Private Sub OnVisibleCountChanged(visible As Integer, total As Integer)
        lblFilterCount.Text = If(txtFilter.Text.Trim() <> "", $"{visible} von {total}", "")
        ' nur bei aktivem Filter einblenden, damit die Zeile sonst nicht umbricht
        lblFilterCount.Visible = lblFilterCount.Text <> ""
    End Sub

    Private Sub AddMenu(caption As String, action As Action)
        Dim item = ctxMenu.Items.Add(caption)
        AddHandler item.Click, Sub() action()
    End Sub

    Private Const HelpText As String =
        "Bereich – Beispiele   (Schaltfläche ""Netzwerke"" listet die Netze dieses PCs; Kommentar nach # möglich)" & vbCrLf &
        "  10.1.1.0/24                ganzes Netz (256 Adressen)" & vbCrLf &
        "  10.1.1.1-50                Adressen 1 bis 50" & vbCrLf &
        "  10.1.1-3.1-254             Netze 10.1.1.x bis 10.1.3.x" & vbCrLf &
        "  10.1.1.1,5,9               einzelne Adressen (Komma ohne Leerzeichen)" & vbCrLf &
        "  10.1.1.0/24; 10.1.2.0/24   mehrere Bereiche: mit ; oder Leerzeichen oder "", "" trennen" & vbCrLf &
        "  miniserver.local           Hostname" & vbCrLf &
        "Ports      22,80,443 oder 8000-8100 – leer = die 1000 häufigsten Ports (langsamer)" & vbCrLf &
        "Filter     IP, Name, MAC (auch ohne : oder mit -), Hersteller, Typ, Port, Dienst – mehrere Begriffe = alle müssen passen" & vbCrLf &
        "Vergleich  grün = neu, rot = nicht mehr erreichbar, orange = geändert, grau = wird noch geprüft" & vbCrLf &
        "Detail     Rechtsklick auf ein Gerät > Genauer scannen (Strg+D): mehr Ports, Versionen, Skripte, Betriebssystem, UDP" & vbCrLf &
        "Verlauf    Umschalt+Entf in der Auswahlliste entfernt einen Eintrag; Bearbeiten über Datei > Verlauf bearbeiten" & vbCrLf &
        "Datei      Strg+S = Scan speichern, Strg+O = öffnen; ""Mit gespeichertem Scan vergleichen"" zeigt Unterschiede" & vbCrLf &
        "Tasten     F1 = Info/Version   Enter = Scan starten   Esc = Scan abbrechen   Strg+F = Filter   Pfeil rechts/links = auf-/zuklappen"

    Private Sub SetupButtonIcons()
        Dim sz As Integer
        Using g = CreateGraphics()
            sz = Math.Max(16, CInt(16 * g.DpiX / 96))
        End Using
        Dim setIcon = Sub(b As ButtonBase, k As ButtonIcons.Kind)
                          b.Image = ButtonIcons.Create(k, sz)
                          b.TextImageRelation = TextImageRelation.ImageBeforeText
                          b.ImageAlign = ContentAlignment.MiddleLeft
                          b.Padding = New Padding(4, 0, 4, 0)
                      End Sub
        setIcon(btnScan, ButtonIcons.Kind.Play)
        setIcon(btnCancel, ButtonIcons.Kind.Stop)
        setIcon(btnCopy, ButtonIcons.Kind.Copy)
        setIcon(btnReport, ButtonIcons.Kind.Report)
        setIcon(btnFile, ButtonIcons.Kind.Save)
        setIcon(chkAdvanced, ButtonIcons.Kind.Settings)
        setIcon(chkHelp, ButtonIcons.Kind.Help)
        setIcon(btnNmapPath, ButtonIcons.Kind.Folder)
        setIcon(btnNetworks, ButtonIcons.Kind.Network)
        btnScan.Font = New Font(btnScan.Font, FontStyle.Bold)
        ' CheckBoxen im Button-Stil berücksichtigen das Bild bei AutoSize nicht -> Breite selbst setzen
        For Each cb In New CheckBox() {chkAdvanced, chkHelp}
            cb.AutoSize = False
            cb.Width = TextRenderer.MeasureText(cb.Text, cb.Font).Width + sz + 24
            cb.Height = btnScan.PreferredSize.Height
        Next
    End Sub

    Private Shared Function MkLabel(t As String) As Label
        Return New Label With {.Text = t, .AutoSize = True, .Margin = New Padding(3, 7, 3, 0)}
    End Function

    Private Sub LoadHistory()
        cboTarget.BeginUpdate()
        cboTarget.Items.Clear()
        For Each h In settings.History
            cboTarget.Items.Add(h)
        Next
        cboTarget.EndUpdate()
    End Sub

    ' ------------------------------------------------------------ nmap finden

    Private Sub UpdateNmapLabel()
        Dim p = NmapRunner.FindNmap(settings.NmapPath)
        lblNmap.Text = If(p <> "", p, "nicht gefunden")
        lblNmap.ForeColor = If(p <> "", SystemColors.ControlText, Color.Firebrick)
    End Sub

    Private Sub OnChooseNmap(sender As Object, e As EventArgs)
        Using dlg As New OpenFileDialog With {.Title = "nmap.exe auswählen", .Filter = "nmap.exe|nmap.exe|Programme|*.exe"}
            If dlg.ShowDialog(Me) = DialogResult.OK Then settings.NmapPath = dlg.FileName
        End Using
        UpdateNmapLabel()
    End Sub

    ''' <summary>nmap suchen; wenn nicht gefunden: auswählen lassen oder Download-Seite öffnen.</summary>
    Private Function EnsureNmap() As String
        Dim p = NmapRunner.FindNmap(settings.NmapPath)
        If p <> "" Then Return p
        Dim r = MessageBox.Show(Me,
            "nmap wurde nicht gefunden." & vbCrLf & vbCrLf &
            "Gesucht wurde: eingestellter Pfad, PATH, C:\Program Files (x86)\Nmap, C:\Program Files\Nmap." & vbCrLf & vbCrLf &
            "Ja = nmap.exe selbst auswählen" & vbCrLf &
            "Nein = Download-Seite nmap.org öffnen (Installer bringt auch Npcap mit)",
            Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question)
        If r = DialogResult.Yes Then
            OnChooseNmap(Me, EventArgs.Empty)
            Return NmapRunner.FindNmap(settings.NmapPath)
        ElseIf r = DialogResult.No Then
            OpenShell("https://nmap.org/download.html#windows")
        End If
        Return ""
    End Function

    ' ------------------------------------------------------------ Scan

    Private totalTargets As Integer
    Private statCompleted As Integer
    Private statUndergoing As Integer
    Private phasePercent As Double
    Private overall As Double

    Private Async Sub OnScan(sender As Object, e As EventArgs)
        If cts IsNot Nothing Then Return ' läuft bereits

        Dim nmap = EnsureNmap()
        If nmap = "" Then Return

        Dim target = NmapRunner.NormalizeTarget(cboTarget.Text)
        Dim ports = txtPorts.Text.Replace(" ", "")
        If Not NmapRunner.TargetValid(target) Then
            MessageBox.Show(Me, "Bitte einen gültigen Bereich angeben, z. B. 10.1.1.0/24", Text)
            Return
        End If
        If Not NmapRunner.PortsValid(ports) Then
            MessageBox.Show(Me, "Ports bitte als Liste angeben, z. B. 22,80,443,8000-8100", Text)
            Return
        End If

        ' Verlauf (neueste zuerst)
        settings.AddHistory(cboTarget.Text.Trim())
        Dim typed = cboTarget.Text
        LoadHistory()
        cboTarget.Text = typed

        Dim xmlPath = Path.Combine(Path.GetTempPath(), $"netscan_{DateTime.Now:yyyyMMdd_HHmmss}.xml")
        Dim args = NmapRunner.BuildArguments(target, ports, txtExtra.Text.Trim(), xmlPath, chkNetBios.Checked)
        txtCmd.Text = $"""{nmap}"" {args}"

        ' Stand des letzten Scans für den Vergleich merken (ohne die als "nicht erreichbar" markierten)
        Dim previous As Dictionary(Of String, HostInfo) = Nothing
        If chkCompare.Checked AndAlso list.Hosts.Count > 0 Then
            previous = New Dictionary(Of String, HostInfo)
            For Each ph In list.Hosts
                If ph.Change <> ChangeState.Gone Then previous(ph.Ip) = ph.Clone()
            Next
        End If
        comparePorts = (ports = lastPortsSpec)
        lastPortsSpec = ports
        prevSnapshot = Nothing

        list.ClearHosts()
        live.Clear()
        lastHosts.Clear()
        lastXml = ""
        lastTarget = target
        lastCmd = "nmap " & args
        lastScanTime = DateTime.Now
        resolveNames = chkDns.Checked
        scanId += 1
        pendingNames = 0
        namesFound = 0
        scanSummary = ""
        scanHint = ""
        statCompleted = 0
        statUndergoing = 0
        phasePercent = 0
        overall = 0
        Dim parser As New NmapLiveParser()
        cts = New CancellationTokenSource()
        SetBusy(True)
        Dim sw = Stopwatch.StartNew()

        Try
            lblStatus.Text = "Zieladressen werden ermittelt …"
            progBar.Style = ProgressBarStyle.Marquee
            Dim targets = Await NmapRunner.ListTargetsAsync(nmap, target)
            totalTargets = targets.Count
            If previous IsNot Nothing AndAlso targets.Count > 0 Then
                prevSnapshot = previous.Where(Function(kv) targets.Contains(kv.Key)).ToDictionary(Function(kv) kv.Key, Function(kv) kv.Value)
                If prevSnapshot.Count = 0 Then prevSnapshot = Nothing
            End If
            If prevSnapshot IsNot Nothing Then
                ' alte Hosts grau anzeigen, bis sie wieder gefunden werden
                For Each ph In prevSnapshot.Values
                    Dim d = ph.Clone()
                    d.Change = ChangeState.Pending
                    d.ChangeText = "wird geprüft …"
                    list.RefreshHost(d)
                Next
            End If
            If totalTargets > 0 Then
                progBar.Style = ProgressBarStyle.Continuous
                progBar.Value = 0
            End If
            UpdateStatus()

            Dim prog As New Progress(Of String)(Sub(line) OnNmapLine(parser, line))
            Dim res = Await NmapRunner.RunAsync(nmap, args, prog, cts.Token)
            sw.Stop()
            Await Task.Delay(150) ' letzte Live-Meldungen abarbeiten lassen

            If res.Cancelled Then
                FinishCompare(cancelled:=True)
                lastHosts = list.Hosts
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
            FinishCompare(cancelled:=False)
            lastXml = xmlPath
            lastHosts = list.Hosts
            scanSummary = $"Scan fertig: {live.Count} Hosts aktiv – Dauer {sw.Elapsed.TotalSeconds:0} s – {DateTime.Now:HH:mm:ss}"
            If prevSnapshot IsNot Nothing Then
                Dim nNew = live.Values.Where(Function(x) x.Change = ChangeState.New).Count()
                Dim nChanged = live.Values.Where(Function(x) x.Change = ChangeState.Changed).Count()
                Dim nGone = prevSnapshot.Keys.Where(Function(ip) Not live.ContainsKey(ip)).Count()
                scanSummary &= $"  –  Vergleich: {nNew} neu, {nGone} nicht mehr erreichbar, {nChanged} geändert"
            End If
            Dim hint = NmapRunner.RelevantStdErr(res.StdErr)
            If hint <> "" Then scanHint = "   (nmap-Hinweis: " & hint & ")"
            lastPortsSpec = ports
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
        btnReport.Enabled = Not busy AndAlso lastHosts.Count > 0
        btnFile.Enabled = Not busy
        progBar.Visible = busy
    End Sub

    ' ------------------------------------------------------------ Vergleich mit letztem Scan

    Private prevSnapshot As Dictionary(Of String, HostInfo)
    Private comparePorts As Boolean
    Private lastPortsSpec As String = Nothing

    ' Nach dem Scan: wiedergefundene Hosts vergleichen, fehlende als "nicht mehr erreichbar" markieren
    Private Sub FinishCompare(cancelled As Boolean)
        If prevSnapshot Is Nothing Then Return
        For Each kv In prevSnapshot
            Dim cur As HostInfo = Nothing
            If live.TryGetValue(kv.Key, cur) Then
                If cancelled OrElse cur.Change = ChangeState.New Then Continue For
                Dim d = cur.DiffTo(kv.Value, comparePorts)
                cur.Change = If(d <> "", ChangeState.Changed, ChangeState.None)
                cur.ChangeText = d
                list.RefreshHost(cur)
            Else
                Dim gone = kv.Value.Clone()
                gone.Change = If(cancelled, ChangeState.Pending, ChangeState.Gone)
                gone.ChangeText = If(cancelled, "nicht geprüft (Scan abgebrochen)", "nicht mehr erreichbar")
                list.RefreshHost(gone)
            End If
        Next
    End Sub

    ' ------------------------------------------------------------ Live-Daten

    Private ReadOnly live As New Dictionary(Of String, HostInfo)
    Private resolveNames As Boolean
    Private scanId As Integer
    Private ReadOnly dnsLimit As New SemaphoreSlim(16)
    Private pendingNames As Integer
    Private namesFound As Integer
    Private scanSummary As String = ""
    Private scanHint As String = ""

    Private Sub OnNmapLine(parser As NmapLiveParser, line As String)
        Dim u = parser.Parse(line)
        If u Is Nothing Then Return
        If u.Completed >= 0 Then
            statCompleted = u.Completed
            statUndergoing = u.Undergoing
            phasePercent = 0
            UpdateProgress()
            Return
        End If
        If u.Percent <> "" Then
            Double.TryParse(u.Percent, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, phasePercent)
            UpdateProgress()
            Return
        End If
        Dim h As New HostInfo With {.Ip = u.Ip, .Hostname = u.Hostname, .Mac = u.Mac, .Vendor = u.Vendor}
        If u.Port IsNot Nothing Then h.Ports.Add(u.Port)
        MergeHost(h)
        UpdateStatus()
    End Sub

    ''' <summary>Gesamtfortschritt: fertige Hosts + Anteil der laufenden Phase, bezogen auf alle Zieladressen.</summary>
    Private Sub UpdateProgress()
        If totalTargets > 0 Then
            Dim v = (statCompleted + statUndergoing * phasePercent / 100.0) / totalTargets
            overall = Math.Max(overall, Math.Min(1.0, v)) ' nie rückwärts
            progBar.Value = CInt(overall * progBar.Maximum)
        Else
            overall = phasePercent / 100.0
        End If
        UpdateStatus()
    End Sub

    ''' <summary>Statuszeile: Scan-Fortschritt bzw. Ergebnis, dazu Stand der Namensauflösung.</summary>
    Private Sub UpdateStatus()
        Dim t As String
        If cts IsNot Nothing Then
            t = "Scan läuft … " & If(overall > 0, (overall * 100).ToString("0") & " %  –  ", "") & live.Count & " Hosts gefunden"
            If totalTargets > 0 Then t &= $" ({totalTargets} Adressen)"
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
        ' Laufanzeige für die Namensauflösung
        Dim namesRunning = resolveNames AndAlso pendingNames > 0
        If namesBar.Visible <> namesRunning Then
            namesBar.Visible = namesRunning
            lblNames.Visible = namesRunning
        End If
    End Sub

    ''' <summary>Host anlegen oder ergänzen und in der Liste aktualisieren.</summary>
    Private Sub MergeHost(src As HostInfo)
        Dim h As HostInfo = Nothing
        If Not live.TryGetValue(src.Ip, h) Then
            h = New HostInfo With {.Ip = src.Ip}
            If prevSnapshot IsNot Nothing Then
                Dim prev As HostInfo = Nothing
                If prevSnapshot.TryGetValue(src.Ip, prev) Then
                    h.Hostname = prev.Hostname   ' bekannten Namen gleich anzeigen
                Else
                    h.Change = ChangeState.New
                    h.ChangeText = "neu"
                End If
            End If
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
            Else
                If p.Service <> "" Then
                    existing.Service = p.Service
                    existing.Tunnel = p.Tunnel
                End If
                If p.Product <> "" Then existing.Product = p.Product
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
        If e.Control AndAlso e.KeyCode = Keys.D Then
            StartDetailScan(r.Host, DetailProfile.All(0))
            e.Handled = True
            Return
        End If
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
        ' Detail-Scan dieses Hosts
        Dim detail As New ToolStripMenuItem("Genauer scannen") With {.Image = ButtonIcons.Create(ButtonIcons.Kind.Play, 16)}
        For Each prof In DetailProfile.All
            Dim pr = prof
            Dim di As New ToolStripMenuItem(prof.Name & If(prof.NeedsAdmin AndAlso Not DetailProfile.IsElevated, "  (Admin)", "")) With {
                .ToolTipText = prof.Hint}
            If prof Is DetailProfile.All(0) Then di.ShortcutKeyDisplayString = "Strg+D"
            AddHandler di.Click, Sub() StartDetailScan(h, pr)
            detail.DropDownItems.Add(di)
        Next
        ctxMenu.Items.Add(detail)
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
        sb.AppendLine("IP" & vbTab & "Typ" & vbTab & "Name" & vbTab & "MAC" & vbTab & "Hersteller" & vbTab & "Offene Ports" & vbTab & "Änderung")
        Dim shown = list.VisibleHosts
        For Each h In shown
            sb.AppendLine(String.Join(vbTab, h.Ip, DeviceTypes.DisplayName(DeviceTypes.Classify(h)), h.Name, h.Mac, h.Vendor,
                                      String.Join(", ", h.Ports.Select(Function(p) $"{p.Port} {p.Service}".Trim())), h.ChangeText))
        Next
        Clipboard.SetText(sb.ToString())
        lblStatus.Text = $"{shown.Count} Zeilen in die Zwischenablage kopiert (für Excel/Doku)."
    End Sub

    Private Sub OnReport(sender As Object, e As EventArgs)
        If lastHosts.Count = 0 Then Return
        Dim title = AskText("Überschrift für den Bericht (z. B. Kunde / Anlage):", "Bericht", settings.ReportTitle)
        If title Is Nothing Then Return
        settings.ReportTitle = title.Trim()
        Try
            Dim html = ReportBuilder.Build(settings.ReportTitle, lastTarget, lastCmd, lastScanTime, list.VisibleHosts, list.FilterText)
            Dim file = Path.Combine(Path.GetTempPath(), $"NetScan_Bericht_{lastScanTime:yyyyMMdd_HHmm}.html")
            IO.File.WriteAllText(file, html, New UTF8Encoding(True))
            OpenShell(file)
            lblStatus.Text = "Bericht im Browser geöffnet: " & file
        Catch ex As Exception
            MessageBox.Show(Me, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
        End Try
    End Sub

    ' ------------------------------------------------------------ Datei: Scan speichern / öffnen / vergleichen

    Private Sub OnFileClick(sender As Object, e As EventArgs)
        fileMenu.Items.Clear()
        Dim hasData = list.Hosts.Count > 0
        Dim add = Sub(text As String, keys As String, enabled As Boolean, action As Action)
                      Dim it As New ToolStripMenuItem(text) With {.ShortcutKeyDisplayString = keys, .Enabled = enabled}
                      AddHandler it.Click, Sub() action()
                      fileMenu.Items.Add(it)
                  End Sub
        add("Scan speichern …", "Strg+S", hasData, Sub() SaveScan())
        add("Scan öffnen …", "Strg+O", True, Sub() OpenScan(compare:=False))
        add("Mit gespeichertem Scan vergleichen …", "", hasData, Sub() OpenScan(compare:=True))
        fileMenu.Items.Add(New ToolStripSeparator())
        add("nmap-XML speichern …", "", lastXml <> "" AndAlso File.Exists(lastXml), Sub() OnSaveXml(Me, EventArgs.Empty))
        fileMenu.Items.Add(New ToolStripSeparator())
        add("Verlauf der Bereiche bearbeiten …", "", True, Sub() EditHistory())
        fileMenu.Show(btnFile, New Point(0, btnFile.Height))
    End Sub

    Private Sub SaveScan()
        Dim hosts = list.Hosts.Where(Function(h) h.Change <> ChangeState.Gone).ToList()
        If hosts.Count = 0 Then Return
        Dim safeTarget = String.Join("_", NmapRunner.NormalizeTarget(lastTarget).Split(" "c).Take(2)).Replace("/", "-").Replace(":", "-")
        Using dlg As New SaveFileDialog With {.Filter = ScanFile.FileFilter, .DefaultExt = "netscan",
                                              .FileName = $"NetScan_{safeTarget}_{lastScanTime:yyyyMMdd_HHmm}.netscan"}
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            Try
                Dim f As New ScanFile With {.Target = lastTarget, .Ports = If(lastPortsSpec, txtPorts.Text.Replace(" ", "")),
                                            .Command = lastCmd, .ScanTime = lastScanTime, .Hosts = hosts}
                f.Save(dlg.FileName)
                lblStatus.Text = $"Scan gespeichert: {Path.GetFileName(dlg.FileName)} ({hosts.Count} Hosts)"
            Catch ex As Exception
                MessageBox.Show(Me, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    ''' <summary>
    ''' Gespeicherten Scan laden. compare=False: anzeigen wie nach einem Scan (der nächste Scan mit "Vergleichen" vergleicht dagegen).
    ''' compare=True: aktuelle Liste = älterer Stand, Datei = neuerer Stand; Unterschiede markieren.
    ''' </summary>
    Private Sub OpenScan(compare As Boolean)
        If cts IsNot Nothing Then Return
        Dim f As ScanFile
        Dim fileName As String
        Using dlg As New OpenFileDialog With {.Filter = ScanFile.FileFilter,
                                              .Title = If(compare, "Gespeicherten Scan zum Vergleich öffnen", "Scan öffnen")}
            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
            fileName = dlg.FileName
            Try
                f = ScanFile.Load(fileName)
            Catch ex As Exception
                MessageBox.Show(Me, "Datei konnte nicht gelesen werden: " & ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
                Return
            End Try
        End Using

        ' Vergleichsbasis = aktuell angezeigter Stand
        prevSnapshot = Nothing
        If compare Then
            prevSnapshot = New Dictionary(Of String, HostInfo)
            For Each ph In list.Hosts
                If ph.Change <> ChangeState.Gone Then prevSnapshot(ph.Ip) = ph.Clone()
            Next
            comparePorts = (f.Ports = If(lastPortsSpec, f.Ports))
        End If
        Dim oldTime = lastScanTime

        list.ClearHosts()
        live.Clear()
        resolveNames = False
        scanId += 1
        pendingNames = 0
        namesFound = 0
        scanHint = ""
        For Each h In f.Hosts
            MergeHost(h)
        Next
        If compare Then FinishCompare(cancelled:=False)

        lastHosts = list.Hosts
        lastTarget = f.Target
        lastCmd = f.Command
        lastScanTime = f.ScanTime
        lastPortsSpec = f.Ports
        lastXml = ""
        If f.Target <> "" Then cboTarget.Text = f.Target
        If f.Ports <> "" Then txtPorts.Text = f.Ports

        scanSummary = $"Geöffnet: {Path.GetFileName(fileName)} – Scan vom {f.ScanTime:dd.MM.yyyy HH:mm} – {f.Hosts.Count} Hosts"
        If compare AndAlso prevSnapshot IsNot Nothing Then
            Dim nNew = live.Values.Where(Function(x) x.Change = ChangeState.New).Count()
            Dim nChanged = live.Values.Where(Function(x) x.Change = ChangeState.Changed).Count()
            Dim nGone = prevSnapshot.Keys.Where(Function(ip) Not live.ContainsKey(ip)).Count()
            scanSummary &= $"  –  Vergleich mit Stand vom {oldTime:dd.MM.yyyy HH:mm}: {nNew} neu, {nGone} nicht mehr vorhanden, {nChanged} geändert"
            If Not comparePorts Then scanSummary &= " (Ports nicht verglichen: andere Portliste)"
        End If
        SetBusy(False)
        UpdateStatus()
    End Sub

    Private Sub EditHistory()
        Using f As New HistoryForm(settings.History)
            If f.ShowDialog(Me) <> DialogResult.OK Then Return
            settings.History = f.Entries.Take(AppSettings.MaxHistory * 3).ToList()
            settings.Save()
            Dim typed = cboTarget.Text
            LoadHistory()
            cboTarget.Text = typed
        End Using
    End Sub

    Private Sub OnSaveXml(sender As Object, e As EventArgs)
        If lastXml = "" OrElse Not File.Exists(lastXml) Then Return
        Using dlg As New SaveFileDialog With {.Filter = "nmap-XML|*.xml", .FileName = Path.GetFileName(lastXml)}
            If dlg.ShowDialog(Me) = DialogResult.OK Then File.Copy(lastXml, dlg.FileName, True)
        End Using
    End Sub

    Private Sub MainForm_FormClosing(sender As Object, e As FormClosingEventArgs)
        cts?.Cancel()
        settings.Target = cboTarget.Text.Trim()
        settings.Ports = txtPorts.Text.Trim()
        settings.Extra = txtExtra.Text.Trim()
        settings.ResolveDns = chkDns.Checked
        settings.NetBios = chkNetBios.Checked
        settings.CompareWithLast = chkCompare.Checked
        settings.ShowAdvanced = chkAdvanced.Checked
        settings.ColumnWidths = list.ColumnWidths
        settings.Save()
    End Sub
End Class
