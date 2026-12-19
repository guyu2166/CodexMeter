using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace LocalQuota {
// A stateless background layer. The caller owns the frame clock, surface and foreground.
internal static class Motion {
    static float Cycle(float p) { return p - (float)Math.Floor(p); }
    static float Wave(float p) { return (float)Math.Sin(p * Math.PI * 2); }
    static float Fade(float p) { return .5f - .5f * Wave(p + .25f); }
    static Color Tint(int rgb, Color hint) {
        return Color.FromArgb((7 * (rgb >> 16) + hint.R) / 8,
                              (7 * ((rgb >> 8) & 255) + hint.G) / 8,
                              (7 * (rgb & 255) + hint.B) / 8);
    }
    static Color Alpha(Color c, float value) {
        return Color.FromArgb(Math.Max(0, Math.Min(255, (int)value)), c);
    }
    static void Dot(Graphics g, SolidBrush brush, Color c, float x, float y, float radius) {
        brush.Color = c;
        g.FillEllipse(brush, x - radius, y - radius, radius * 2, radius * 2);
    }
    static void Glint(Graphics g, SolidBrush brush, Color c, float x, float y, float r) {
        Dot(g, brush, Alpha(c, c.A * .17f), x, y, r);
        Dot(g, brush, c, x, y, r * .32f);
    }
    static void Diamond(Graphics g, Pen pen, float x, float y, float r) {
        g.DrawLine(pen, x - r, y, x, y - r);
        g.DrawLine(pen, x, y - r, x + r, y);
        g.DrawLine(pen, x + r, y, x, y + r);
        g.DrawLine(pen, x, y + r, x - r, y);
    }
    static void EdgeLight(Graphics g, Pen pen, SolidBrush brush, Color c,
                          float x, float y, float length, float alpha) {
        for (int i = 0; i < 8; i++) {
            pen.Color = Alpha(c, alpha * (8 - i) * (8 - i) / 75f);
            g.DrawLine(pen, x - length * i / 8, y, x - length * (i + 1) / 8, y);
        }
        Glint(g, brush, Alpha(c, alpha), x, y, 2.9f);
    }

    // Four tapered rays. No backdrop; the caller controls the taskbar surface.
    static void Spark(Graphics g, Pen pen, SolidBrush brush, Color c,
                      float x, float y, float radius, float strength, float turn) {
        float dx = Wave(turn + .25f) * radius, dy = Wave(turn) * radius;
        pen.Width = .9f;
        pen.Color = Alpha(c, strength * .79f);
        g.DrawLine(pen, x - dx, y - dy, x + dx, y + dy);
        g.DrawLine(pen, x - dy * .77f, y + dx * .77f, x + dy * .77f, y - dx * .77f);
        Glint(g, brush, Alpha(c, strength), x, y, radius * .71f);
    }

    internal static void Draw(Graphics g, int theme, float w, float h, float phase,
                              Color a, Color b, bool transparent) {
        if (g == null || w < 1 || h < 1 || theme < 0 || theme >= Themes.Names.Length ||
            float.IsNaN(phase) || float.IsInfinity(phase)) return;
        var state = g.Save();
        try {
            g.SetClip(new RectangleF(0, 0, w, h), CombineMode.Intersect);
            float k = h / 38f;
            g.ScaleTransform(k, k);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.CompositingMode = CompositingMode.SourceOver;
            float width = w / k, t = Cycle(phase);
            float opacity = transparent ? .79f : 1f;
            using (var pen = new Pen(Color.White, 1f))
            using (var brush = new SolidBrush(Color.White)) {
                switch (theme) {
                    case 0: { // Mint comet and a shorter returning glint.
                        Color mint = Tint(0x72ffdb, a);
                        EdgeLight(g, pen, brush, mint, -4 + (width + 43) * t, 1.8f, 36, 192 * opacity);
                        EdgeLight(g, pen, brush, Tint(0xb0e8ff, b),
                            width + 4 - (width + 30) * Cycle(t + .37f), 36, -22, 119 * opacity);
                        break;
                    }
                    case 1: { // Slanted crimson reflections.
                        Color red = Tint(0xff354e, a);
                        for (int i = 0; i < 4; i++) {
                            float p = Cycle(t + i * .25f), x = -35 + (width + 54) * p;
                            float f = opacity * Fade(p);
                            pen.Width = 5; pen.Color = Alpha(red, 40 * f);
                            g.DrawLine(pen, x, 40, x + 26, -2);
                            pen.Width = 1.25f; pen.Color = Alpha(red, 132 * f);
                            g.DrawLine(pen, x + 17, 8, x + 23, -2);
                            g.DrawLine(pen, x - 6, 40, x + 1, 29);
                            pen.Color = Alpha(Tint(0xffbaa0, b), 139 * f);
                            g.DrawLine(pen, x + 27, 4, x + 31, -2);
                        }
                        break;
                    }
                    case 2: { // Rose-gold dust. Each particle fades at its wrap point.
                        Color rose = Tint(0xff8fa7, a), gold = Tint(0xffdf91, b);
                        for (int i = 0; i < 16; i++) {
                            float p = Cycle(t + i * .381966f);
                            float x = 3 + (width - 6) * Cycle(i * .6937f) + 4 * Wave(p + i * .19f);
                            float y = 38 - p * 38;
                            float f = opacity * Fade(p) * (.48f + .52f * Fade(2 * p + i * .11f));
                            Color c = i % 3 == 0 ? rose : gold;
                            Glint(g, brush, Alpha(c, 214 * f), x, y, 1.8f + i % 3 * .7f);
                            if (i % 4 == 0) {
                                pen.Color = Alpha(c, 139 * f);
                                g.DrawLine(pen, x, y - 3.5f, x, y + 3.5f);
                                g.DrawLine(pen, x - 2.6f, y, x + 2.6f, y);
                            }
                        }
                        break;
                    }
                    case 3: { // Five-petal violet blossoms bob along alternating edges.
                        Color lilac = Tint(0xc49eff, a), ice = Tint(0x91daff, b);
                        for (int i = 0; i < 5; i++) {
                            float p = Cycle(t + .2f * i);
                            float x = -8 + (width + 16) * p;
                            float y = (i % 2 == 0 ? 4 : 33.5f) + 2 * Wave(p * 2 + i * .16f);
                            float f = opacity * (.58f + .42f * Fade(p * 3));
                            float r = 2.3f + .45f * (i % 3);
                            for (int j = 0; j < 5; j++) {
                                float ang = p + .2f * j;
                                Dot(g, brush, Alpha(i % 2 == 0 ? lilac : ice, 128 * f),
                                    x + r * Wave(ang), y + r * Wave(ang + .25f), r * .59f);
                            }
                            Dot(g, brush, Alpha(Color.White, 199 * f), x, y, 1);
                        }
                        break;
                    }
                    case 4: { // Counter-moving chains of cut emeralds.
                        Color jade = Tint(0x56fbb8, a), pearl = Tint(0xc1ffde, b);
                        for (int i = 0; i < 8; i++) {
                            float p = Cycle(t + i * .125f), x = -9 + (width + 18) * p;
                            float f = opacity * (.45f + .55f * Fade(p * 3));
                            bool high = (i & 1) == 0;
                            if (!high) x = width - x;
                            float y = high ? 4.7f : 33.1f;
                            pen.Color = Alpha(jade, 165 * f);
                            Diamond(g, pen, x, y, 3.8f);
                            Dot(g, brush, Alpha(pearl, 208 * f), x, y, 1.1f);
                            pen.Color = Alpha(jade, 85 * f);
                            Diamond(g, pen, x - 9, y, 1.6f);
                        }
                        break;
                    }
                    case 5: { // Three windswept turquoise ribbons.
                        for (int i = 0; i < 3; ++i) {
                            float p = Cycle(t + i * .3333333f), x = -87 + p * (width + 97);
                            float y = i == 1 ? 5.5f : 33;
                            float offset = (i == 1 ? 1 : -1) * (3 + 4 * Fade(p));
                            var tint = Tint(i == 1 ? 0xc8fff7 : 0x49f7f2, a);
                            pen.Color = Alpha(tint, 130 * opacity);
                            g.DrawBezier(pen, x, y, x + 32, y + offset * 1.8f,
                                         x + 49, y - offset, x + 78, y);
                            pen.Color = Alpha(tint, 75 * opacity);
                            g.DrawBezier(pen, x + 18, y + offset, x + 40, y + offset,
                                         x + 46, y - offset * .3f, x + 64, y + offset * .6f);
                            Glint(g, brush, Alpha(tint, 190 * opacity), x + 78, y, 2.2f);
                        }
                        break;
                    }
                    case 6: { // Curved, moving specular reflection on clear glass.
                        float x = (width + 97) * t - 49;
                        Color frost = Tint(0xe4faff, b);
                        for (int i = -3; i <= 3; ++i) {
                            float u = x + 4 * i;
                            pen.Width = 4.2f;
                            pen.Color = Alpha(frost, (34 - 9 * Math.Abs(i)) * opacity);
                            g.DrawBezier(pen, u + 17, -3, u - 1, 7, u + 9, 26, u - 15, 41);
                        }
                        pen.Width = 1;
                        pen.Color = Alpha(Color.White, 164 * opacity);
                        g.DrawBezier(pen, x - 17, 2.2f, x - 8, 1, x + 20, 1, x + 32, 3.2f);
                        EdgeLight(g, pen, brush, frost, x + 7, 35.5f, 37, 184 * opacity);
                        break;
                    }
                    case 7: { // Liquid lenses with split lilac and cyan highlights.
                        Color sky = Tint(0x80e7ff, a), iris = Tint(0xf0a7ff, b);
                        for (int i = 0; i < 5; ++i) {
                            float p = Cycle(t + i * .2f), x = width + 17 - p * (width + 34);
                            float y = ((i & 1) == 0 ? 1 : 37) + 2.5f * Wave(2 * p);
                            float r = 5 + 4 * Fade(2 * p + .3f * i);
                            Dot(g, brush, Alpha(iris, 27 * opacity), x, y, r);
                            pen.Color = Alpha(sky, 132 * opacity);
                            g.DrawArc(pen, x - r, y - r, r * 2, r * 2, 15, 123);
                            pen.Color = Alpha(iris, 145 * opacity);
                            g.DrawArc(pen, x - r, y - r, r * 2, r * 2, 180, 130);
                            Glint(g, brush, Alpha(Color.White, 181 * opacity),
                                  x - .45f * r, y + (y > 19 ? -.54f : .54f) * r, 2.2f);
                        }
                        break;
                    }
                    case 8: { // Mechanical edge indicators pulse in sequence.
                        Color amber = Tint(0xffae32, a), steel = Tint(0xd0deef, b);
                        pen.Width = 1.65f;
                        for (int i = 0; i < 9; ++i) {
                            float u = Fade(t - i / 11f), f = opacity * (32 + 202 * u * u * u);
                            float x = 4.5f + 5.4f * i;
                            pen.Color = Alpha(amber, f);
                            g.DrawLine(pen, x, 6, x + 3, 1.5f);
                            pen.Color = Alpha(i < 3 ? steel : amber, f * .82f);
                            g.DrawLine(pen, width - x, 31, width - x - 3, 35.5f);
                        }
                        pen.Width = 1;
                        EdgeLight(g, pen, brush, amber, 56 + (width - 62) * t, 2, 22,
                                  177 * opacity * Fade(t));
                        break;
                    }
                    case 9: { // Traveling nodes along a pair of stepped circuit traces.
                        Color electric = Tint(0x62cfff, a), aqua = Tint(0x63ffe3, b);
                        for (int lane = 0; lane < 2; lane++) {
                            float y = lane == 0 ? 2 : 35, shift = lane == 0 ? 4 : -4;
                            float bend = width * (lane == 0 ? .63f : .28f);
                            var c = lane == 0 ? electric : aqua;
                            pen.Color = Alpha(c, 61 * opacity);
                            g.DrawLine(pen, 4, y, bend, y);
                            g.DrawLine(pen, bend, y, bend + 5, y + shift);
                            g.DrawLine(pen, bend + 5, y + shift, width - 4, y + shift);
                            for (int i = 0; i < 2; ++i) {
                                float x = -5 + (width + 10) * Cycle((lane == 0 ? t : -t) + .5f * i);
                                float v = y + shift * Math.Max(0, Math.Min(1, (x - bend) / 5));
                                Glint(g, brush, Alpha(c, 228 * opacity), x, v, 3.9f);
                            }
                        }
                        break;
                    }
                    case 10: { // Thin drifting wash, with a few vermilion flecks.
                        Color ink = Tint(0x43646c, b), mist = Tint(0xf8f6e0, a);
                        for (int i = 0; i < 3; i++) {
                            float x = -101 + (width + 113) * Cycle(t + i / 3f);
                            float y = 32 + 2.2f * Wave(t + i / 3f);
                            for (int j = 0; j < 3; ++j) {
                                pen.Width = 4 - j * 1.4f;
                                pen.Color = Alpha(j == 1 ? ink : mist, opacity * (40 + 14 * j));
                                g.DrawBezier(pen, x, y + j, x + 27, y - 6 + j, x + 54, y + 4,
                                             x + 94 - j * 6, y - 3);
                            }
                            brush.Color = Alpha(Color.FromArgb(231, 97, 77), 177 * opacity);
                            g.FillEllipse(brush, x + 37, 3 + 2.4f * Wave(t + i / 3f), 4.2f, 1.9f);
                        }
                        break;
                    }
                    case 11: { // A folded aurora. Soft strokes stay near the upper edge.
                        Color green = Tint(0x52ffd7, a), violet = Tint(0xc095ff, b);
                        for (int i = 0; i < 3; ++i) {
                            float p = t + .095f * i;
                            float x = width * (.49f + .29f * Wave(p));
                            float y = 7 + 7 * Wave(2 * p);
                            Color c = i == 0 ? green : i == 1 ? Tint(0x4dcfff, a) : violet;
                            for (int j = 0; j < 3; j++) {
                                pen.Width = 7.5f - 3.2f * j;
                                pen.Color = Alpha(c, opacity * (j == 2 ? 99 : 25));
                                g.DrawBezier(pen, -5, 2 + 3 * i, x - 24, y + 6, x + 21,
                                             7 - y, width + 5, 5 + 3 * Wave(p));
                            }
                        }
                        break;
                    }
                    case 12: { // Gold pinpricks, with a slender crescent near the top edge.
                        Color gold = Tint(0xffcc5e, a), pearl = Tint(0xfff1b8, b);
                        for (int i = 0; i < 11; ++i) {
                            float p = t + i * .382f;
                            float x = 6 + (width - 12) * Cycle(i * .618034f) + 2 * Wave(p);
                            float y = ((i & 1) == 0 ? 4.4f : 33.2f) + 2 * Wave(p + .19f);
                            float glow = Fade(2 * t + .37f * i);
                            float f = opacity * (53 + 171 * glow);
                            if (i % 3 == 0)
                                Spark(g, pen, brush, pearl, x, y, 1.9f + 1.4f * glow, f, .06f * Wave(p));
                            else
                                Dot(g, brush, Alpha(gold, f), x, y, .58f + .48f * glow);
                        }
                        float moon = .27f * width + 3 * Wave(t);
                        pen.Color = Alpha(gold, opacity * (128 + 77 * Fade(t)));
                        pen.Width = 1.3f;
                        g.DrawArc(pen, moon - 3.2f, 1.6f, 6.4f, 6.4f, 38 + 12 * Wave(t), 205);
                        break;
                    }
                    case 13: { // Short ice-blue facets slide in opposing lanes.
                        Color ice = Tint(0x9feaff, a), frost = Tint(0xe5faff, b);
                        pen.Width = .9f;
                        for (int i = 0; i < 4; ++i) {
                            bool upper = (i & 1) == 0;
                            float p = Cycle(t + .25f * i);
                            float x = -42 + p * (width + 84);
                            float s = upper ? 1 : -1;
                            float y = upper ? 2.3f : 35.2f;
                            if (!upper) x = width - x;
                            float f = opacity * (.6f + .4f * Fade(2 * p));
                            pen.Color = Alpha(ice, 151 * f);
                            g.DrawLine(pen, x - 29 * s, y, x, y);
                            g.DrawLine(pen, x, y, x + 4 * s, y + 3 * s);
                            pen.Color = Alpha(frost, 113 * f);
                            g.DrawLine(pen, x - 10 * s, y + 2.6f * s, x - 24 * s, y + 2.6f * s);
                            Glint(g, brush, Alpha(frost, 214 * f), x, y, 2.4f);
                        }
                        break;
                    }
                    case 14: { // Pink floating stars fade before wrapping from top to bottom.
                        Color pink = Tint(0xff80bd, a), blush = Tint(0xffc9e5, b);
                        for (int i = 0; i < 8; ++i) {
                            float p = Cycle(t + i * .375f);
                            float x = (i + .5f) * width / 8 + 4 * Wave(p + i * .22f);
                            float y = 39 - p * 40;
                            float size = 1.6f + 1.7f * Fade(2 * p + i * .11f);
                            float f = opacity * Fade(p) * (i % 2 == 0 ? 182 : 139);
                            Spark(g, pen, brush, i % 2 == 0 ? pink : blush,
                                  x, y, size, f, p * .5f + .09f * i);
                            Dot(g, brush, Alpha(blush, f * .6f), x - 2.6f, y + 5, .74f);
                        }
                        break;
                    }
                    case 15: { // Staggered pale pink lozenges with a traveling shimmer.
                        Color rose = Tint(0xffb1d1, a), silk = Tint(0xffe2ef, b);
                        pen.Width = .85f;
                        for (int i = 0; i < 7; ++i) {
                            float p = t - i / 7f, f = Fade(p);
                            float x = (i + .5f) * width / 7 + 1.7f * Wave(p);
                            float y = (i & 1) == 0 ? 4.1f : 33.9f;
                            float r = 2.5f + 1.9f * f;
                            pen.Color = Alpha(rose, opacity * (73 + 115 * f));
                            Diamond(g, pen, x, y, r);
                            pen.Color = Alpha(silk, opacity * (43 + 137 * f));
                            Diamond(g, pen, x + 7.7f, y, 1.25f + 1.05f * f);
                            Dot(g, brush, Alpha(silk, 164 * f * opacity), x, y, .84f);
                        }
                        break;
                    }
                    case 16: { // Small white daisies rotate at the margins.
                        Color white = Tint(0xfffef9, b), center = Tint(0xffcf6d, a);
                        for (int i = 0; i < 4; ++i) {
                            float p = t + .25f * i;
                            float x = width * (.13f + i * .24f) + 5 * Wave(p);
                            float y = ((i & 1) == 0 ? 5.5f : 32.5f) + 1.2f * Wave(p + .22f);
                            float f = opacity * (.64f + .36f * Fade(p));
                            float r = 2.25f + .44f * Wave(p);
                            for (int j = 0; j < 5; ++j) {
                                float angle = ((i & 1) == 0 ? t : -t) + i * .08f + j * .2f;
                                float dx = Wave(angle), dy = Wave(angle + .25f);
                                Dot(g, brush, Alpha(white, 181 * f), x + r * dx, y + r * dy, 1.31f);
                                Dot(g, brush, Alpha(white, 119 * f), x + .61f * r * dx, y + .61f * r * dy, .77f);
                            }
                            Dot(g, brush, Alpha(center, 229 * f), x, y, 1.07f);
                        }
                        break;
                    }
                    case 17:
                    case 18: { // A pair of narrow coloured reflections along the two rims.
                        bool dawn = theme == 17;
                        Color first = Tint(dawn ? 0xf54a70 : 0x72ecff, a);
                        Color second = Tint(dawn ? 0x119d8f : 0xa08aff, b);
                        for (int i = 0; i < 3; i++) {
                            float p = Cycle(t + i / 3f);
                            float x = -31 + (width + 62) * p;
                            float y = 1.7f + .48f * Wave(2 * p);
                            Color c = i == 1 ? second : first;
                            if (i == 1) { x = width - x; y = 38 - y; }
                            for (int n = 0; n < 4; n++) {
                                float span = 29 - 7 * n;
                                pen.Width = 2.6f - .5f * n;
                                pen.Color = Alpha(c, opacity * (21 + n * 22));
                                g.DrawBezier(pen, x - span, y, x - span * .4f, y - 1.6f,
                                             x + span * .4f, y + 1.6f, x + span, y);
                            }
                            Glint(g, brush, Alpha(c, 213 * opacity), x, y, 2.35f);
                        }
                        break;
                    }
                    case 19:
                    case 20: { // Small indicator clusters light in sequence at opposing corners.
                        bool porcelain = theme == 19;
                        Color led = Tint(porcelain ? 0xde2440 : 0xff702c, a);
                        Color peak = Tint(porcelain ? 0xff6848 : 0xffd161, b);
                        for (int i = 0; i < 12; i++) {
                            float p = Fade(2 * t - i * .067f);
                            float q = Fade(2 * t + i * .067f + .25f);
                            float x = 6 + 4 * i;
                            Dot(g, brush, Alpha(p > .93f ? peak : led, opacity * (29 + 207 * p * p)),
                                x, 2.25f, .65f + .66f * p);
                            Dot(g, brush, Alpha(q > .93f ? peak : led, opacity * (29 + 207 * q * q)),
                                width - x, 2.25f, .65f + .66f * q);
                        }
                        break;
                    }
                    case 21:
                    case 22: { // Shimmer on the border only. The portrait area stays still.
                        bool peach = theme == 21;
                        Color sugar = Tint(peach ? 0xf06275 : 0xe88f1a, a);
                        Color cream = Tint(peach ? 0xffbca3 : 0xffc32f, b);
                        for (int i = 0; i < 9; ++i) {
                            float p = t + i * .382f;
                            float glow = Fade(p * 2);
                            float x = 43 + (width - 54) * i / 8f + 3 * Wave(p);
                            float y = (i % 3 == 1 ? 35.7f : 2.1f) + .35f * Wave(p + .25f);
                            float alpha = opacity * (40 + 185 * glow);
                            if (i % 2 == 0) {
                                Spark(g, pen, brush, sugar, x, y, 1.25f + 1.35f * glow, alpha,
                                      (peach ? 0 : .125f) + .05f * Wave(p));
                            } else {
                                Dot(g, brush, Alpha(cream, alpha), x, y, .62f + .88f * glow);
                                Dot(g, brush, Alpha(sugar, .73f * alpha), x + 4, y, .75f);
                            }
                        }
                        break;
                    }
                }
            }
        } finally { g.Restore(state); }
    }
}
}
