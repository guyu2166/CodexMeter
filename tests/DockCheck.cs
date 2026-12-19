using System;
using LocalQuota;

// Synthetic screen coordinates only. Never read or move the real taskbar.
internal static class DockCheck {
    static int checks;

    static void Check(string name, int listLeft, int listRight, int trayLeft,
                      int lastButton, int width, int gap, bool afterApps, int? expected) {
        int? actual = Shell.DockX(listLeft, listRight, trayLeft, lastButton, width, gap, afterApps);
        string label = name + (afterApps ? " (after apps)" : " (right)");
        if (actual != expected)
            throw new InvalidOperationException(String.Format("{0}: expected {1}, got {2}",
                label, expected.HasValue ? expected.Value.ToString() : "null",
                actual.HasValue ? actual.Value.ToString() : "null"));
        if (actual.HasValue) {
            // Compute bounds separately in wider arithmetic to catch a wrapped coordinate.
            long start = actual.Value, end = start + width;
            if (start < listLeft || start - gap < lastButton ||
                end + gap > listRight || end + gap > trayLeft)
                throw new InvalidOperationException(label + ": overlap or out of bounds");
        }
        ++checks;
    }

    static void Both(string name, int listLeft, int listRight, int trayLeft, int lastButton,
                     int width, int gap, int? afterApps, int? right) {
        Check(name, listLeft, listRight, trayLeft, lastButton, width, gap, true, afterApps);
        Check(name, listLeft, listRight, trayLeft, lastButton, width, gap, false, right);
    }

    static void ButtonChanges() {
        // Closing a button must move the following meter back even if the tray is unchanged.
        int[] edges = { 100, 164, 228, 292, 228, 164, 100 };
        int[] following = { 106, 170, 234, 298, 234, 170, 106 };
        for (int i = 0; i < edges.Length; ++i)
            Both("button change " + i, 100, 1700, 1640, edges[i], 268, 6, following[i], 1366);

        Both("one spare pixel", 100, 1700, 1640, 1359, 268, 6, 1365, 1366);
        Both("exact fit at tray", 100, 1700, 1640, 1360, 268, 6, 1366, 1366);
        Both("one pixel short", 100, 1700, 1640, 1361, 268, 6, null, null);
        Both("space restored after close", 100, 1700, 1640, 1297, 268, 6, 1303, 1366);
        Both("list ends before tray", 100, 1520, 1640, 640, 300, 10, 650, 1210);
        Both("exact fit at list end", 100, 1520, 1640, 1200, 300, 10, 1210, 1210);
        Both("list too short despite tray space", 100, 1520, 1640, 1201, 300, 10, null, null);
        Both("empty list with no gap", 50, 240, 280, 50, 190, 0, 50, 50);
    }

    static void VirtualDesktop() {
        Both("monitor left of primary", -1820, -220, -280, -1360, 268, 6, -1354, -554);
        Both("negative exact fit", -1820, -220, -280, -560, 268, 6, -554, -554);
        Both("negative insufficient space", -1820, -220, -280, -559, 268, 6, null, null);
        Both("negative list limit", -1820, -400, -280, -1200, 300, 10, -1190, -710);
        Both("valid coordinate minus one", -200, 700, 800, -7, 190, 6, -1, 504);
        Both("valid coordinate zero", -200, 700, 800, -6, 190, 6, 0, 504);
        Both("monitor right of primary", 2020, 3620, 3560, 2480, 268, 6, 2486, 3286);
    }

    static void InvalidGeometry() {
        Both("unknown button edge", 100, 1700, 1640, -1, 268, 6, null, null);
        Both("edge before list", 100, 1700, 1640, 99, 268, 6, null, null);
        Both("negative edge before list", -1820, -220, -280, -1821, 268, 6, null, null);
        Both("edge beyond list", 100, 1520, 1640, 1530, 268, 6, null, null);
        Both("tray before list", 100, 1700, 99, 100, 268, 6, null, null);
        Both("inverted list", 100, 99, 1640, 100, 268, 6, null, null);
        Both("zero list width", 100, 100, 1640, 100, 268, 6, null, null);
        Both("meter wider than available area", 100, 367, 1640, 100, 268, 0, null, null);
        Both("zero meter width", 100, 1700, 1640, 400, 0, 6, null, null);
        Both("negative meter width", 100, 1700, 1640, 400, -1, 6, null, null);
        Both("negative gap", 100, 1700, 1640, 400, 268, -1, null, null);
    }

    static int Main() {
        try {
            var pref=LocalQuota.Appearance.Decode("Theme=15\nStyle=1\nMotion=1\nTransparent=1\n");
            if(pref.AfterApps||!pref.Apply(61)||!LocalQuota.Appearance.Decode(pref.Encode()).AfterApps||
               !pref.Apply(60)||pref.AfterApps||pref.Theme!=(LocalQuota.AnimePack.Installed?15:0)||pref.Mode!=1||!pref.Animated||!pref.Transparent)
               throw new InvalidOperationException("Position setting did not migrate or persist");
            ButtonChanges();
            VirtualDesktop();
            InvalidGeometry();
            Console.WriteLine("Dock checks: {0} passed", checks);
            return 0;
        } catch (Exception ex) {
            Console.Error.WriteLine("DockCheck failed: " + ex.GetBaseException().Message);
            return 1;
        }
    }
}
