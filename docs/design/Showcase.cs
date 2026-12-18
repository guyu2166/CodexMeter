using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using LocalQuota;

// Build alongside source/*.cs with the two portrait resources and /main:Showcase.
// Run from the repository root, optionally passing a destination PNG path.
internal static class Showcase
{
    const int Width = 1560, Height = 480, Center = Width / 2;
    static readonly Color Mint = Themes.Hue(0, false);

    static void Halo(Graphics g, float cx, float cy, float rx, float ry, Color color)
    {
        using (var ellipse = new GraphicsPath())
        {
            ellipse.AddEllipse(cx - rx, cy - ry, 2 * rx, 2 * ry);
            using (var brush = new PathGradientBrush(ellipse))
            {
                brush.CenterColor = color;
                brush.SurroundColors = new[] { Color.FromArgb(0, color) };
                brush.SetSigmaBellShape(1f);
                g.FillPath(brush, ellipse);
            }
        }
    }

    static void Spark(Graphics g, float x, float y, float radius)
    {
        float s = radius * .22f;
        using (var light = new SolidBrush(Color.FromArgb(190, 190, 250, 239)))
            g.FillPolygon(light, new[] {
                new PointF(x, y-radius), new PointF(x+s, y-s),
                new PointF(x+radius*.79f, y), new PointF(x+s, y+s),
                new PointF(x, y+radius), new PointF(x-s, y+s),
                new PointF(x-radius*.79f, y), new PointF(x-s, y-s)
            });
    }

    static void Background(Graphics g)
    {
        var bounds = new Rectangle(0, 0, Width, Height);
        using (var fill = new LinearGradientBrush(bounds, Themes.RGB(0x0b1724), Themes.RGB(0x08111c), 90f))
            g.FillRectangle(fill, bounds);
        Halo(g, 180, 284, 460, 396, Color.FromArgb(96, 39, 137, 182));
        Halo(g, Width - 180, 284, 460, 396, Color.FromArgb(96, 26, 149, 133));
        Halo(g, Center, 28, 590, 350, Color.FromArgb(44, 32, 169, 143));

        // A short scale above the wordmark echoes the name 刻度.
        for (int i = -12; i <= 12; i++)
        {
            float length = i == 0 ? 20 : i % 4 == 0 ? 12 : 5;
            using (var pen = new Pen(Color.FromArgb(220 - 13 * Math.Abs(i), Mint), i == 0 ? 3f : 2f))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                g.DrawLine(pen, Center + i * 11, 62, Center + i * 11, 62 - length);
            }
        }

        Spark(g, 49, 72, 8);
        Spark(g, 275, 103, 12);
        Spark(g, 342, 58, 5);
        Spark(g, 1207, 117, 9);
        Spark(g, 1317, 64, 12);
        Spark(g, 1501, 48, 5);
        using (var dot = new SolidBrush(Color.FromArgb(120, 156, 227, 229)))
        {
            var stars = new Random(212);
            for (int i = 0; i < 44; i++)
            {
                int x = stars.Next(14, 414);
                if (i % 2 != 0) x = Width - x;
                int r = stars.Next(2, 5);
                g.FillEllipse(dot, x, stars.Next(15, 255), r, r);
            }
        }
    }

    static GraphicsPath Glyphs(string text, string family, FontStyle style, float size)
    {
        var outline = new GraphicsPath();
        using (var font = new FontFamily(family))
        using (var format = StringFormat.GenericTypographic)
            outline.AddString(text, font, (int)style, size, PointF.Empty, format);
        return outline;
    }

    static void Lettering(Graphics g, GraphicsPath text, float centerX, float centerY, Color ink)
    {
        var box = text.GetBounds();
        using (var offset = new Matrix())
        using (var brush = new SolidBrush(ink))
        {
            offset.Translate(centerX - box.Left - box.Width / 2, centerY - box.Top - box.Height / 2);
            text.Transform(offset);
            g.FillPath(brush, text);
        }
    }

    static void Title(Graphics g)
    {
        using (var cn = Glyphs("刻度", "Microsoft YaHei UI", FontStyle.Bold, 82))
        using (var en = Glyphs("CodexMeter", "Segoe UI", FontStyle.Bold, 90))
        using (var dot = new SolidBrush(Mint))
        {
            float a = cn.GetBounds().Width, b = en.GetBounds().Width;
            float middle = Center + (a - b) / 2;
            Lettering(g, cn, middle - 35 - a / 2, 137, Mint);
            g.FillEllipse(dot, middle - 7, 130, 14, 14);
            Lettering(g, en, middle + 35 + b / 2, 137, Themes.RGB(0x9df8de));
        }
        using (var caption = Glyphs("Windows 任务栏额度监控", "Microsoft YaHei UI", FontStyle.Regular, 35))
            Lettering(g, caption, Center, 224, Themes.RGB(0xd1e2eb));
    }

    static void Preview(Graphics g)
    {
        // Synthetic data only. Both countdowns stay valid regardless of the build date.
        var epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        long now = (long)(DateTime.UtcNow - epoch).TotalSeconds;
        long nextQuarter = (now / 900 + 1) * 900;
        var data = new Reading(
            new WindowQuota { Duration = 10080, Used = 24, Seconds = nextQuarter + 4 * 86400 + 3600 },
            new WindowQuota { Duration = 300, Used = 38, Seconds = nextQuarter + 2 * 3600 + 900 }
        );
        var options = new Appearance { Theme = 0, Mode = 3, Stroke = 2, Transparent = true };
        int w = options.Width(true) * 5 / 2, h = 95;
        int x = Center - w / 2, y = 297;
        var panel = new Rectangle(x - 18, y - 20, w + 36, h + 40);
        using (var shape = Themes.Frame(panel.X, panel.Y, panel.Width, panel.Height, 28))
        using (var face = new LinearGradientBrush(panel, Themes.RGB(0x182d39), Themes.RGB(0x11232e), 85f))
        using (var edge = new Pen(Color.FromArgb(105, 116, 198, 193), 2))
        {
            g.FillPath(face, shape);
            g.DrawPath(edge, shape);
        }
        // Face.Paint clears its target, so composite its transparent surface separately.
        using (var meter = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
        {
            using (var layer = Graphics.FromImage(meter))
                Face.Paint(layer, w, h, data, null, false, options);
            g.DrawImageUnscaled(meter, x, y);
        }
    }

    static void Main(string[] args)
    {
        string path = Path.GetFullPath(args.Length > 0 ? args[0] : Path.Combine("docs", "images", "cover.png"));
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using (var canvas = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb))
        {
            using (var g = Graphics.FromImage(canvas))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.CompositingQuality = CompositingQuality.HighQuality;
                Background(g);
                // Paint the outer pair first so the two inner silhouettes remain in front.
                Portrait.Paint(g, 12, 110 - 202, Height - 400, 404);
                Portrait.Paint(g, 16, 1450 - 202, Height - 400, 404);
                Portrait.Paint(g, 13, 287 - 172, Height - 340, 344);
                Portrait.Paint(g, 15, 1284 - 172, Height - 340, 344);
                Title(g);
                Preview(g);
            }
            canvas.Save(path, ImageFormat.Png);
        }
    }
}

