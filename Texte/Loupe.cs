// SafeText by Palmine (github.com/Palmine38)
// SPDX-License-Identifier: GPL-3.0-or-later

namespace SafeText.Texte;

// Shows what the panel really lights: every pixel becomes its red, green and blue
// (and white) dots, in their place on the panel. ClearType's colored edges are meant
// for R G B stripes: on an OLED they land on the wrong dots and turn into fringes.
public static class Loupe
{
    public const int Zoom = 12;

    public static Pixels Simuler(Pixels source, Dalle dalle)
    {
        var sortie = new Pixels(source.Largeur * Zoom, source.Hauteur * Zoom);
        var d = sortie.Donnees;
        int pas = sortie.Pas;
        for (int sy = 0; sy < source.Hauteur; sy++)
            for (int sx = 0; sx < source.Largeur; sx++)
            {
                int i = sy * source.Pas + sx * 4;
                byte b = source.Donnees[i], g = source.Donnees[i + 1], r = source.Donnees[i + 2];
                byte w = Math.Min(r, Math.Min(g, b));
                int x0 = sx * Zoom, y0 = sy * Zoom;

                void Point(int x, int y, int l, int h, byte rr, byte gg, byte bb)
                {
                    for (int yy = y0 + y; yy < y0 + y + h; yy++)
                        for (int xx = x0 + x; xx < x0 + x + l; xx++)
                        {
                            int k = yy * pas + xx * 4;
                            d[k] = bb; d[k + 1] = gg; d[k + 2] = rr;
                        }
                }

                switch (dalle)
                {
                    case Dalle.LcdRvb:
                        Point(1, 1, 2, 10, r, 0, 0); Point(5, 1, 2, 10, 0, g, 0); Point(9, 1, 2, 10, 0, 0, b);
                        break;
                    case Dalle.LcdBvr:
                        Point(1, 1, 2, 10, 0, 0, b); Point(5, 1, 2, 10, 0, g, 0); Point(9, 1, 2, 10, r, 0, 0);
                        break;
                    case Dalle.Woled:
                        Point(0, 1, 2, 10, r, 0, 0); Point(3, 1, 2, 10, w, w, w); Point(6, 1, 2, 10, 0, 0, b); Point(9, 1, 2, 10, 0, g, 0);
                        break;
                    case Dalle.WoledRgwb:
                        Point(0, 1, 2, 10, r, 0, 0); Point(3, 1, 2, 10, 0, g, 0); Point(6, 1, 2, 10, w, w, w); Point(9, 1, 2, 10, 0, 0, b);
                        break;
                    default: // QD-OLED: green above, red and blue below
                        Point(3, 1, 6, 4, 0, g, 0); Point(1, 7, 4, 4, r, 0, 0); Point(7, 7, 4, 4, 0, 0, b);
                        break;
                }
            }
        return sortie;
    }
}
