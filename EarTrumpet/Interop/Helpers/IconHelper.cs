using EarTrumpet.Extensions;
using System;
using System.Diagnostics;
using System.Drawing;
using System.Text;

namespace EarTrumpet.Interop.Helpers
{
    public class IconHelper
    {
        public static Icon LoadIconForTaskbar(string path, uint dpi)
        {
            Icon icon = null;
            if (path.StartsWith("pack://"))
            {
                using (var stream = System.Windows.Application.GetResourceStream(new Uri(path)).Stream)
                {
                    icon = new Icon(stream, new Size(
                        User32.GetSystemMetricsForDpi(User32.SystemMetrics.SM_CXICON, dpi),
                        User32.GetSystemMetricsForDpi(User32.SystemMetrics.SM_CYICON, dpi)));
                }
            }
            else
            {
                var iconPath = new StringBuilder(path);
                int iconIndex = Shlwapi.PathParseIconLocationW(iconPath);
                icon = LoadIconResource(iconPath.ToString(), iconIndex,
                    User32.GetSystemMetricsForDpi(User32.SystemMetrics.SM_CXSMICON, dpi),
                    User32.GetSystemMetricsForDpi(User32.SystemMetrics.SM_CYSMICON, dpi));
            }
            Trace.WriteLine($"IconHelper LoadIconForTaskbar {path} {icon?.Width}x{icon?.Height}");
            return icon;
        }

        public static Icon LoadIconResource(string path, int iconOrdinal, int cx, int cy)
        {
            using (var hModule = Kernel32.LoadLibraryEx(path, IntPtr.Zero, Kernel32.LoadLibraryFlags.LOAD_LIBRARY_AS_DATAFILE | Kernel32.LoadLibraryFlags.LOAD_LIBRARY_AS_IMAGE_RESOURCE))
            {
                var groupResInfo = Kernel32.FindResourceW(hModule, new IntPtr(iconOrdinal), Kernel32.RT_GROUP_ICON);
                var groupResData = Kernel32.LockResource(Kernel32.LoadResource(hModule, groupResInfo));
                var iconId = User32.LookupIconIdFromDirectoryEx(groupResData, true, cx, cy, User32.LoadImageFlags.LR_DEFAULTCOLOR);

                var iconResInfo = Kernel32.FindResourceW(hModule, new IntPtr(iconId), Kernel32.RT_ICON);
                var iconResData = Kernel32.LockResource(Kernel32.LoadResource(hModule, iconResInfo));
                var iconResSize = Kernel32.SizeofResource(hModule, iconResInfo);
                var iconHandle = User32.CreateIconFromResourceEx(iconResData, iconResSize, true, User32.IconCursorVersion.Default, cx, cy, User32.LoadImageFlags.LR_DEFAULTCOLOR);
                return Icon.FromHandle(iconHandle).AsDisposableIcon();
            }
        }

        public static Icon ColorIcon(Icon originalIcon, double fillPercent, System.Windows.Media.Color newColor)
        {
            using (var bitmap = originalIcon.ToBitmap())
            {
                for (int y = 0; y < bitmap.Height; y++)
                {
                    for (int x = 0; x < bitmap.Width * fillPercent; x++)
                    {
                        var pixel = bitmap.GetPixel(x, y);

                        if (pixel.R > 220)
                        {
                            bitmap.SetPixel(x, y, Color.FromArgb(pixel.A, newColor.R, newColor.G, newColor.B));
                        }
                    }
                }

                return Icon.FromHandle(bitmap.GetHicon()).AsDisposableIcon();
            }
        }

        public static Icon CreateToneLuxTrayIcon(int sizePx, System.Windows.Media.Color strokeColor, int waveBars, bool isMuted)
        {
            int size = Math.Max(16, sizePx);
            if (size <= 16)
            {
                return CreatePixelPerfect16x16TrayIcon(strokeColor, waveBars, isMuted);
            }

            double scale = size / 16.0;
            double strokeWidth = size < 24 ? 1.0 : Math.Max(2.0, Math.Round(size / 16.0));
            bool oddStroke = ((int)Math.Round(strokeWidth) % 2) == 1;

            double Snap(double v) => oddStroke ? Math.Floor(v) + 0.5 : Math.Round(v);

            var brush = new System.Windows.Media.SolidColorBrush(strokeColor);
            brush.Freeze();

            var pen = new System.Windows.Media.Pen(brush, strokeWidth)
            {
                StartLineCap = System.Windows.Media.PenLineCap.Flat,
                EndLineCap = System.Windows.Media.PenLineCap.Flat,
                LineJoin = System.Windows.Media.PenLineJoin.Miter
            };
            pen.Freeze();

            double cy = Snap(size / 2.0);
            double xLeft = Snap(0.5 * scale);
            double xNeck = Snap(2.5 * scale);
            double xRight = Snap(5.5 * scale);
            double neckHalf = Math.Max(2.0, Math.Round(2.0 * scale));
            double flareHalf = Math.Max(4.0, Math.Round(5.0 * scale));

            var visual = new System.Windows.Media.DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                var speakerGeo = new System.Windows.Media.StreamGeometry();
                using (var ctx = speakerGeo.Open())
                {
                    ctx.BeginFigure(new System.Windows.Point(xLeft, cy - neckHalf), isFilled: false, isClosed: true);
                    ctx.LineTo(new System.Windows.Point(xNeck, cy - neckHalf), true, true);
                    ctx.LineTo(new System.Windows.Point(xRight, cy - flareHalf), true, true);
                    ctx.LineTo(new System.Windows.Point(xRight, cy + flareHalf), true, true);
                    ctx.LineTo(new System.Windows.Point(xNeck, cy + neckHalf), true, true);
                    ctx.LineTo(new System.Windows.Point(xLeft, cy + neckHalf), true, true);
                }
                speakerGeo.Freeze();
                dc.DrawGeometry(null, pen, speakerGeo);

                if (isMuted)
                {
                    double crossCx = Math.Round(10.5 * scale);
                    double half = Math.Max(2.0, Math.Round(2.2 * scale));
                    var crossPen = new System.Windows.Media.Pen(brush, strokeWidth)
                    {
                        StartLineCap = System.Windows.Media.PenLineCap.Round,
                        EndLineCap = System.Windows.Media.PenLineCap.Round
                    };
                    crossPen.Freeze();
                    dc.DrawLine(crossPen,
                        new System.Windows.Point(crossCx - half, cy - half),
                        new System.Windows.Point(crossCx + half, cy + half));
                    dc.DrawLine(crossPen,
                        new System.Windows.Point(crossCx + half, cy - half),
                        new System.Windows.Point(crossCx - half, cy + half));
                }
                else
                {
                    double arcCx = xRight + 0.5 * scale;
                    var arcPen = new System.Windows.Media.Pen(brush, strokeWidth)
                    {
                        StartLineCap = System.Windows.Media.PenLineCap.Round,
                        EndLineCap = System.Windows.Media.PenLineCap.Round
                    };
                    arcPen.Freeze();

                    if (waveBars >= 1)
                    {
                        DrawWaveArc(dc, arcPen, arcCx, cy, 3.2 * scale, 40.0);
                    }
                    if (waveBars >= 2)
                    {
                        DrawWaveArc(dc, arcPen, arcCx, cy, 6.2 * scale, 42.0);
                    }

                    // Minimal solid light dot in upper-right echoing WiFi dot quality
                    double dotRadius = Math.Max(1.0, Math.Round(1.0 * scale));
                    var dotCenter = new System.Windows.Point(
                        Math.Round(size - dotRadius - 0.5 * scale),
                        Math.Round(2.5 * scale));
                    dc.DrawEllipse(brush, null, dotCenter, dotRadius, dotRadius);
                }
            }

            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(
                size,
                size,
                96,
                96,
                System.Windows.Media.PixelFormats.Pbgra32);
            rtb.Render(visual);

            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));

            using (var pngStream = new System.IO.MemoryStream())
            {
                encoder.Save(pngStream);
                return CreateIconFromPngStream(pngStream, size);
            }
        }

        private static Icon CreatePixelPerfect16x16TrayIcon(System.Windows.Media.Color strokeColor, int waveBars, bool isMuted)
        {
            const int size = 16;
            byte[,] alpha = new byte[size, size];

            void ApplyLayer(string[] rows)
            {
                for (int y = 0; y < size && y < rows.Length; y++)
                {
                    var row = rows[y];
                    for (int x = 0; x < size && x < row.Length; x++)
                    {
                        byte a;
                        switch (row[x])
                        {
                            case '#': a = 255; break;
                            case '+': a = 195; break;
                            case ':': a = 115; break;
                            case '.': a = 48; break;
                            default: a = 0; break;
                        }
                        if (a > alpha[x, y])
                        {
                            alpha[x, y] = a;
                        }
                    }
                }
            }

            // Razor-sharp 16x16 speaker silhouette matching native SndVolSSO.dll sharpness
            ApplyLayer(new[]
            {
                "                ",
                "                ",
                "    :#          ",
                "   :##          ",
                "  :#:#          ",
                "###: #          ",
                "#    #          ",
                "#    #          ",
                "#    #          ",
                "#    #          ",
                "###: #          ",
                "  :#:#          ",
                "   :##          ",
                "    :#          ",
                "                ",
                "                ",
            });

            if (isMuted)
            {
                ApplyLayer(new[]
                {
                    "                ",
                    "                ",
                    "                ",
                    "                ",
                    "                ",
                    "        +:  :+  ",
                    "        :#::#:  ",
                    "         :##:   ",
                    "         :##:   ",
                    "        :#::#:  ",
                    "        +:  :+  ",
                    "                ",
                    "                ",
                    "                ",
                    "                ",
                    "                ",
                });
            }
            else
            {
                // Crisp 2x2 solid light dot at top-right (x=14..15, y=2..3)
                ApplyLayer(new[]
                {
                    "                ",
                    "                ",
                    "              ##",
                    "              ##",
                    "                ",
                    "                ",
                    "                ",
                    "                ",
                    "                ",
                    "                ",
                    "                ",
                    "                ",
                    "                ",
                    "                ",
                    "                ",
                    "                ",
                });

                if (waveBars >= 1)
                {
                    ApplyLayer(new[]
                    {
                        "                ",
                        "                ",
                        "                ",
                        "                ",
                        "                ",
                        "        #.      ",
                        "        :+      ",
                        "         #      ",
                        "         #      ",
                        "        :+      ",
                        "        #.      ",
                        "                ",
                        "                ",
                        "                ",
                        "                ",
                        "                ",
                    });
                }

                if (waveBars >= 2)
                {
                    ApplyLayer(new[]
                    {
                        "                ",
                        "                ",
                        "                ",
                        "                ",
                        "           #.   ",
                        "           :+   ",
                        "            #   ",
                        "            #   ",
                        "            #   ",
                        "            #   ",
                        "           :+   ",
                        "           #.   ",
                        "                ",
                        "                ",
                        "                ",
                        "                ",
                    });
                }
            }

            using (var bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        byte a = alpha[x, y];
                        if (a > 0)
                        {
                            bmp.SetPixel(x, y, Color.FromArgb(a, strokeColor.R, strokeColor.G, strokeColor.B));
                        }
                    }
                }

                using (var pngStream = new System.IO.MemoryStream())
                {
                    bmp.Save(pngStream, System.Drawing.Imaging.ImageFormat.Png);
                    return CreateIconFromPngStream(pngStream, size);
                }
            }
        }

        private static Icon CreateIconFromPngStream(System.IO.MemoryStream pngStream, int size)
        {
            var pngBytes = pngStream.ToArray();
            var pinned = System.Runtime.InteropServices.GCHandle.Alloc(pngBytes, System.Runtime.InteropServices.GCHandleType.Pinned);
            try
            {
                var hIcon = User32.CreateIconFromResourceEx(
                    pinned.AddrOfPinnedObject(),
                    pngBytes.Length,
                    true,
                    User32.IconCursorVersion.Default,
                    size,
                    size,
                    User32.LoadImageFlags.LR_DEFAULTCOLOR);
                if (hIcon != IntPtr.Zero)
                {
                    return Icon.FromHandle(hIcon).AsDisposableIcon();
                }
            }
            finally
            {
                pinned.Free();
            }

            pngStream.Position = 0;
            using (var fallbackBmp = new Bitmap(pngStream))
            {
                return Icon.FromHandle(fallbackBmp.GetHicon()).AsDisposableIcon();
            }
        }

        private static void DrawWaveArc(
            System.Windows.Media.DrawingContext dc,
            System.Windows.Media.Pen pen,
            double cx,
            double cy,
            double radius,
            double halfAngleDeg)
        {
            double rad = halfAngleDeg * Math.PI / 180.0;
            double dx = radius * Math.Cos(rad);
            double dy = radius * Math.Sin(rad);

            var start = new System.Windows.Point(cx + dx, cy - dy);
            var end = new System.Windows.Point(cx + dx, cy + dy);

            var arcGeo = new System.Windows.Media.StreamGeometry();
            using (var ctx = arcGeo.Open())
            {
                ctx.BeginFigure(start, isFilled: false, isClosed: false);
                ctx.ArcTo(
                    end,
                    new System.Windows.Size(radius, radius),
                    0,
                    isLargeArc: false,
                    sweepDirection: System.Windows.Media.SweepDirection.Clockwise,
                    isStroked: true,
                    isSmoothJoin: true);
            }
            arcGeo.Freeze();
            dc.DrawGeometry(null, pen, arcGeo);
        }
    }
}
