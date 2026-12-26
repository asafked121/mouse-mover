using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows;
using System.Windows.Media;
using MouseMover.Core.Lifecycle;

namespace MouseMover.App.Services;

/// <summary>
/// Generates crisp state-coded icons programmatically for the window, taskbar overlay,
/// taskbar thumbnail button, and system tray icon (zero external binary icon dependencies).
/// </summary>
public static class IconFactory
{
    public static Icon CreateTrayIcon(AppLifecycleState state)
    {
        const int size = 32;
        using Bitmap bitmap = new(size, size);
        using (Graphics g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(System.Drawing.Color.Transparent);

            System.Drawing.Color fill = GetDrawingColor(state);
            using SolidBrush bgBrush = new(fill);
            g.FillEllipse(bgBrush, 2, 2, size - 4, size - 4);

            using System.Drawing.Pen ringPen = new(System.Drawing.Color.White, 2f);
            g.DrawEllipse(ringPen, 2, 2, size - 4, size - 4);

            // Draw a simple crisp center glyph matching state so state never relies on color alone.
            using SolidBrush glyphBrush = new(System.Drawing.Color.White);
            switch (state)
            {
                case AppLifecycleState.Active:
                    // Play triangle
                    g.FillPolygon(glyphBrush, [new PointF(12, 9), new PointF(23, 16), new PointF(12, 23)]);
                    break;
                case AppLifecycleState.YieldingToUser:
                    // Small diamond (waiting)
                    g.FillPolygon(glyphBrush, [new PointF(16, 9), new PointF(22, 16), new PointF(16, 23), new PointF(10, 16)]);
                    break;
                case AppLifecycleState.Paused:
                    // Pause bars
                    g.FillRectangle(glyphBrush, 11, 10, 3.5f, 12);
                    g.FillRectangle(glyphBrush, 17.5f, 10, 3.5f, 12);
                    break;
                case AppLifecycleState.Tutorial:
                    // Ring dot
                    g.FillEllipse(glyphBrush, 12, 12, 8, 8);
                    break;
                default:
                    // Stop square
                    g.FillRectangle(glyphBrush, 11, 11, 10, 10);
                    break;
            }
        }

        // Encode as a standard single-image PNG-in-ICO stream (100% managed, zero GDI handle leaks or P/Invoke).
        using MemoryStream pngStream = new();
        bitmap.Save(pngStream, System.Drawing.Imaging.ImageFormat.Png);
        byte[] pngBytes = pngStream.ToArray();

        using MemoryStream icoStream = new();
        using (BinaryWriter writer = new(icoStream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            // ICONDIR header (6 bytes)
            writer.Write((ushort)0); // reserved
            writer.Write((ushort)1); // type = icon
            writer.Write((ushort)1); // image count

            // ICONDIRENTRY (16 bytes)
            writer.Write((byte)size);            // width
            writer.Write((byte)size);            // height
            writer.Write((byte)0);               // color count
            writer.Write((byte)0);               // reserved
            writer.Write((ushort)1);             // planes
            writer.Write((ushort)32);            // bit count
            writer.Write((uint)pngBytes.Length); // bytes in resource
            writer.Write((uint)22);              // image offset

            writer.Write(pngBytes);
        }

        icoStream.Position = 0;
        return new Icon(icoStream);
    }

    public static ImageSource CreateTaskbarOverlay(AppLifecycleState state)
    {
        if (state == AppLifecycleState.Idle)
        {
            return new DrawingImage();
        }

        System.Windows.Media.Color color = GetMediaColor(state);
        DrawingGroup group = new();
        group.Children.Add(new GeometryDrawing(
            new SolidColorBrush(color),
            new System.Windows.Media.Pen(System.Windows.Media.Brushes.White, 1.5),
            new EllipseGeometry(new System.Windows.Point(8, 8), 6.5, 6.5)));

        if (state == AppLifecycleState.Paused)
        {
            GeometryGroup bars = new();
            bars.Children.Add(new RectangleGeometry(new Rect(5.5, 4.5, 2, 7)));
            bars.Children.Add(new RectangleGeometry(new Rect(8.5, 4.5, 2, 7)));
            group.Children.Add(new GeometryDrawing(System.Windows.Media.Brushes.White, null, bars));
        }

        DrawingImage image = new(group);
        image.Freeze();
        return image;
    }

    public static ImageSource CreateWindowIcon(AppLifecycleState state)
    {
        System.Windows.Media.Color color = GetMediaColor(state);
        DrawingGroup group = new();
        group.Children.Add(new GeometryDrawing(
            new SolidColorBrush(color),
            new System.Windows.Media.Pen(System.Windows.Media.Brushes.White, 2),
            new EllipseGeometry(new System.Windows.Point(16, 16), 14, 14)));
        group.Children.Add(new GeometryDrawing(
            System.Windows.Media.Brushes.White,
            null,
            new EllipseGeometry(new System.Windows.Point(16, 16), 4.5, 4.5)));

        DrawingImage image = new(group);
        image.Freeze();
        return image;
    }

    public static ImageSource CreateThumbButtonIcon(bool showPause)
    {
        DrawingGroup group = new();
        if (showPause)
        {
            GeometryGroup bars = new();
            bars.Children.Add(new RectangleGeometry(new Rect(4, 3, 3, 10)));
            bars.Children.Add(new RectangleGeometry(new Rect(9, 3, 3, 10)));
            group.Children.Add(new GeometryDrawing(System.Windows.Media.Brushes.White, null, bars));
        }
        else
        {
            StreamGeometry triangle = new();
            using (StreamGeometryContext ctx = triangle.Open())
            {
                ctx.BeginFigure(new System.Windows.Point(4.5, 3), isFilled: true, isClosed: true);
                ctx.LineTo(new System.Windows.Point(12.5, 8), isStroked: false, isSmoothJoin: false);
                ctx.LineTo(new System.Windows.Point(4.5, 13), isStroked: false, isSmoothJoin: false);
            }

            triangle.Freeze();
            group.Children.Add(new GeometryDrawing(System.Windows.Media.Brushes.White, null, triangle));
        }

        DrawingImage image = new(group);
        image.Freeze();
        return image;
    }

    private static System.Drawing.Color GetDrawingColor(AppLifecycleState state) => state switch
    {
        AppLifecycleState.Active => System.Drawing.Color.FromArgb(22, 163, 74),
        AppLifecycleState.YieldingToUser => System.Drawing.Color.FromArgb(13, 148, 136),
        AppLifecycleState.Paused => System.Drawing.Color.FromArgb(217, 119, 6),
        AppLifecycleState.Tutorial => System.Drawing.Color.FromArgb(37, 99, 235),
        _ => System.Drawing.Color.FromArgb(100, 116, 139),
    };

    private static System.Windows.Media.Color GetMediaColor(AppLifecycleState state) => state switch
    {
        AppLifecycleState.Active => System.Windows.Media.Color.FromRgb(22, 163, 74),
        AppLifecycleState.YieldingToUser => System.Windows.Media.Color.FromRgb(13, 148, 136),
        AppLifecycleState.Paused => System.Windows.Media.Color.FromRgb(217, 119, 6),
        AppLifecycleState.Tutorial => System.Windows.Media.Color.FromRgb(37, 99, 235),
        _ => System.Windows.Media.Color.FromRgb(100, 116, 139),
    };
}
