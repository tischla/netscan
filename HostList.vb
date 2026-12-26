Imports System.Drawing
Imports System.Windows.Forms

''' <summary>
''' ListView in Detailansicht mit verschiebbaren Spalten. Jeder Host ist eine Zeile;
''' seine offenen Ports lassen sich darunter auf- und zuklappen (wie ein Baum).
''' Sortierbar per Klick auf den Spaltenkopf, filterbar über FilterText.
''' Die erste Spalte wird selbst gezeichnet: [+] [Icon] IP.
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
        Public Kind As DeviceKind
        Public Expanded As Boolean
    End Class

    Public Enum Col
        Address = 0
        Name = 1
        Mac = 2
        Vendor = 3
        Ports = 4
        Kind = 5
        Change = 6
    End Enum

    Private Shared ReadOnly ColumnTitles As String() = {"Adresse / Port", "Name / Dienst", "MAC", "Hersteller", "Offene Ports / Link", "Typ", "Änderung"}
    Private Shared ReadOnly DefaultWidths As Integer() = {170, 200, 135, 230, 280, 130, 200}
    Private Shared ReadOnly PortBack As Color = Color.FromArgb(246, 248, 252)

    Private ReadOnly entries As New Dictionary(Of String, Entry)
    Private ordered As New List(Of Entry)          ' alle Hosts, sortiert
    Private sortCol As Col = Col.Address
    Private sortAsc As Boolean = True
    Private filterTerms As String() = {}
    Private hoverItem As ListViewItem

    ''' <summary>Doppelklick oder Enter auf eine Port-Zeile.</summary>
    Public Event PortActivated(host As HostInfo, port As PortInfo)
    ''' <summary>Anzahl sichtbarer Hosts hat sich geändert (Filter/neue Hosts).</summary>
    Public Event VisibleCountChanged(visible As Integer, total As Integer)

    Public Sub New()
        View = View.Details
        FullRowSelect = True
        HideSelection = False
        MultiSelect = False
        GridLines = True
        DoubleBuffered = True
        OwnerDraw = True
        For i = 0 To ColumnTitles.Length - 1
            Columns.Add(ColumnTitles(i), DefaultWidths(i))
        Next
        Dim dpi As Single = 96
        Using g = CreateGraphics()
            dpi = g.DpiX
        End Using
        ' Die ImageList legt auch die Zeilenhöhe fest
        SmallImageList = DeviceTypes.CreateImageList(Math.Max(16, CInt(16 * dpi / 96)))
        UpdateHeaders()
    End Sub

    Private ReadOnly Property IconSize As Integer
        Get
            Return SmallImageList.ImageSize.Width
        End Get
    End Property

    Private Const GlyphWidth As Integer = 18

    ' Bereich am Zeilenanfang, in dem ein Klick auf-/zuklappt (+ und Icon)
    Private ReadOnly Property ToggleZone As Integer
        Get
            Return GlyphWidth + IconSize + 4
        End Get
    End Property

    ' ------------------------------------------------------------ Daten

    Public ReadOnly Property Hosts As List(Of HostInfo)
        Get
            Return ordered.Select(Function(x) x.Host).ToList()
        End Get
    End Property

    Public ReadOnly Property VisibleHosts As List(Of HostInfo)
        Get
            Return ordered.Where(AddressOf IsVisible).Select(Function(x) x.Host).ToList()
        End Get
    End Property

    Public Sub ClearHosts()
        Items.Clear()
        entries.Clear()
        ordered.Clear()
        RaiseEvent VisibleCountChanged(0, 0)
    End Sub

    ''' <summary>Host neu aufnehmen bzw. nach Änderungen aktualisieren.</summary>
    Public Sub RefreshHost(h As HostInfo)
        Dim e As Entry = Nothing
        Dim isNew = Not entries.TryGetValue(h.Ip, e)
        Dim replaced = False
        If isNew Then
            e = New Entry With {.Host = h}
            entries(h.Ip) = e
        ElseIf e.Host IsNot h Then
            ' gleiche IP, neues Objekt (z. B. Host aus dem letzten Scan wurde wieder gefunden)
            e.Host = h
            If h.Ports.Count = 0 Then e.Expanded = False
            replaced = True
        End If
        e.Kind = DeviceTypes.Classify(h)

        If isNew Then
            Dim pos = 0
            While pos < ordered.Count AndAlso Compare(ordered(pos), e) <= 0
                pos += 1
            End While
            ordered.Insert(pos, e)
            If IsVisible(e) Then Rebuild() Else RaiseCount()
            Return
        End If

        ' Reihenfolge noch korrekt? Sonst neu sortieren.
        Dim idx = ordered.IndexOf(e)
        Dim outOfOrder = (idx > 0 AndAlso Compare(ordered(idx - 1), e) > 0) OrElse
                         (idx < ordered.Count - 1 AndAlso Compare(e, ordered(idx + 1)) > 0)
        If outOfOrder Then ordered = ordered.OrderBy(Function(x) x, New EntryComparer(Me)).ToList()

        Dim item = FindHostItem(h)
        Dim shouldShow = IsVisible(e)
        If outOfOrder OrElse replaced OrElse (item IsNot Nothing) <> shouldShow Then
            Rebuild()
        ElseIf item IsNot Nothing Then
            FillHostItem(item, e)
            If e.Expanded Then
                ' Port-Zeilen auffrischen (Anzahl kann sich geändert haben)
                Dim first = item.Index + 1
                Dim existing = 0
                While first + existing < Items.Count
                    Dim pr = DirectCast(Items(first + existing).Tag, Row)
                    If pr.Port Is Nothing OrElse pr.Host IsNot h Then Exit While
                    existing += 1
                End While
                If existing <> h.Ports.Count Then
                    Rebuild()
                Else
                    For k = 0 To h.Ports.Count - 1
                        FillPortItem(Items(first + k), h, h.Ports(k))
                    Next
                End If
            End If
        End If
    End Sub

    Private Function FindHostItem(h As HostInfo) As ListViewItem
        For Each it As ListViewItem In Items
            Dim r = DirectCast(it.Tag, Row)
            If r.Host Is h AndAlso r.Port Is Nothing Then Return it
        Next
        Return Nothing
    End Function

    ''' <summary>Liste komplett neu aufbauen; Auswahl und Scrollposition bleiben erhalten.</summary>
    Private Sub Rebuild(Optional keepScroll As Boolean = True)
        Dim selRow = SelectedRow
        ' Nur merken, wenn tatsächlich gescrollt wurde – sonst bleibt die Liste oben
        Dim topRow = If(keepScroll AndAlso TopItem IsNot Nothing AndAlso TopItem.Index > 0, TryCast(TopItem.Tag, Row), Nothing)

        BeginUpdate()
        Items.Clear()
        Dim rows As New List(Of ListViewItem)
        For Each e In ordered
            If Not IsVisible(e) Then Continue For
            Dim hi = NewItem()
            FillHostItem(hi, e)
            rows.Add(hi)
            If e.Expanded Then
                For Each p In e.Host.Ports
                    Dim pi = NewItem()
                    FillPortItem(pi, e.Host, p)
                    rows.Add(pi)
                Next
            End If
        Next
        Items.AddRange(rows.ToArray())

        If selRow IsNot Nothing Then
            Dim it = FindRowItem(selRow)
            If it IsNot Nothing Then
                it.Selected = True
                it.Focused = True
            End If
        End If
        EndUpdate()
        If topRow IsNot Nothing Then
            ' Scrollposition bei Live-Aktualisierung beibehalten
            Dim it = FindRowItem(topRow)
            If it IsNot Nothing AndAlso it.Index > 0 Then
                Try
                    TopItem = it
                Catch
                End Try
            End If
        ElseIf SelectedItems.Count > 0 Then
            ' nach Sortieren/Filtern: Auswahl sichtbar halten
            SelectedItems(0).EnsureVisible()
        End If
        RaiseCount()
    End Sub

    Private Sub RaiseCount()
        RaiseEvent VisibleCountChanged(ordered.Where(AddressOf IsVisible).Count(), ordered.Count)
    End Sub

    Private Function FindRowItem(r As Row) As ListViewItem
        For Each it As ListViewItem In Items
            Dim x = DirectCast(it.Tag, Row)
            If x.Host Is r.Host AndAlso x.Port Is r.Port Then Return it
        Next
        Return Nothing
    End Function

    Private Shared Function NewItem() As ListViewItem
        Return New ListViewItem({"", "", "", "", "", "", ""})
    End Function

    Private Sub FillHostItem(item As ListViewItem, e As Entry)
        Dim h = e.Host
        SetTexts(item, h.Ip, h.Name, h.Mac, h.Vendor, h.PortList, DeviceTypes.DisplayName(e.Kind), h.ChangeText)
        Select Case h.Change
            Case ChangeState.New
                item.BackColor = Color.FromArgb(220, 252, 231)
                item.ForeColor = Color.FromArgb(21, 128, 61)
            Case ChangeState.Gone
                item.BackColor = Color.FromArgb(254, 226, 226)
                item.ForeColor = Color.FromArgb(185, 28, 28)
            Case ChangeState.Changed
                item.BackColor = Color.FromArgb(254, 243, 199)
                item.ForeColor = Color.FromArgb(146, 64, 14)
            Case ChangeState.Pending
                item.BackColor = BackColor
                item.ForeColor = Color.Silver
            Case Else
                item.BackColor = BackColor
                item.ForeColor = If(h.Ports.Count = 0, Color.Gray, ForeColor)
        End Select
        If item.Tag Is Nothing Then item.Tag = New Row With {.Host = h}
        If item.ListView Is Me Then Invalidate(item.Bounds)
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
        SetTexts(item, p.Port & "/" & p.Protocol, p.ServiceText, "", "", link, "", "")
        item.ForeColor = If(p.Action <> PortAction.None, Color.MediumBlue, ForeColor)
        item.BackColor = PortBack
        item.Tag = New Row With {.Host = h, .Port = p}
    End Sub

    Private Shared Sub SetTexts(item As ListViewItem, ParamArray texts As String())
        For i = 0 To texts.Length - 1
            Dim t = If(texts(i), "")
            If item.SubItems(i).Text <> t Then item.SubItems(i).Text = t
        Next
    End Sub

    ' ------------------------------------------------------------ Sortieren

    Private Class EntryComparer
        Implements IComparer(Of Entry)
        Private ReadOnly owner As HostList
        Public Sub New(o As HostList)
            owner = o
        End Sub
        Public Function Compare(x As Entry, y As Entry) As Integer Implements IComparer(Of Entry).Compare
            Return owner.Compare(x, y)
        End Function
    End Class

    ''' <summary>Vergleich nach aktueller Sortierspalte; leere Werte immer ans Ende; bei Gleichstand nach IP.</summary>
    Private Function Compare(a As Entry, b As Entry) As Integer
        Dim r As Integer
        Select Case sortCol
            Case Col.Address
                r = a.Host.SortKey.CompareTo(b.Host.SortKey)
                Return If(sortAsc, r, -r)
            Case Col.Mac
                Dim ka = MacKey(a.Host.Mac)
                Dim kb = MacKey(b.Host.Mac)
                If ka.HasValue <> kb.HasValue Then Return If(ka.HasValue, -1, 1)
                r = If(ka.HasValue, ka.Value.CompareTo(kb.Value), 0)
            Case Col.Ports
                If (a.Host.Ports.Count = 0) <> (b.Host.Ports.Count = 0) Then Return If(a.Host.Ports.Count > 0, -1, 1)
                r = a.Host.Ports.Count.CompareTo(b.Host.Ports.Count)
                If r = 0 AndAlso a.Host.Ports.Count > 0 Then r = a.Host.Ports(0).Port.CompareTo(b.Host.Ports(0).Port)
            Case Else
                Dim sa = TextFor(a)
                Dim sb = TextFor(b)
                If (sa = "") <> (sb = "") Then Return If(sa <> "", -1, 1)
                r = String.Compare(sa, sb, StringComparison.CurrentCultureIgnoreCase)
        End Select
        If Not sortAsc Then r = -r
        If r = 0 Then r = a.Host.SortKey.CompareTo(b.Host.SortKey)
        Return r
    End Function

    Private Function TextFor(e As Entry) As String
        Select Case sortCol
            Case Col.Name : Return e.Host.Name
            Case Col.Vendor : Return e.Host.Vendor
            Case Col.Kind : Return DeviceTypes.DisplayName(e.Kind)
            Case Col.Change : Return If(e.Host.Change = ChangeState.None, "", CInt(e.Host.Change) & e.Host.ChangeText)
            Case Else : Return ""
        End Select
    End Function

    ''' <summary>MAC als Zahl (AA:BB:CC:DD:EE:FF -> 0xAABBCCDDEEFF); Nothing wenn leer/ungültig.</summary>
    Public Shared Function MacKey(mac As String) As ULong?
        Dim hex = If(mac, "").Replace(":", "").Replace("-", "").Replace(".", "")
        Dim v As ULong
        If hex.Length = 12 AndAlso ULong.TryParse(hex, Globalization.NumberStyles.HexNumber, Nothing, v) Then Return v
        Return Nothing
    End Function

    Public Sub SortBy(c As Col, ascending As Boolean)
        sortCol = c
        sortAsc = ascending
        ordered = ordered.OrderBy(Function(x) x, New EntryComparer(Me)).ToList()
        UpdateHeaders()
        If Items.Count > 0 Then EnsureVisible(0)
        Rebuild(keepScroll:=False)
    End Sub

    Protected Overrides Sub OnColumnClick(e As ColumnClickEventArgs)
        MyBase.OnColumnClick(e)
        Dim c = CType(e.Column, Col)
        SortBy(c, If(c = sortCol, Not sortAsc, True))
    End Sub

    Private Sub UpdateHeaders()
        For i = 0 To Columns.Count - 1
            Columns(i).Text = ColumnTitles(i) & If(i = CInt(sortCol), If(sortAsc, "  ▲", "  ▼"), "")
        Next
    End Sub

    ' ------------------------------------------------------------ Filtern

    ''' <summary>Leerzeichen-getrennte Begriffe, alle müssen vorkommen (IP, Name, MAC, Hersteller, Typ, Ports, Dienste).</summary>
    Public Property FilterText As String
        Get
            Return String.Join(" ", filterTerms)
        End Get
        Set(value As String)
            Dim terms = If(value, "").ToLowerInvariant().Split({" "c}, StringSplitOptions.RemoveEmptyEntries)
            If String.Join(" ", terms) = String.Join(" ", filterTerms) Then Return
            filterTerms = terms
            Rebuild(keepScroll:=False)
        End Set
    End Property

    Private Function IsVisible(e As Entry) As Boolean
        If filterTerms.Length = 0 Then Return True
        Dim h = e.Host
        Dim hay = String.Join(" ", h.Ip, h.Name, h.Mac, h.Mac.Replace(":", ""), h.Vendor,
                              DeviceTypes.DisplayName(e.Kind), h.ChangeText,
                              String.Join(" ", h.Ports.Select(Function(p) p.Port & "/" & p.Protocol & " " & p.Service))).ToLowerInvariant()
        Dim macHex = h.Mac.Replace(":", "").ToLowerInvariant()
        Return filterTerms.All(Function(t) hay.Contains(t) OrElse (macHex <> "" AndAlso IsMacLike(t) AndAlso
                                                                   macHex.Contains(t.Replace(":", "").Replace("-", ""))))
    End Function

    ' Begriff sieht aus wie (Teil einer) MAC in Windows- oder Linux-Schreibweise: 50-4f-94, 50:4f, 504f94
    Private Shared Function IsMacLike(t As String) As Boolean
        Return (t.Contains("-") OrElse t.Contains(":")) AndAlso t.All(Function(c) Uri.IsHexDigit(c) OrElse c = ":"c OrElse c = "-"c)
    End Function

    ' ------------------------------------------------------------ Auf-/Zuklappen

    Private Sub Toggle(h As HostInfo)
        Dim e As Entry = Nothing
        If Not entries.TryGetValue(h.Ip, e) OrElse h.Ports.Count = 0 Then Return
        e.Expanded = Not e.Expanded
        Rebuild()
    End Sub

    Public Sub ExpandAll(expandIt As Boolean)
        For Each e In ordered
            e.Expanded = expandIt AndAlso e.Host.Ports.Count > 0
        Next
        Rebuild()
    End Sub

    ' ------------------------------------------------------------ Zeichnen

    Protected Overrides Sub OnDrawColumnHeader(e As DrawListViewColumnHeaderEventArgs)
        e.DrawDefault = True
        MyBase.OnDrawColumnHeader(e)
    End Sub

    Protected Overrides Sub OnDrawSubItem(e As DrawListViewSubItemEventArgs)
        Dim item = e.Item
        Dim r = TryCast(item.Tag, Row)
        Dim g = e.Graphics
        ' Bei Spalte 0 liefert Windows die Breite der ganzen Zeile -> auf Spaltenbreite begrenzen
        Dim bounds = e.Bounds
        If e.ColumnIndex = 0 Then bounds = New Rectangle(e.Bounds.X, e.Bounds.Y, Columns(0).Width, e.Bounds.Height)

        Dim selected = item.Selected
        Dim back = If(selected, If(Focused, SystemColors.Highlight, SystemColors.ControlLight), item.BackColor)
        Dim fore = If(selected AndAlso Focused, SystemColors.HighlightText, item.ForeColor)
        Using b As New SolidBrush(back)
            g.FillRectangle(b, bounds)
        End Using

        Dim textRect = New Rectangle(bounds.X + 4, bounds.Y, Math.Max(0, bounds.Width - 6), bounds.Height)
        If e.ColumnIndex = 0 AndAlso r IsNot Nothing Then
            Dim x = bounds.X + 2
            If r.Port Is Nothing Then
                ' [+] / [–]
                If r.Host.Ports.Count > 0 Then
                    Dim en As Entry = Nothing
                    entries.TryGetValue(r.Host.Ip, en)
                    DrawGlyph(g, x + 3, bounds.Y + (bounds.Height - 9) \ 2, en IsNot Nothing AndAlso en.Expanded, fore)
                End If
                x += GlyphWidth
                ' Geräteicon
                Dim en2 As Entry = Nothing
                Dim kind = If(entries.TryGetValue(r.Host.Ip, en2), en2.Kind, DeviceKind.Unknown)
                Dim img = SmallImageList.Images(kind.ToString())
                If img IsNot Nothing AndAlso x + IconSize <= bounds.Right Then
                    g.DrawImage(img, x, bounds.Y + (bounds.Height - IconSize) \ 2, IconSize, IconSize)
                End If
                x += IconSize + 4
            Else
                x += GlyphWidth + IconSize + 4 + 8   ' Port-Zeilen eingerückt
            End If
            textRect = New Rectangle(x, bounds.Y, Math.Max(0, bounds.Right - x - 2), bounds.Height)
        End If

        TextRenderer.DrawText(g, e.SubItem.Text, Font, textRect, fore,
                              TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or
                              TextFormatFlags.EndEllipsis Or TextFormatFlags.NoPrefix Or TextFormatFlags.SingleLine)
    End Sub

    Private Shared Sub DrawGlyph(g As Graphics, x As Integer, y As Integer, expanded As Boolean, c As Color)
        Using p As New Pen(Color.FromArgb(140, c), 1)
            g.DrawRectangle(p, x, y, 8, 8)
        End Using
        Using p As New Pen(c, 1)
            g.DrawLine(p, x + 2, y + 4, x + 6, y + 4)
            If Not expanded Then g.DrawLine(p, x + 4, y + 2, x + 4, y + 6)
        End Using
    End Sub

    ' Bekanntes ListView-Problem mit OwnerDraw: Zeilen werden beim Überfahren nicht sauber neu gezeichnet
    Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
        MyBase.OnMouseMove(e)
        Dim it = GetItemAt(e.X, e.Y)
        If it IsNot hoverItem Then
            If hoverItem IsNot Nothing AndAlso hoverItem.ListView Is Me Then Invalidate(hoverItem.Bounds)
            If it IsNot Nothing Then Invalidate(it.Bounds)
            hoverItem = it
        End If
    End Sub

    Protected Overrides Sub OnGotFocus(e As EventArgs)
        MyBase.OnGotFocus(e)
        Invalidate()
    End Sub

    Protected Overrides Sub OnLostFocus(e As EventArgs)
        MyBase.OnLostFocus(e)
        Invalidate()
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
                            Dim hostItem = FindHostItem(r.Host)
                            If hostItem IsNot Nothing Then
                                hostItem.Selected = True
                                hostItem.Focused = True
                                hostItem.EnsureVisible()
                            End If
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
