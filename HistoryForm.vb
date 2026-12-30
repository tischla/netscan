Imports System.Drawing
Imports System.IO
Imports System.Text
Imports System.Windows.Forms

''' <summary>Verlauf der Bereiche bearbeiten: eine Zeile pro Eintrag, Kommentar nach #, Import/Export.</summary>
Public Class HistoryForm
    Inherits Form

    Private ReadOnly txt As New TextBox With {.Multiline = True, .ScrollBars = ScrollBars.Both, .WordWrap = False,
                                              .Dock = DockStyle.Fill, .AcceptsReturn = True, .Font = New Font("Consolas", 10.0F)}

    Public ReadOnly Property Entries As List(Of String)
        Get
            Return txt.Lines.Select(Function(l) l.Trim()).Where(Function(l) l <> "").
                       Distinct(StringComparer.OrdinalIgnoreCase).ToList()
        End Get
    End Property

    Public Sub New(entries As IEnumerable(Of String))
        Text = "Verlauf bearbeiten – NetScan"
        StartPosition = FormStartPosition.CenterParent
        Size = New Size(620, 480)
        MinimizeBox = False
        ShowInTaskbar = False

        Dim hint As New Label With {.Dock = DockStyle.Top, .AutoSize = False, .Height = 58, .Padding = New Padding(8, 6, 8, 0),
            .Text = "Ein Bereich pro Zeile, oberste Zeile = neuester Eintrag. Zeilen löschen oder ändern wie in einem Texteditor." & vbCrLf &
                    "Kommentare nach #, z. B.   172.20.32.0/24   # Kunde Muster, Technikraum" & vbCrLf &
                    "Tipp: In der Auswahlliste entfernt Umschalt+Entf den markierten Eintrag direkt."}
        Dim pnl As New Panel With {.Dock = DockStyle.Fill, .Padding = New Padding(8, 4, 8, 4)}
        pnl.Controls.Add(txt)

        Dim btnOk As New Button With {.Text = "OK", .DialogResult = DialogResult.OK, .AutoSize = True}
        Dim btnCancel As New Button With {.Text = "Abbrechen", .DialogResult = DialogResult.Cancel, .AutoSize = True}
        Dim btnImport As New Button With {.Text = "Importieren …", .AutoSize = True}
        Dim btnExport As New Button With {.Text = "Exportieren …", .AutoSize = True}
        Dim btnClear As New Button With {.Text = "Alle löschen", .AutoSize = True}
        Dim bottom As New FlowLayoutPanel With {.Dock = DockStyle.Bottom, .AutoSize = True, .FlowDirection = FlowDirection.RightToLeft,
                                                .Padding = New Padding(8)}
        bottom.Controls.AddRange(New Control() {btnCancel, btnOk, btnClear, btnExport, btnImport})

        Controls.Add(pnl)
        Controls.Add(bottom)
        Controls.Add(hint)
        AcceptButton = Nothing   ' Enter erzeugt neue Zeile
        CancelButton = btnCancel

        txt.Text = String.Join(vbCrLf, entries)
        AddHandler Shown, Sub()
                              txt.SelectionStart = 0
                              txt.SelectionLength = 0
                          End Sub
        AddHandler btnClear.Click, Sub()
                                       If MessageBox.Show(Me, "Alle Einträge löschen?", Text, MessageBoxButtons.YesNo,
                                                          MessageBoxIcon.Question) = DialogResult.Yes Then txt.Clear()
                                   End Sub
        AddHandler btnExport.Click, Sub()
                                        Using dlg As New SaveFileDialog With {.Filter = "Textdatei|*.txt", .FileName = "NetScan-Verlauf.txt"}
                                            If dlg.ShowDialog(Me) = DialogResult.OK Then
                                                File.WriteAllLines(dlg.FileName, Me.Entries, New UTF8Encoding(True))
                                            End If
                                        End Using
                                    End Sub
        AddHandler btnImport.Click, Sub()
                                        Using dlg As New OpenFileDialog With {.Filter = "Textdatei|*.txt|Alle Dateien|*.*"}
                                            If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
                                            Dim imported = File.ReadAllLines(dlg.FileName).Select(Function(l) l.Trim()).Where(Function(l) l <> "")
                                            Dim r = MessageBox.Show(Me, "Importierte Einträge anhängen?" & vbCrLf & vbCrLf &
                                                                    "Ja = an den bestehenden Verlauf anhängen" & vbCrLf & "Nein = Verlauf ersetzen",
                                                                    Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question)
                                            If r = DialogResult.Cancel Then Return
                                            Dim merged = If(r = DialogResult.Yes, Me.Entries.Concat(imported), imported)
                                            txt.Text = String.Join(vbCrLf, merged.Distinct(StringComparer.OrdinalIgnoreCase))
                                        End Using
                                    End Sub
    End Sub
End Class
