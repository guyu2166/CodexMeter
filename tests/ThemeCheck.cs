using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using LocalQuota;

// In-memory tests only. Do not open settings, create a window or start the CLI.
internal static class ThemeCheck {
    static int checks, renders;
    static string context = "migration";
    static void Require(bool condition, string message) {
        if (!condition) throw new InvalidOperationException(context + " / " + message);
        ++checks;
    }
    static void Options() {
        var legacy = Appearance.Decode("Transparent=1\r\nStyle=1\r\nThickness=2\r\nColor=auto\r\n");
        Require(legacy.Theme == 0 && legacy.Mode == 1 && legacy.Transparent &&
                legacy.Stroke == 2 && legacy.ColorCode == -1, "legacy settings");
        foreach (string bad in new [] { "-1", "17", "999", "999999999999", "abc", "" }) {
            var p = Appearance.Decode("Theme=" + bad + "\nStyle=2\nThickness=3\n");
            Require(p.Theme == 0 && p.Mode == 2 && p.Stroke == 3, "invalid theme " + bad);
        }
        foreach (int action in new [] { 99, 117, 999, Int32.MaxValue, -1 }) {
            var p = Appearance.Decode(legacy.Encode());
            string old = p.Encode();
            Require(!p.Apply(action) && old == p.Encode(), "invalid action " + action);
        }
        for (int id = 0; id < 17; ++id) {
            context = "settings " + id;
            var p = Appearance.Decode("Transparent=0\nStyle=2\nThickness=3\nColor=66BAFF\n");
            Require(p.Apply(100 + id) && p.Theme == id, "select");
            Require(p.Mode == 2 && p.Stroke == 3 && !p.Transparent, "preserve layout");
            var encoded = p.Encode();
            var q = Appearance.Decode(encoded);
            Require(q.Theme == id && q.Encode() == encoded && q.ColorCode == p.ColorCode, "round trip");
            Require(q.Apply(10) && q.Theme == id && q.Transparent, "toggle transparency");
            Require(q.Apply(21) && q.Theme == id && q.Ring && !q.Bar, "change progress style");
            Require(q.Apply(50) && q.Theme == 0 && q.Mode == 3 && q.Stroke == 2 &&
                    q.ColorCode == -1 && q.Transparent, "restore defaults");
        }
    }
    static Reading Sample(int used, long reset, bool two) {
        var week = new WindowQuota { Duration = 10080, Used = used, Seconds = reset };
        var shortWindow = new WindowQuota { Duration = 300, Used = 8, Seconds = reset - 86400L };
        return two ? new Reading(week, shortWindow) : new Reading(week);
    }
    // Compare real pixels, not metadata or a label inside the theme definition.
    static int[] Render(Appearance p, bool light, Reading reading, string error, out int width) {
        bool two = reading != null && reading.Rows.Length == 2;
        width = (two ? 268 : 190) - (p.Theme == 0 && !p.Ring ? 30 : 0) + (((p.Theme>=1 && p.Theme<=5) || (p.Theme>=12 && p.Theme<=16)) && p.Ring ? 32 : 0);
        const int height = 38;
        using (var image = new Bitmap(width, height, PixelFormat.Format32bppPArgb)) {
            using (var g = Graphics.FromImage(image))
                Face.Paint(g, width, height, reading, error, light, p);
            ++renders;
            var pixels = new int[width * height];
            var area = new Rectangle(0, 0, width, height);
            var map = image.LockBits(area, ImageLockMode.ReadOnly, image.PixelFormat);
            try {
                for (int y = 0; y < height; ++y)
                    Marshal.Copy(IntPtr.Add(map.Scan0, y * map.Stride), pixels, y * width, width);
            } finally { image.UnlockBits(map); }
            int left = 0, top = 0, bottom = 0;
            var shades = new HashSet<int>();
            for (int i = 0; i < pixels.Length; ++i) {
                int x = i % width, y = i / width, c = pixels[i];
                if ((uint)c >> 24 < 96) continue;
                if (x >= 4 && x < 34 && y >= 3 && y < 35) {
                    ++left; shades.Add(c);
                }
                if (x >= 42 && x < width - 6) {
                    if (y > 2 && y < 17) ++top;
                    if (y >= 19 && y < 34) ++bottom;
                }
            }
            Require(top > 20 && bottom > 20, "empty label or reset row");
            if (p.Theme != 0 || p.Ring)
                Require(left > 30 && shades.Count >= 4, "missing theme emblem");
            return pixels;
        }
    }
    static string Digest(int[] frame) {
        byte[] data = new byte[frame.Length * 4];
        Buffer.BlockCopy(frame, 0, data, 0, data.Length);
        using (var hash = SHA256.Create()) return Convert.ToBase64String(hash.ComputeHash(data));
    }
    static int Changed(int[] before, int[] after, int width, int l, int t, int r, int b) {
        int count = 0;
        for (int y = t; y < b; ++y) for (int x = l; x < r; ++x) {
            int i = y * width + x;
            if (before[i] != after[i]) ++count;
        }
        return count;
    }
    static void GraphicsChecks() {
        const long future = 2417447000L;
        var single = Sample(35, future, false);
        var pair = Sample(35, future, true);
        var shortOnly = new Reading(new WindowQuota { Duration = 300, Used = 35, Seconds = future });
        foreach (bool transparent in new [] { true, false })
        foreach (bool light in new [] { false, true })
        for (int mode = 0; mode <= 3; ++mode) {
            var signatures = new HashSet<string>();
            for (int id = 0; id < 17; ++id) {
                context = String.Format(CultureInfo.InvariantCulture,
                    "theme={0} transparent={1} light={2} style={3}", id, transparent, light, mode);
                var p = new Appearance { Theme = id, Transparent = transparent, Mode = mode };
                int width, w;
                var frame = Render(p, light, single, null, out width);
                Require(signatures.Add(Digest(frame)), "duplicate theme rendering");
                var changed = Render(p, light, Sample(52, future, false), null, out w);
                Require(width == w && Changed(frame, changed, width, width - 53, 1, width - 2, 19) > 6,
                        "percentage did not update");
                changed = Render(p, light, Sample(35, future + 90060L, false), null, out w);
                Require(width == w && Changed(frame, changed, width, width - 150, 18, width - 69, 35) > 6,
                        "reset time did not update");
                var fiveOnly = Render(p, light, shortOnly, null, out w);
                Require(w == width && p.Width(false)==width && Changed(frame,fiveOnly,w,w-109,0,w-67,19)>6, "5h only label or width");
                var both = Render(p, light, pair, null, out w);
                Require(w == p.Width(true), "dual width differs from layout");
                Require(w > width && both.Length == w * 38, "two-window layout");
                var waiting = Render(p, light, null, null, out w);
                Require(w == width && Changed(frame, waiting, width, 40, 1, width - 2, 35) > 16, "loading state");
                var stale = Render(p, light, single, "offline", out w);
                Require(Changed(frame, stale, width, 40, 1, width - 2, 35) > 6, "stale state");
            }
        }
    }
    static int Main() {
        try {
            Options();
            GraphicsChecks();
            Console.WriteLine("ThemeCheck: {0} checks passed, {1} frames rendered.", checks, renders);
            return 0;
        } catch (Exception ex) {
            Console.Error.WriteLine("ThemeCheck failed: " + ex.Message);
            return 1;
        }
    }
}
