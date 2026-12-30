Imports System.ComponentModel
Imports System.Diagnostics
Imports System.Drawing
Imports System.IO
Imports System.Security.Principal
Imports System.Text
Imports System.Threading
Imports System.Windows.Forms

''' <summary>Ein Profil für den Detail-Scan eines einzelnen Geräts.</summary>
Public Class DetailProfile
    Public Property Name As String = ""
    Public Property Args As String = ""
    Public Property Hint As String = ""
    Public Property NeedsAdmin As Boolean

    Public Shared ReadOnly All As DetailProfile() = {
        New DetailProfile With {.Name = "Top 1000 Ports + Dienstversionen",
            .Args = "-Pn -sV --version-light --top-ports 1000 -T4",
            .Hint = "Die 1000 häufigsten TCP-Ports, mit Erkennung von Dienst und Version (ca. 1 Minute)"},
        New DetailProfile With {.Name = "Alle 65535 TCP-Ports",
            .Args = "-Pn -p- -T4 --min-rate 500 -sV --version-light",
            .Hint = "Alle TCP-Ports, danach Dienstversionen der offenen (mehrere Minuten)"},
        New DetailProfile With {.Name = "Dienste + Skripte (Webseitentitel, Zertifikate, SMB …)",
            .Args = "-Pn -sV -sC --top-ports 1000 -T4",
            .Hint = "Wie Top 1000, dazu nmap-Standardskripte: HTTP-Titel, TLS-Zertifikat, SMB/NetBIOS-Infos, SSH-Schlüssel u. a."},
        New DetailProfile With {.Name = "Betriebssystem erkennen",
            .Args = "-Pn -O --osscan-guess -sV --version-light --top-ports 200 -T4", .NeedsAdmin = True,
            .Hint = "Schätzt das Betriebssystem anhand der TCP/IP-Eigenschaften (benötigt Administratorrechte)"},
        New DetailProfile With {.Name = "UDP-Dienste (SNMP, KNX, BACnet, mDNS …)",
            .Args = "-Pn -sU -sV --version-light -p U:53,67,69,123,137,161,500,623,1900,3671,5353,47808 -T4", .NeedsAdmin = True,
            .Hint = "Wichtige UDP-Ports: DNS, DHCP, TFTP, NTP, NetBIOS, SNMP, IPMI, SSDP, KNXnet/IP, mDNS, BACnet (benötigt Administratorrechte)"}
    }

    Public Shared ReadOnly Property IsElevated As Boolean
        Get
            Try
                Return New WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)
            Catch
                Return False
            End Try
        End Get
    End Property
End Class

''' <summary>Fenster für den Detail-Scan eines Hosts: zeigt die nmap-Ausgabe live und liefert das Ergebnis zurück.</summary>
Public Class DetailScanForm
    Inherits Form

    Public Event ResultReady(result As HostInfo)

    Private ReadOnly nmapPath As String
    Private ReadOnly host As HostInfo
    Private ReadOnly profile As DetailProfile
    Private ReadOnly txtOut As New TextBox With {.Multiline = True, .ReadOnly = True, .ScrollBars = ScrollBars.Both,
                                                 .WordWrap = False, .Dock = DockStyle.Fill, .BackColor = Color.FromArgb(250, 250, 250),
                                                 .Font = New Font("Consolas", 9.5F)}
    Private ReadOnly lblStatus As New ToolStripStatusLabel With {.Spring = True, .TextAlign = ContentAlignment.MiddleLeft}
    Private ReadOnly bar As New ToolStripProgressBar With {.Style = ProgressBarStyle.Marquee, .MarqueeAnimationSpeed = 30, .Width = 120}
    Private ReadOnly btnStop As New Button With {.Text = "Abbrechen", .AutoSize = True}
    Private ReadOnly btnCopy As New Button With {.Text = "Kopieren", .AutoSize = True}
    Private ReadOnly btnSave As New Button With {.Text = "Speichern …", .AutoSize = True}
    Private ReadOnly btnClose As New Button With {.Text = "Schließen", .AutoSize = True}
    Private proc As Process
    Private cancelled As Boolean
    Private ReadOnly sw As New Stopwatch()
    Private ReadOnly timer As New Windows.Forms.Timer With {.Interval = 1000}

    Public Sub New(nmap As String, h As HostInfo, prof As DetailProfile)
        nmapPath = nmap
        host = h
        profile = prof
        Text = $"Detail-Scan {h.Ip}" & If(h.Name <> "", $" ({h.Name})", "") & " – " & prof.Name
        StartPosition = FormStartPosition.CenterParent
        Size = New Size(900, 620)
        ShowInTaskbar = True
        Try
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath)
        Catch
        End Try

        Dim buttons As New FlowLayoutPanel With {.Dock = DockStyle.Bottom, .AutoSize = True, .FlowDirection = FlowDirection.RightToLeft,
                                                 .Padding = New Padding(6)}
        buttons.Controls.AddRange(New Control() {btnClose, btnSave, btnCopy, btnStop})
        Dim status As New StatusStrip()
        status.Items.Add(lblStatus)
        status.Items.Add(bar)
        Controls.Add(txtOut)
        Controls.Add(buttons)
        Controls.Add(status)

        btnCopy.Enabled = False
        btnSave.Enabled = False
        AddHandler btnStop.Click, Sub() StopScan()
        AddHandler btnClose.Click, Sub() Close()
        AddHandler btnCopy.Click, Sub() If txtOut.Text <> "" Then Clipboard.SetText(txtOut.Text)
        AddHandler btnSave.Click, AddressOf OnSave
        AddHandler timer.Tick, Sub() UpdateStatus("läuft")
        AddHandler Shown, Async Sub() Await RunAsync()
        AddHandler FormClosing, Sub() StopScan()
    End Sub

    Private Sub UpdateStatus(state As String)
        lblStatus.Text = $"{profile.Name}: {state} – {CInt(sw.Elapsed.TotalSeconds)} s"
    End Sub

    Private Sub Append(line As String)
        If IsDisposed Then Return
        txtOut.AppendText(line & vbCrLf)
    End Sub

    Private Async Function RunAsync() As Task
        Dim stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss")
        Dim xmlPath = Path.Combine(Path.GetTempPath(), $"netscan_detail_{stamp}.xml")
        Dim txtPath = Path.Combine(Path.GetTempPath(), $"netscan_detail_{stamp}.txt")
        Dim args = $"-n {profile.Args} --stats-every 10s -oX ""{xmlPath}"" {host.Ip}"
        Dim elevated = profile.NeedsAdmin AndAlso Not DetailProfile.IsElevated

        If elevated Then
            Dim r = MessageBox.Show(Me, "Dieses Profil braucht Administratorrechte." & vbCrLf & vbCrLf &
                                    "nmap jetzt mit Administratorrechten starten? (Windows fragt nach)" & vbCrLf &
                                    "Die Ausgabe erscheint dann erst am Ende.",
                                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question)
            If r <> DialogResult.Yes Then
                Close()
                Return
            End If
            args &= $" -oN ""{txtPath}"""
        End If

        Append("> nmap " & args)
        Append("")
        sw.Start()
        timer.Start()
        UpdateStatus("läuft")
        Dim exitCode = -1
        Try
            If elevated Then
                exitCode = Await RunElevatedAsync(args)
                If File.Exists(txtPath) Then Append(File.ReadAllText(txtPath))
            Else
                exitCode = Await RunRedirectedAsync(args)
            End If
        Catch ex As Win32Exception
            Append("Abgebrochen: " & ex.Message)   ' z. B. Benutzerkontensteuerung abgelehnt
        Catch ex As Exception
            Append("Fehler: " & ex.Message)
        End Try
        sw.Stop()
        timer.Stop()
        If IsDisposed Then Return
        bar.Visible = False
        btnStop.Enabled = False
        btnCopy.Enabled = True
        btnSave.Enabled = True

        If cancelled Then
            UpdateStatus("abgebrochen")
            Return
        End If
        UpdateStatus(If(exitCode = 0, "fertig", $"beendet (Exitcode {exitCode})"))

        ' Ergebnis an die Hauptliste geben
        Try
            If File.Exists(xmlPath) AndAlso New FileInfo(xmlPath).Length > 0 Then
                Dim res = NmapRunner.ParseXml(xmlPath).FirstOrDefault(Function(x) x.Ip = host.Ip)
                If res IsNot Nothing Then
                    Append("")
                    Append($"→ {res.Ports.Count} offene Port(s) in die Liste übernommen.")
                    RaiseEvent ResultReady(res)
                End If
            End If
        Catch
        End Try
    End Function

    Private Async Function RunRedirectedAsync(args As String) As Task(Of Integer)
        Dim psi As New ProcessStartInfo(nmapPath, args) With {
            .UseShellExecute = False, .CreateNoWindow = True,
            .RedirectStandardOutput = True, .RedirectStandardError = True}
        Dim prog As New Progress(Of String)(AddressOf Append)
        Dim exited As New TaskCompletionSource(Of Boolean)()
        proc = New Process With {.StartInfo = psi, .EnableRaisingEvents = True}
        AddHandler proc.OutputDataReceived, Sub(s, e) If e.Data IsNot Nothing Then DirectCast(prog, IProgress(Of String)).Report(e.Data)
        AddHandler proc.ErrorDataReceived, Sub(s, e)
                                               If e.Data IsNot Nothing AndAlso NmapRunner.RelevantStdErr(e.Data) <> "" Then
                                                   DirectCast(prog, IProgress(Of String)).Report("! " & e.Data)
                                               End If
                                           End Sub
        AddHandler proc.Exited, Sub(s, e) exited.TrySetResult(True)
        proc.Start()
        proc.BeginOutputReadLine()
        proc.BeginErrorReadLine()
        If Not proc.HasExited Then Await exited.Task
        proc.WaitForExit()
        Await Task.Delay(100)
        Return proc.ExitCode
    End Function

    Private Async Function RunElevatedAsync(args As String) As Task(Of Integer)
        Dim psi As New ProcessStartInfo(nmapPath, args) With {
            .UseShellExecute = True, .Verb = "runas", .WindowStyle = ProcessWindowStyle.Hidden}
        Dim exited As New TaskCompletionSource(Of Boolean)()
        proc = New Process With {.StartInfo = psi, .EnableRaisingEvents = True}
        AddHandler proc.Exited, Sub(s, e) exited.TrySetResult(True)
        proc.Start()
        Append("(läuft mit Administratorrechten – Ausgabe folgt am Ende)")
        If Not proc.HasExited Then Await exited.Task
        Return proc.ExitCode
    End Function

    Private Sub StopScan()
        Try
            If proc IsNot Nothing AndAlso Not proc.HasExited Then
                cancelled = True
                proc.Kill()
            End If
        Catch
            ' erhöhter Prozess kann ohne Adminrechte nicht beendet werden
        End Try
    End Sub

    Private Sub OnSave(sender As Object, e As EventArgs)
        Using dlg As New SaveFileDialog With {.Filter = "Text|*.txt", .FileName = $"Detailscan_{host.Ip}_{DateTime.Now:yyyyMMdd_HHmm}.txt"}
            If dlg.ShowDialog(Me) = DialogResult.OK Then File.WriteAllText(dlg.FileName, txtOut.Text, New UTF8Encoding(True))
        End Using
    End Sub
End Class
