Imports System.Diagnostics
Imports System.Drawing
Imports System.Windows.Forms

''' <summary>Info-Fenster: Version, nmap-Version, Änderungen, Update-Prüfung.</summary>
Public Class AboutForm
    Inherits Form

    Private ReadOnly lblUpdate As New Label With {.AutoSize = True, .Margin = New Padding(0, 6, 0, 0)}
    Private ReadOnly btnCheck As New Button With {.Text = "Nach Updates suchen", .AutoSize = True}
    Private ReadOnly lnkDownload As New LinkLabel With {.AutoSize = True, .Visible = False, .Margin = New Padding(8, 6, 0, 0)}
    Private ReadOnly lblNmap As New Label With {.AutoSize = True, .ForeColor = Color.DimGray, .Text = "nmap: wird ermittelt …"}
    Private latestUrl As String = UpdateChecker.ReleasesUrl

    Public Sub New(nmapPath As String, Optional latest As UpdateChecker.LatestRelease = Nothing)
        Text = "Info – NetScan"
        StartPosition = FormStartPosition.CenterParent
        FormBorderStyle = FormBorderStyle.Sizable
        MinimizeBox = False
        MaximizeBox = False
        ShowInTaskbar = False
        ClientSize = New Size(620, 520)
        Try
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath)
        Catch
        End Try

        Dim pic As New PictureBox With {.Size = New Size(64, 64), .SizeMode = PictureBoxSizeMode.Zoom, .Margin = New Padding(0, 0, 12, 0)}
        Try
            ' scharfes Bild aus dem eingebetteten 256-px-PNG (ExtractAssociatedIcon liefert nur 32 px)
            Using st = Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("NetScan.logo256.png")
                If st IsNot Nothing Then pic.Image = New Bitmap(Image.FromStream(st))
            End Using
        Catch
        End Try

        Dim title As New Label With {.Text = "NetScan " & UpdateChecker.CurrentVersionText, .AutoSize = True,
                                     .Font = New Font(Font.FontFamily, 14.0F, FontStyle.Bold)}
        Dim desc As New Label With {.Text = "nmap-Frontend für Netzwerkscans bei Inbetriebnahmen" & vbCrLf & "© nebukAD",
                                    .AutoSize = True, .Margin = New Padding(3, 4, 3, 4)}
        Dim lnkRepo As New LinkLabel With {.Text = UpdateChecker.RepoUrl, .AutoSize = True}
        AddHandler lnkRepo.LinkClicked, Sub() Open(UpdateChecker.RepoUrl)

        Dim head As New FlowLayoutPanel With {.FlowDirection = FlowDirection.TopDown, .AutoSize = True, .WrapContents = False}
        head.Controls.AddRange(New Control() {title, desc, lnkRepo, lblNmap})
        Dim top As New FlowLayoutPanel With {.Dock = DockStyle.Top, .AutoSize = True, .Padding = New Padding(12, 12, 12, 6)}
        top.Controls.AddRange(New Control() {pic, head})

        Dim upd As New FlowLayoutPanel With {.Dock = DockStyle.Top, .AutoSize = True, .Padding = New Padding(12, 0, 12, 6)}
        upd.Controls.AddRange(New Control() {btnCheck, lblUpdate, lnkDownload})
        AddHandler btnCheck.Click, Async Sub() Await CheckAsync()
        AddHandler lnkDownload.LinkClicked, Sub() Open(latestUrl)

        Dim lblChanges As New Label With {.Text = "Änderungen", .Dock = DockStyle.Top, .Height = 22,
                                          .Padding = New Padding(12, 4, 0, 0), .Font = New Font(Font, FontStyle.Bold)}
        Dim txt As New TextBox With {.Multiline = True, .ReadOnly = True, .ScrollBars = ScrollBars.Vertical,
                                     .Dock = DockStyle.Fill, .BackColor = SystemColors.Window,
                                     .TabStop = False, .Text = FormatChangelog(UpdateChecker.Changelog())}
        Dim txtPanel As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(12, 0, 12, 0)}
        txtPanel.Controls.Add(txt)

        Dim btnClose As New Button With {.Text = "Schließen", .DialogResult = DialogResult.OK, .AutoSize = True}
        Dim bottom As New FlowLayoutPanel With {.Dock = DockStyle.Bottom, .AutoSize = True, .FlowDirection = FlowDirection.RightToLeft,
                                                .Padding = New Padding(12, 8, 12, 10)}
        bottom.Controls.Add(btnClose)
        AcceptButton = btnClose
        CancelButton = btnClose

        Controls.Add(txtPanel)
        Controls.Add(bottom)
        Controls.Add(lblChanges)
        Controls.Add(upd)
        Controls.Add(top)

        If latest IsNot Nothing Then ShowLatest(latest)
        AddHandler Shown, Async Sub()
                              btnClose.Select()
                              txt.SelectionLength = 0
                              Await LoadNmapVersionAsync(nmapPath)
                          End Sub
    End Sub

    ' Markdown etwas lesbarer machen: "## 1.1.0" -> "Version 1.1.0", "- " -> "• "
    Private Shared Function FormatChangelog(md As String) As String
        Dim lines As New List(Of String)
        For Each raw In md.Replace(vbCrLf, vbLf).Split(ChrW(10))
            Dim l = raw.TrimEnd()
            If l.StartsWith("# ") Then Continue For
            If l.StartsWith("## ") Then
                If lines.Count > 0 AndAlso lines(lines.Count - 1) <> "" Then lines.Add("")
                lines.Add("Version " & l.Substring(3).Trim())
            ElseIf l.StartsWith("- ") Then
                lines.Add("   •  " & l.Substring(2))
            Else
                lines.Add(l)
            End If
        Next
        Return String.Join(vbCrLf, lines).Trim()
    End Function

    Private Async Function LoadNmapVersionAsync(nmapPath As String) As Task
        If String.IsNullOrEmpty(nmapPath) Then
            lblNmap.Text = "nmap: nicht gefunden"
            Return
        End If
        Try
            Dim psi As New ProcessStartInfo(nmapPath, "--version") With {.UseShellExecute = False, .CreateNoWindow = True,
                                                                          .RedirectStandardOutput = True}
            Using p = Process.Start(psi)
                Dim first = Await p.StandardOutput.ReadLineAsync()
                lblNmap.Text = If(first, "nmap").Trim() & "  (" & nmapPath & ")"
            End Using
        Catch ex As Exception
            lblNmap.Text = "nmap: " & ex.Message
        End Try
    End Function

    Private Async Function CheckAsync() As Task
        btnCheck.Enabled = False
        lblUpdate.ForeColor = SystemColors.ControlText
        lblUpdate.Text = "Prüfe …"
        lnkDownload.Visible = False
        Dim latest = Await UpdateChecker.GetLatestAsync()
        btnCheck.Enabled = True
        If latest Is Nothing Then
            lblUpdate.Text = "GitHub nicht erreichbar."
            lnkDownload.Text = "Releases öffnen"
            latestUrl = UpdateChecker.ReleasesUrl
            lnkDownload.Visible = True
            Return
        End If
        ShowLatest(latest)
    End Function

    Private Sub ShowLatest(latest As UpdateChecker.LatestRelease)
        latestUrl = If(latest.Url <> "", latest.Url, UpdateChecker.ReleasesUrl)
        If UpdateChecker.IsNewer(latest) Then
            lblUpdate.ForeColor = Color.FromArgb(194, 65, 12)
            lblUpdate.Text = $"Neue Version verfügbar: {latest.Tag}"
            lnkDownload.Text = "Herunterladen"
        Else
            lblUpdate.ForeColor = Color.FromArgb(21, 128, 61)
            lblUpdate.Text = $"Aktuell (neueste Version: {latest.Tag})"
            lnkDownload.Text = "Release-Seite"
        End If
        lnkDownload.Visible = True
    End Sub

    Private Sub Open(url As String)
        Try
            Process.Start(New ProcessStartInfo(url) With {.UseShellExecute = True})
        Catch
        End Try
    End Sub
End Class
