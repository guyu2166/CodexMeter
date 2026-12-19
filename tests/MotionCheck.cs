using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using LocalQuota;

// Offline checks. No settings file, account, timers, shell attachment or live menu.
internal static class MotionCheck {
    const int Height = 38;
    static int checks, renders;
    static string context = "settings";
    static void Require(bool condition, string message) {
        if (!condition) throw new InvalidOperationException(context + ": " + message);
        ++checks;
    }
    static bool Encodes(Appearance p, bool expected) {
        var fields = p.Encode().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        return Array.IndexOf(fields, expected ? "Motion=1" : "Motion=0") >= 0 &&
               Array.IndexOf(fields, expected ? "Motion=0" : "Motion=1") < 0;
    }
    static void Options() {
        var defaults = new Appearance();
        Require(!defaults.Animated && Encodes(defaults, false), "default off");
        var old = Appearance.Decode("Theme=8\nTransparent=1\nStyle=1\nThickness=3\nColor=66BAFF\n");
        Require(!old.Animated && old.Theme == 8 && old.Transparent && old.Ring && !old.Bar &&
                old.Stroke == 3 && old.ColorCode == 0x66BAFF, "migration");
        string before = old.Encode();
        Require(old.Apply(11) && old.Animated && Encodes(old, true), "toggle on");
        var restored = Appearance.Decode(old.Encode());
        Require(restored.Animated && restored.Encode() == old.Encode(), "round trip");
        Require(old.Apply(11) && !old.Animated && old.Encode() == before, "toggle off preserves settings");
        Require(restored.Apply(50) && !restored.Animated && restored.Encode() == defaults.Encode(), "reset");
        Require(Appearance.Decode("Motion=1\n").Animated, "decode one");
        Require(!Appearance.Decode("Motion=0\n").Animated, "decode zero");
        foreach (string s in new[] { "2", "-1", "", "invalid" })
            Require(!Appearance.Decode("Motion=" + s + "\n").Animated, "bad value " + s);
    }
    [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll")] static extern bool DestroyMenu(IntPtr menu);
    [DllImport("user32.dll")] static extern uint GetMenuState(IntPtr menu, uint id, uint flags);
    static void Menu() {
        context = "off-screen menu";
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var host = (Manager)FormatterServices.GetUninitializedObject(typeof(Manager));
        var options = new Appearance();
        typeof(Manager).GetField("pref", flags).SetValue(host, options);
        var builder = typeof(Manager).GetMethod("StyleMenu", flags);
        foreach (bool active in new [] {false, true, false}) {
            options.Animated = active;
            var h = CreatePopupMenu();
            Require(h != IntPtr.Zero, "allocate");
            try {
                builder.Invoke(host, new object[] { h });
                uint state = GetMenuState(h, 11, 0);
                Require(state != UInt32.MaxValue && (state & 3) == 0, "item 11 present and enabled");
                Require(((state & 8) != 0) == active, "item 11 checked state");
            } finally { DestroyMenu(h); }
        }
    }
    static byte[] Render(Appearance pref, bool light, Reading sample, float phase) {
        int w = pref.Width(sample.Rows.Length == 2);
        using (var image = new Bitmap(w, Height, PixelFormat.Format32bppPArgb)) {
            using (Graphics g = Graphics.FromImage(image))
                Face.Paint(g, w, Height, sample, null, light, pref, phase);
            var rect = new Rectangle(0, 0, w, Height);
            var pixels = image.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try {
                var bytes = new byte[4 * w * Height];
                for (int row = 0; row < Height; ++row)
                    Marshal.Copy(IntPtr.Add(pixels.Scan0, row * pixels.Stride), bytes, row * 4 * w, 4 * w);
                ++renders;
                return bytes;
            } finally { image.UnlockBits(pixels); }
        }
    }
    static bool Same(byte[] a, byte[] b) {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; ++i) if (a[i] != b[i]) return false;
        return true;
    }
    // Composite premultiplied pixels over a neutral taskbar before comparing.
    // A one-level alpha roundoff or transparent RGB noise must not count as motion.
    static int VisibleDelta(byte[] a, byte[] b, bool light) {
        int count = 0, bg = light ? 237 : 34;
        for (int i = 0; i < a.Length; i += 4) {
            int x = ((255 - a[i + 3]) * bg + 127) / 255;
            int y = ((255 - b[i + 3]) * bg + 127) / 255;
            for (int c = i; c < i + 3; ++c) {
                if (Math.Abs((a[c] + x) - (b[c] + y)) >= 8) { ++count; break; }
            }
        }
        return count;
    }
    static void Frames() {
        Require(Themes.Order.Length == (AnimePack.Installed ? 23 : 13), "available theme count");
        var sample = new Reading(new WindowQuota { Duration = 10080, Used = 35, Seconds = 4102444800L });
        float[] phases = { 0.13f, 0.25f, 0.47f, 0.72f, 0.91f };
        int cases = 0, min = Int32.MaxValue;
        foreach (int id in Themes.Order)
            foreach (bool transparent in new[] { true, false })
                foreach (bool light in new[] { true, false }) {
                    context = "theme " + id + " transparent=" + transparent + " light=" + light;
                    var pref = new Appearance { Theme = id, Transparent = transparent, Mode = 3 };
                    var still = Render(pref, light, sample, 0);
                    foreach (float phase in phases)
                        Require(Same(still, Render(pref, light, sample, phase)), "motion off changed at " + phase);
                    Require(pref.Apply(11) && pref.Animated, "enable");
                    var initial = Render(pref, light, sample, 0);
                    int changed = 0;
                    foreach (float phase in phases)
                        changed = Math.Max(changed, VisibleDelta(initial, Render(pref, light, sample, phase), light));
                    Require(changed >= 4, "not enough visible variation, changed pixels=" + changed);
                    min = Math.Min(min, changed);
                    Require(pref.Apply(11) && !pref.Animated &&
                            Same(still, Render(pref, light, sample, 0.47f)), "disable restores static output");
                    ++cases;
                }
        Console.WriteLine("Motion matrix: {0} cases, {1} renders, smallest peak visible pixel delta {2}", cases, renders, min);
    }
    [STAThread] static int Main() {
        try {
            Options();
            Menu();
            Frames();
            Console.WriteLine("Motion checks: {0} passed", checks);
            return 0;
        } catch (Exception ex) {
            Console.Error.WriteLine("MotionCheck failed in {0}: {1}", context, ex.GetBaseException().Message);
            return 1;
        }
    }
}
