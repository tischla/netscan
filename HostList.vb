Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' ListView in Detailansicht mit verschiebbaren Spalten. Jeder Host ist eine Zeile;
''' seine offenen Ports lassen sich darunter auf- und zuklappen (wie ein Baum).
''' </summary>
Public Class HostList
    Inherits ListView

    ''' <summary>Was in einer Zeile steht: Host-Zeile (Port = Nothing) oder Port-Zeile.</summary>
    Public Class Row
        Public Host As HostInfo
        Public Port As PortInfo
    End Class

    Private Class Entry
        Public Host As HostInfo
        Public Item As ListViewItem
        Public Expanded As Boolean
        Public ReadOnly PortItems As New List(Of ListViewItem)
    End Class

    Private ReadOnly entries As New Dictionary(Of String, Entry)
    Private ReadOnly ordered As New List(Of Entry)

    Private Const GlyphOpen As String = "–  "
    Private Const GlyphClosed As String = "+  "
    Private Const GlyphNone As String = "    "
    Private Shared ReadOnly PortBack As Color = Color.FromArgb(246, 248, 252)

    ''' <summary>Doppelklick oder Enter auf eine Port-Zeile.</summary>
    Public Event PortActivated(host As HostInfo, port As PortInfo)

    Public Sub New()
        View = View.Details
        FullRowSelect = True
        HideSelection = False
        MultiSelect = False
        GridLines = True
        DoubleBuffered = True
        Columns.Add("Adresse / Port", 150)
        Columns.Add("Name / Dienst", 200)
        Columns.Add("MAC", 135)
        Columns.Add("Hersteller", 230)
        Columns.Add("Offene Ports / Link", 320)
        Columns.Add("Typ", 140)
        Dim dpi As Single = 96
        Using g = CreateGraphics()
            dpi = g.DpiX
        End Using
        SmallImageList = DeviceTypes.CreateImageList(Math.Max(16, CInt(16 * dpi / 96)))
    End Sub

    ' Breite des Bereichs am Zeilenanfang, in dem ein Klick auf-/zuklappt (Icon + "+")
    Private ReadOnly Property ToggleZone As Integer
        Get
            Return If(SmallImageList IsNot Nothing, SmallImageList.ImageSize.Width, 0) + 24
        End Get
    End Property

    ' ------------------------------------------------------------ Daten

    ' Alle Hosts in Anzeigereihenfolge
    Public ReadOnly Property Hosts As List(Of HostInfo)
        Get
            Return ordered.Select(Function(x) x.Host).ToList()
        End Get
    End Property

    Public Sub ClearHosts()
        Items.Clear()
        entries.Clear()
        ordered.Clear()
    End Sub

    ''' <summary>Host-Zeile anlegen bzw. aktualisieren (inkl. Port-Zeilen, wenn aufgeklappt).</summary>
    Public Sub RefreshHost(h As HostInfo)
        Dim e As Entry = Nothing
        If Not entries.TryGetValue(h.Ip, e) Then
            e = New Entry With {.Host = h, .Item = New ListViewItem({"", "", "", "", "", ""}) With {.Tag = New Row With {.Host = h}}}
            Dim pos = 0
            Dim key = h.SortKey
            While pos < ordered.Count AndAlso ordered(pos).Host.SortKey < key
                pos += 1
            End While
            Dim insertAt = If(pos < ordered.Count, Items.IndexOf(ordered(pos).Item), Items.Count)
            ordered.Insert(pos, e)
            entries(h.Ip) = e
            Items.Insert(insertAt, e.Item)
        End If

        Dim glyph = If(h.Ports.Count = 0, GlyphNone, If(e.Expanded, GlyphOpen, GlyphClosed))
        Dim kind = DeviceTypes.Classify(h)
        SetTexts(e.Item, glyph & h.Ip, h.Name, h.Mac, h.Vendor, h.PortList, DeviceTypes.DisplayName(kind))
        If e.Item.ImageKey <> kind.ToString() Then e.Item.ImageKey = kind.ToString()
        e.Item.ForeColor = If(h.Ports.Count = 0, Color.Gray, ForeColor)

        If e.Expanded AndAlso e.PortItems.Count <> h.Ports.Count Then
            Collapse(e)
            Expand(e)
        ElseIf e.Expanded Then
            For i = 0 To h.Ports.Count - 1
                FillPortItem(e.PortItems(i), h, h.Ports(i))
            Next
        End If
    End Sub

    Private Shared Sub SetTexts(item As ListViewItem, ParamArray texts As String())
        For i = 0 To texts.Length - 1
            Dim t = If(texts(i), "")
            If item.SubItems(i).Text <> t Then item.SubItems(i).Text = t
        Next
    End Sub

    Private Sub FillPortItem(item As ListViewItem, h As HostInfo, p As PortInfo)
        Dim link As String
        Select Case p.Action
            Case PortAction.Http, PortAction.Https : link = p.Url(h.Ip)
            Case PortAction.Rdp : link = "RDP-Verbindung"
            Case PortAction.Ssh : link = "SSH-Verbindung"
            Case PortAction.Telnet : link = "Telnet"
            Case Else : link = ""
        End Select
        SetTexts(item, "        " & p.Port & "/" & p.Protocol, p.Service, "", "", link, "")
        item.ForeColor = If(p.Action <> PortAction.None, Color.MediumBlue, ForeColor)
        item.BackColor = PortBack
        item.Tag = New Row With {.Host = h, .Port = p}
    End Sub

    ' ------------------------------------------------------------ Auf-/Zuklappen

    Private Sub Expand(e As Entry)
        If e.Host.Ports.Count = 0 Then Return
        Dim idx = Items.IndexOf(e.Item) + 1
        For Each p In e.Host.Ports
            Dim it As New ListViewItem({"", "", "", "", "", ""})
            FillPortItem(it, e.Host, p)
            Items.Insert(idx, it)
            e.PortItems.Add(it)
            idx += 1
        Next
        e.Expanded = True
        e.Item.SubItems(0).Text = GlyphOpen & e.Host.Ip
    End Sub

    Private Sub Collapse(e As Entry)
        For Each it In e.PortItems
            Items.Remove(it)
        Next
        e.PortItems.Clear()
        e.Expanded = False
        e.Item.SubItems(0).Text = If(e.Host.Ports.Count = 0, GlyphNone, GlyphClosed) & e.Host.Ip
    End Sub

    Private Sub Toggle(h As HostInfo)
        Dim e As Entry = Nothing
        If Not entries.TryGetValue(h.Ip, e) Then Return
        BeginUpdate()
        If e.Expanded Then Collapse(e) Else Expand(e)
        EndUpdate()
    End Sub

    Public Sub ExpandAll(expandIt As Boolean)
        BeginUpdate()
        For Each e In ordered
            If expandIt AndAlso Not e.Expanded Then Expand(e)
            If Not expandIt AndAlso e.Expanded Then Collapse(e)
        Next
        EndUpdate()
    End Sub

    ' ------------------------------------------------------------ Bedienung

    Public ReadOnly Property SelectedRow As Row
        Get
            If SelectedItems.Count = 0 Then Return Nothing
            Return TryCast(SelectedItems(0).Tag, Row)
        End Get
    End Property

    Public Function RowAt(pt As Point) As Row
        Dim it = GetItemAt(pt.X, pt.Y)
        Return If(it Is Nothing, Nothing, TryCast(it.Tag, Row))
    End Function

    Protected Overrides Sub OnMouseClick(e As MouseEventArgs)
        MyBase.OnMouseClick(e)
        If e.Button <> MouseButtons.Left Then Return
        Dim r = RowAt(e.Location)
        ' Klick auf das +/– am Zeilenanfang klappt auf/zu
        If r IsNot Nothing AndAlso r.Port Is Nothing AndAlso e.X < ToggleZone Then Toggle(r.Host)
    End Sub

    Protected Overrides Sub OnMouseDoubleClick(e As MouseEventArgs)
        MyBase.OnMouseDoubleClick(e)
        Dim r = RowAt(e.Location)
        If r Is Nothing Then Return
        If r.Port Is Nothing Then
            If e.X >= ToggleZone Then Toggle(r.Host)
        Else
            RaiseEvent PortActivated(r.Host, r.Port)
        End If
    End Sub

    Protected Overrides Sub OnKeyDown(e As KeyEventArgs)
        Dim r = SelectedRow
        If r IsNot Nothing Then
            Dim en As Entry = Nothing
            entries.TryGetValue(r.Host.Ip, en)
            Select Case e.KeyCode
                Case Keys.Enter
                    If r.Port IsNot Nothing Then
                        RaiseEvent PortActivated(r.Host, r.Port)
                    Else
                        Toggle(r.Host)
                    End If
                    e.Handled = True
                Case Keys.Right, Keys.Add
                    If r.Port Is Nothing AndAlso en IsNot Nothing AndAlso Not en.Expanded Then
                        Toggle(r.Host)
                        e.Handled = True
                    End If
                Case Keys.Left, Keys.Subtract
                    If en IsNot Nothing Then
                        If r.Port IsNot Nothing Then
                            en.Item.Selected = True
                            en.Item.Focused = True
                            e.Handled = True
                        ElseIf en.Expanded Then
                            Toggle(r.Host)
                            e.Handled = True
                        End If
                    End If
            End Select
        End If
        If Not e.Handled Then MyBase.OnKeyDown(e)
    End Sub

    ' ------------------------------------------------------------ Spaltenbreiten

    Public Property ColumnWidths As String
        Get
            Return String.Join(",", Columns.Cast(Of ColumnHeader)().Select(Function(c) c.Width.ToString()))
        End Get
        Set(value As String)
            If String.IsNullOrEmpty(value) Then Return
            Dim parts = value.Split(","c)
            For i = 0 To Math.Min(parts.Length, Columns.Count) - 1
                Dim w As Integer
                If Integer.TryParse(parts(i), w) AndAlso w >= 20 AndAlso w <= 2000 Then Columns(i).Width = w
            Next
        End Set
    End Property
End Class
