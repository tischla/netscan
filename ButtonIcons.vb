Imports System.Drawing
Imports System.Drawing.Drawing2D

''' <summary>Kleine Symbole für die Schaltflächen, zur Laufzeit gezeichnet (keine Bilddateien nötig).</summary>
Public NotInheritable Class ButtonIcons

    Private Sub New()
    End Sub

    Public Enum Kind
        Play
        [Stop]
        Copy
        Report
        Save
        Settings
        Folder
        Help
        Network
    End Enum

    Public Shared Function Create(k As Kind, size As Integer) As Bitmap
        Dim bmp As New Bitmap(size, size)
        Using g = Graphics.FromImage(bmp)
            g.SmoothingMode = SmoothingMode.AntiAlias
            g.ScaleTransform(size / 16.0F, size / 16.0F)
            Select Case k
                Case Kind.Play
                    Using b As New SolidBrush(Color.FromArgb(22, 163, 74)), p As New Pen(Color.FromArgb(21, 128, 61), 1)
                        Dim tri = {New PointF(3.5F, 2), New PointF(14, 8), New PointF(3.5F, 14)}
                        g.FillPolygon(b, tri)
                        g.DrawPolygon(p, tri)
                    End Using

                Case Kind.Stop
                    Using b As New SolidBrush(Color.FromArgb(220, 38, 38))
                        FillRounded(g, b, 3, 3, 10, 10, 2)
                    End Using

                Case Kind.Copy
                    Using p As New Pen(Color.FromArgb(71, 85, 105), 1.2F)
                        g.FillRectangle(Brushes.White, 2, 2, 8, 10)
                        g.DrawRectangle(p, 2, 2, 8, 10)
                        g.FillRectangle(Brushes.White, 6, 5, 8, 10)
                        g.DrawRectangle(p, 6, 5, 8, 10)
                        g.DrawLine(p, 8, 8, 12, 8)
                        g.DrawLine(p, 8, 10.5F, 12, 10.5F)
                        g.DrawLine(p, 8, 13, 11, 13)
                    End Using

                Case Kind.Report
                    Using p As New Pen(Color.FromArgb(37, 99, 235), 1.2F), b As New SolidBrush(Color.FromArgb(37, 99, 235))
                        Dim doc = {New PointF(3, 1.5F), New PointF(10, 1.5F), New PointF(13, 4.5F), New PointF(13, 14.5F), New PointF(3, 14.5F)}
                        g.FillPolygon(Brushes.White, doc)
                        g.DrawPolygon(p, doc)
                        g.DrawLine(p, 5, 5, 9, 5)
                        g.DrawLine(p, 5, 7.5F, 11, 7.5F)
                        ' kleines Balkendiagramm
                        g.FillRectangle(b, 5, 11, 1.6F, 2)
                        g.FillRectangle(b, 7.4F, 9.5F, 1.6F, 3.5F)
                        g.FillRectangle(b, 9.8F, 10.3F, 1.6F, 2.7F)
                    End Using

                Case Kind.Save
                    Using b As New SolidBrush(Color.FromArgb(51, 65, 85))
                        FillRounded(g, b, 1.5F, 1.5F, 13, 13, 1.5F)
                    End Using
                    g.FillRectangle(Brushes.White, 4, 2.5F, 7, 4.5F)
                    Using b As New SolidBrush(Color.FromArgb(51, 65, 85))
                        g.FillRectangle(b, 8.5F, 3, 1.5F, 3)
                    End Using
                    g.FillRectangle(Brushes.Gainsboro, 3.5F, 9, 9, 5)

                Case Kind.Settings
                    Using p As New Pen(Color.FromArgb(71, 85, 105), 1.4F), b As New SolidBrush(Color.FromArgb(71, 85, 105))
                        ' drei Schieberegler
                        For i = 0 To 2
                            Dim y = 3.5F + i * 4.5F
                            g.DrawLine(p, 2, y, 14, y)
                            Dim x = {10.0F, 5.0F, 8.5F}(i)
                            g.FillEllipse(b, x - 2, y - 2, 4, 4)
                            g.FillEllipse(Brushes.White, x - 0.9F, y - 0.9F, 1.8F, 1.8F)
                        Next
                    End Using

                Case Kind.Folder
                    Using b As New SolidBrush(Color.FromArgb(234, 179, 8)), d As New SolidBrush(Color.FromArgb(202, 138, 4))
                        g.FillPolygon(d, {New PointF(1.5F, 3), New PointF(6, 3), New PointF(7.5F, 4.5F), New PointF(14.5F, 4.5F),
                                          New PointF(14.5F, 13.5F), New PointF(1.5F, 13.5F)})
                        g.FillPolygon(b, {New PointF(1.5F, 6.5F), New PointF(14.5F, 6.5F), New PointF(14.5F, 13.5F), New PointF(1.5F, 13.5F)})
                    End Using

                Case Kind.Network
                    Dim c = Color.FromArgb(13, 148, 136)
                    Using p As New Pen(c, 1.4F), b As New SolidBrush(c)
                        g.DrawLine(p, 8, 4.5F, 8, 8)
                        g.DrawLine(p, 3.5F, 8, 12.5F, 8)
                        g.DrawLine(p, 3.5F, 8, 3.5F, 11)
                        g.DrawLine(p, 12.5F, 8, 12.5F, 11)
                        g.FillRectangle(b, 5.5F, 1, 5, 4)
                        g.FillRectangle(b, 1, 10.5F, 5, 4)
                        g.FillRectangle(b, 10, 10.5F, 5, 4)
                    End Using

                Case Kind.Help
                    Using b As New SolidBrush(Color.FromArgb(37, 99, 235))
                        g.FillEllipse(b, 1.5F, 1.5F, 13, 13)
                    End Using
                    Using f As New Font("Arial", 10, FontStyle.Bold, GraphicsUnit.Pixel)
                        Dim sf As New StringFormat With {.Alignment = StringAlignment.Center, .LineAlignment = StringAlignment.Center}
                        g.DrawString("?", f, Brushes.White, New RectangleF(0, 0.5F, 16, 16), sf)
                    End Using
            End Select
        End Using
        Return bmp
    End Function

    Private Shared Sub FillRounded(g As Graphics, b As Brush, x As Single, y As Single, w As Single, h As Single, r As Single)
        Using path As New GraphicsPath()
            path.AddArc(x, y, r * 2, r * 2, 180, 90)
            path.AddArc(x + w - r * 2, y, r * 2, r * 2, 270, 90)
            path.AddArc(x + w - r * 2, y + h - r * 2, r * 2, r * 2, 0, 90)
            path.AddArc(x, y + h - r * 2, r * 2, r * 2, 90, 90)
            path.CloseFigure()
            g.FillPath(b, path)
        End Using
    End Sub
End Class
