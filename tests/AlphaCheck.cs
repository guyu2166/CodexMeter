using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using LocalQuota;

// Offline only. Render the real taskbar and portrait painters into memory.
internal static class AlphaCheck {
    const int H = 38;
    static readonly int[] PortraitIds = AnimePack.Installed
        ? new[] { 21, 22, 1, 2, 3, 4, 5, 12, 13, 14, 15, 16 } : new[] { 21, 22 };
    static readonly bool[] Both = { false, true };
    static string context = "theme list";
    static int faces, backgrounds;
    static double leastBlank = 1;

    static void Require(bool condition, string message) {
        if (!condition) throw new InvalidOperationException(message);
    }

    // Read the actual premultiplied bytes used by Surface.Present, including alpha=1.
    static int[] Pixels(Bitmap image, int width) {
        var rect = new Rectangle(0, 0, width, image.Height);
        BitmapData bits = image.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try {
            int[] result = new int[width * image.Height];
            for (int y = 0; y < image.Height; ++y)
                Marshal.Copy(IntPtr.Add(bits.Scan0, y * bits.Stride), result, y * width, width);
            return result;
        } finally { image.UnlockBits(bits); }
    }

    static void CheckBackdrop(Appearance style, int w, bool light) {
        using (var image = new Bitmap(w, H, PixelFormat.Format32bppPArgb)) {
            // A nonempty sentinel catches a clear as well as a new translucent layer.
            using (Graphics g = Graphics.FromImage(image)) {
                g.Clear(Color.FromArgb(style.Transparent ? 117 : 255, 75, 23, 101));
                g.FillRectangle(Brushes.LimeGreen, w / 3, 2, w / 3, H - 4);
            }
            int[] before = Pixels(image, w);
            using (Graphics g = Graphics.FromImage(image))
                Themes.Backdrop(g, w, H, style.Theme, light, style.Transparent, 1f);
            int[] after = Pixels(image, w);
            int changed = 0;
            for (int i = 0; i < after.Length; ++i) {
                if (after[i] != before[i]) ++changed;
                if (!style.Transparent && (after[i] >> 24) != -1)
                    throw new InvalidOperationException("nonopaque backdrop at pixel " + i);
            }
            if (style.Transparent) Require(changed == 0, "transparent backdrop changed " + changed + " pixels");
            // Theme 0 uses the solid base painted by Face.Paint.
            else if (style.Theme != 0) Require(changed > 0, "missing opaque theme backdrop");
            ++backgrounds;
        }
    }

    static void CheckFace(Appearance style, int w, bool light, Reading data) {
        using (var image = new Bitmap(w, H, PixelFormat.Format32bppPArgb)) {
            using (Graphics g = Graphics.FromImage(image))
                Face.Paint(g, w, H, data, null, light, style);
            int[] pixels = Pixels(image, w);
            int blank = 0, ink = 0;
            for (int i = 0; i < pixels.Length; ++i) {
                int a = (pixels[i] >> 24) & 255;
                if (a == 0) throw new InvalidOperationException("click-through hole at pixel " + i);
                if (!style.Transparent && a != 255)
                    throw new InvalidOperationException("nonopaque face at pixel " + i + ", alpha=" + a);
                if (a == 1) ++blank;
                if (a >= 128) ++ink;
            }
            if (style.Transparent) {
                Require(pixels[pixels.Length - 1] == 0x01000000, "empty corner should retain alpha=1");
                double fraction = (double)blank / pixels.Length;
                leastBlank = Math.Min(leastBlank, fraction);
                Require(fraction > 0.5, "only " + fraction.ToString("P2") + " empty pixels at alpha=1");
                Require(ink >= 100, "no substantial foreground");
            }
            ++faces;
        }
    }

    // At taskbar size, inspect the actual icon area, excluding labels, rings and bars.
    // At gallery size, inspect the artwork alone so theme decorations cannot fake a difference.
    static int[] PortraitPixels(int theme, int size, Reading data) {
        var p = new Appearance { Theme = theme, Transparent = true, Animated = false, Mode = 0 };
        int width = size == H ? p.Width(false) : size;
        using (var b = new Bitmap(width, size, PixelFormat.Format32bppPArgb)) {
            using (var g = Graphics.FromImage(b)) {
                if (size == H) Face.Paint(g, width, H, data, null, false, p);
                else Portrait.Paint(g, theme, 0, 0, size);
            }
            return Pixels(b, size);
        }
    }

    // Composite over mid-gray before measuring visible channel differences.
    static bool Different(int a, int b) {
        int correction = (((b >> 24) & 255) - ((a >> 24) & 255)) / 2;
        for (int shift = 0; shift < 24; shift += 8)
            if (Math.Abs(((a >> shift) & 255) - ((b >> shift) & 255) + correction) >= 32) return true;
        return false;
    }

    static void CheckPortraits(Reading sample, int size) {
        var pictures = new int[PortraitIds.Length][];
        int pairs = 0, minDelta = size * size;
        for (int i = 0; i < PortraitIds.Length; ++i) {
            context = "portrait " + PortraitIds[i] + " size=" + size;
            var a = pictures[i] = PortraitPixels(PortraitIds[i], size, sample);
            int visible = 0;
            foreach (int pixel in a) if (((pixel >> 24) & 255) >= 128) ++visible;
            Require(visible >= a.Length / 10, "portrait missing or too small");
            for (int j = 0; j < i; ++j) {
                int delta = 0;
                for (int k = 0; k < a.Length; ++k)
                    if (Different(a[k], pictures[j][k])) ++delta;
                Require(delta * 20 >= a.Length, "too similar to portrait " + PortraitIds[j] + ", delta=" + delta);
                minDelta = Math.Min(minDelta, delta);
                ++pairs;
            }
        }
        Console.WriteLine("Portraits at {0}px: {1} pairs, minimum visible difference {2:P2}",
                          size, pairs, (double)minDelta / (size * size));
    }

    [STAThread] static int Main() {
        try {
            Require(Themes.Order.Length == (AnimePack.Installed ? 23 : 13), "available theme count");
            var week = new WindowQuota { Duration = 10080, Used = 35, Seconds = 4102444800L };
            var shortWindow = new WindowQuota { Duration = 300, Used = 82, Seconds = 4102441200L };
            var samples = new[] { new Reading(week), new Reading(week, shortWindow) };
            foreach (int id in Themes.Order) {
                context = "theme " + id;
                var p = new Appearance { Animated = false };
                Require(p.Apply(100 + id) && p.Theme == id, "cannot select theme");
                Require(p.HasPortrait == (Array.IndexOf(PortraitIds, id) >= 0), "wrong portrait mapping");
                foreach (bool alpha in Both)
                foreach (bool light in Both)
                foreach (Reading sample in samples)
                for (int mode = 0; mode < 4; ++mode) {
                    p.Transparent = alpha;
                    p.Mode = mode;
                    context = String.Format("theme={0} transparent={1} light={2} rows={3} mode={4}",
                                            id, alpha, light, sample.Rows.Length, mode);
                    int width = p.Width(sample.Rows.Length == 2);
                    CheckBackdrop(p, width, light);
                    CheckFace(p, width, light, sample);
                }
            }
            CheckPortraits(samples[0], H);
            CheckPortraits(samples[0], 248);
            Console.WriteLine("Alpha checks passed: {0} backdrops, {1} faces, minimum alpha=1 area {2:P2}",
                              backgrounds, faces, leastBlank);
            return 0;
        } catch (Exception ex) {
            Console.Error.WriteLine("AlphaCheck failed in {0}: {1}", context, ex.GetBaseException().Message);
            return 1;
        }
    }
}
