// SafeText by Palmine (github.com/Palmine38)
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vortice.Direct2D1;
using Vortice.DirectWrite;
using Vortice.Mathematics;
using Vortice.WIC;
using D2PixelFormat = Vortice.DCommon.PixelFormat;

namespace SafeText.Texte;

// Pixels drawn by SafeText, one byte per channel, B G R x
public sealed class Pixels
{
    public int Largeur { get; }
    public int Hauteur { get; }
    public byte[] Donnees { get; }
    public int Pas => Largeur * 4;

    public Pixels(int l, int h, byte[]? d = null)
    {
        Largeur = l;
        Hauteur = h;
        Donnees = d ?? new byte[l * h * 4];
    }

    // Shown 1:1 on a screen whose scale is "echelle" (1.25 for 125 %...)
    public BitmapSource Bitmap(double echelle)
    {
        var b = BitmapSource.Create(Largeur, Hauteur, 96 * echelle, 96 * echelle, PixelFormats.Bgr32, null, Donnees, Pas);
        b.Freeze();
        return b;
    }
}

// Where and what to draw, in device-independent units (scaled to pixels inside)
public sealed class Dessin
{
    private readonly ID2D1RenderTarget rt;
    private readonly IDWriteFactory dw;
    public float Echelle { get; }
    public float Largeur { get; }
    public float Hauteur { get; }

    internal Dessin(ID2D1RenderTarget rt, IDWriteFactory dw, float echelle, float l, float h)
    {
        this.rt = rt;
        this.dw = dw;
        Echelle = echelle;
        Largeur = l;
        Hauteur = h;
    }

    private static Color4 Couleur(uint rgb) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

    // Filled to the last pixel even when the size in pixels was rounded up
    public void Fond(float x, float y, float l, float h, uint rgb)
    {
        if (x + l >= Largeur - 0.01f) l += 2;
        if (y + h >= Hauteur - 0.01f) h += 2;
        using var p = rt.CreateSolidColorBrush(Couleur(rgb));
        rt.FillRectangle(new Rect(x * Echelle, y * Echelle, l * Echelle, h * Echelle), p);
    }

    // Size in points, like Windows' own font sizes (9 pt = Segoe UI of the interface)
    public void Texte(string t, float x, float y, float l, float h, float points, uint rgb, string police = "Segoe UI", bool gras = false, bool aLaLigne = true)
    {
        using var format = dw.CreateTextFormat(police, null, gras ? FontWeight.SemiBold : FontWeight.Normal, FontStyle.Normal, FontStretch.Normal, points * 96f / 72f * Echelle, "fr-fr");
        format.WordWrapping = aLaLigne ? WordWrapping.Wrap : WordWrapping.NoWrap;
        using var p = rt.CreateSolidColorBrush(Couleur(rgb));
        rt.DrawText(t, format, new Rect(x * Echelle, y * Echelle, l * Echelle, h * Echelle), p);
    }
}

// One line of text for GDI: background band first (height in DIPs, 0 for none), then the text.
// Width 0 keeps it on one line, cut by the picture's edge.
public readonly record struct LigneGdi(string Texte, double X, double Y, double Points, uint Fond, uint Encre,
    string Police = "Segoe UI", double HauteurFond = 0, double Largeur = 0);

// Draws text exactly as DirectWrite would with a given setting, into plain pixels.
// The settings in the registry only reach apps once applied: this shows them before.
// Classic apps are drawn by GDI itself (see Gdi below), not imitated.
public static class Rendu
{
    private static ID2D1Factory? d2d;
    private static IDWriteFactory1? dw;
    private static IWICImagingFactory? wic;

    // Gamma of DirectWrite in Windows (SafeText writes the same value)
    public const int GammaDirectWrite = 1800;

    public static Pixels Dessiner(Reglage r, double echelle, double largeur, double hauteur, Action<Dessin> contenu)
    {
        d2d ??= D2D1.D2D1CreateFactory<ID2D1Factory>(Vortice.Direct2D1.FactoryType.SingleThreaded);
        dw ??= DWrite.DWriteCreateFactory<IDWriteFactory1>(Vortice.DirectWrite.FactoryType.Shared);
        wic ??= new IWICImagingFactory();

        int l = Math.Max(1, (int)Math.Round(largeur * echelle)), h = Math.Max(1, (int)Math.Round(hauteur * echelle));
        using var bmp = wic.CreateBitmap((uint)l, (uint)h, Vortice.WIC.PixelFormat.Format32bppBGR, BitmapCreateCacheOption.CacheOnLoad);
        // Opaque target (alpha ignored): ClearType needs to know the background
        var props = new RenderTargetProperties(RenderTargetType.Software, new D2PixelFormat(Vortice.DXGI.Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Ignore), 96, 96, RenderTargetUsage.None, FeatureLevel.Default);
        using (var rt = d2d.CreateWicBitmapRenderTarget(bmp, props))
        {
            using var p = Parametres(r);
            rt.TextRenderingParams = p;
            rt.TextAntialiasMode = Vortice.Direct2D1.TextAntialiasMode.Cleartype;
            rt.BeginDraw();
            rt.Clear(new Color4(1, 1, 1, 1));
            contenu(new Dessin(rt, dw, (float)echelle, (float)largeur, (float)hauteur));
            rt.EndDraw();
        }
        var px = new Pixels(l, h);
        unsafe
        {
            fixed (byte* d = px.Donnees) bmp.CopyPixels(new RectI(0, 0, l, h), (uint)px.Pas, (uint)px.Donnees.Length, (nint)d);
        }
        return px;
    }

    // Grey = ClearType with no color: flat pixel and level 0, like Windows does it
    private static IDWriteRenderingParams Parametres(Reglage r)
    {
        float contraste = r.Contraste / 100f;
        return dw!.CreateCustomRenderingParams(GammaDirectWrite / 1000f, contraste, contraste, r.Gris ? 0f : r.Couleur / 100f,
            r.Gris ? PixelGeometry.Flat : r.Structure == Structure.Bvr ? PixelGeometry.Bgr : PixelGeometry.Rgb,
            RenderingMode.NaturalSymmetric);
    }

    // ---------- Real GDI text, drawn by Windows itself ----------
    // Quality 0 follows Windows' current setting; 4 forces grey, 5 forces ClearType
    // (with Windows' current pixel order and gamma).
    public const uint GdiGris = 4, GdiClearType = 5;

    public static Pixels Gdi(double echelle, double largeur, double hauteur, IEnumerable<LigneGdi> lignes, uint qualite = 0)
        => Gdi(null, qualite, echelle, largeur, hauteur, lignes);

    // Classic apps with a setting that is not applied yet. Grey is GDI's own grey.
    // ClearType: GDI draws each line white on black, which gives how much of every red,
    // green and blue dot the letter covers (undoing Windows' current gamma); SafeText then
    // blends it with the setting's gamma and pixel order, the way GDI blends:
    //   result = (ink^g * c + background^g * (1 - c))^(1/g), each color on its own.
    // With Windows' own gamma and order this gives back GDI's pixels to the unit.
    public static Pixels Gdi(Reglage r, double echelle, double largeur, double hauteur, IEnumerable<LigneGdi> lignes)
        => Gdi(r, r.GdiClearType ? GdiClearType : GdiGris, echelle, largeur, hauteur, lignes);

    private static Pixels Gdi(Reglage? r, uint qualite, double echelle, double largeur, double hauteur, IEnumerable<LigneGdi> lignes)
    {
        int l = Math.Max(1, (int)Math.Round(largeur * echelle)), h = Math.Max(1, (int)Math.Round(hauteur * echelle));
        bool melange = r is { GdiClearType: true };
        using var sortie = new Toile(l, h);
        using var masque = melange ? new Toile(l, h) : null;
        var px = new Pixels(l, h);

        double gs = 1.4, g = (r?.Gamma ?? 1400) / 1000.0;
        bool inverser = false;
        if (melange)
        {
            uint v = 0, o = 1;
            if (SystemParametersInfo(SPI_GETFONTSMOOTHINGCONTRAST, 0, ref v, 0) && v >= 1000 && v <= 2200) gs = v / 1000.0;
            if (SystemParametersInfo(SPI_GETFONTSMOOTHINGORIENTATION, 0, ref o, 0)) inverser = (o == 0) != (r!.Gdi == Structure.Bvr);
        }

        Remplir(sortie.Dc, 0, 0, l, h, 0xFFFFFF);
        foreach (var (texte, x, y, points, fond, encre, police, hf, largeurTexte) in lignes)
        {
            int lt = largeurTexte > 0 ? (int)Math.Round(largeurTexte * echelle) : 0;
            if (hf > 0)
            {
                int haut = (int)Math.Round(y * echelle), bas = y + hf >= hauteur - 0.01 ? h : (int)Math.Round((y + hf) * echelle);
                Remplir(sortie.Dc, 0, haut, l, bas - haut, fond);
            }
            if (texte.Length == 0) continue;
            int tx = (int)Math.Round(x * echelle), ty = (int)Math.Round(y * echelle);
            if (!melange)
            {
                sortie.Ecrire(texte, tx, ty, lt, points * echelle, police, encre, qualite);
                continue;
            }
            Remplir(masque!.Dc, 0, 0, l, h, 0x000000);
            masque.Ecrire(texte, tx, ty, lt, points * echelle, police, 0xFFFFFF, qualite);
            GdiFlush();
            Fondre(sortie, masque, encre, gs, g, inverser);
        }
        GdiFlush();
        Marshal.Copy(sortie.Bits, px.Donnees, 0, px.Donnees.Length);
        return px;
    }

    // Blends one line of white-on-black coverage onto the picture, in the ink's color
    private static unsafe void Fondre(Toile sortie, Toile masque, uint encre, double gs, double g, bool inverser)
    {
        double[] e = { Math.Pow((encre & 255) / 255.0, g), Math.Pow(((encre >> 8) & 255) / 255.0, g), Math.Pow(((encre >> 16) & 255) / 255.0, g) }; // B G R
        byte* m = (byte*)masque.Bits, o = (byte*)sortie.Bits;
        int n = masque.Largeur * masque.Hauteur;
        for (int i = 0; i < n; i++, m += 4, o += 4)
        {
            if ((m[0] | m[1] | m[2]) == 0) continue;
            for (int k = 0; k < 3; k++)
            {
                // B and R trade places when the setting's order is not Windows' own
                byte v = m[inverser ? 2 - k : k];
                if (v == 0) continue;
                double c = Math.Pow(v / 255.0, gs);
                double f = Math.Pow(o[k] / 255.0, g);
                o[k] = (byte)Math.Clamp(Math.Round(Math.Pow(e[k] * c + f * (1 - c), 1 / g) * 255), 0, 255);
            }
        }
    }

    // A GDI drawing surface with its pixels in memory (B G R x, top row first)
    private sealed class Toile : IDisposable
    {
        public IntPtr Dc { get; }
        public IntPtr Bits { get; }
        public int Largeur { get; }
        public int Hauteur { get; }
        private readonly IntPtr dib, ancien;

        public Toile(int l, int h)
        {
            Largeur = l;
            Hauteur = h;
            var info = new BitmapInfoHeader { Taille = 40, Largeur = l, Hauteur = -h, Plans = 1, Bits = 32 };
            Dc = CreateCompatibleDC(IntPtr.Zero);
            dib = CreateDIBSection(Dc, ref info, 0, out IntPtr bits, IntPtr.Zero, 0);
            Bits = bits;
            ancien = SelectObject(Dc, dib);
            SetBkMode(Dc, 1 /* TRANSPARENT */);
        }

        // Width 0: one line; otherwise wrapped at word breaks within that width
        public void Ecrire(string texte, int x, int y, int largeur, double points, string police, uint encre, uint qualite)
        {
            IntPtr f = CreateFont(-(int)Math.Round(points * 96 / 72), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, qualite, 0, police);
            IntPtr af = SelectObject(Dc, f);
            SetTextColor(Dc, Bgr(encre));
            if (largeur <= 0) TextOut(Dc, x, y, texte, texte.Length);
            else
            {
                var r = new Rect32 { G = x, H = y, D = x + largeur, B = Hauteur };
                DrawText(Dc, texte, texte.Length, ref r, 0x10 /* DT_WORDBREAK */ | 0x800 /* DT_NOPREFIX */);
            }
            SelectObject(Dc, af);
            DeleteObject(f);
        }

        public void Dispose()
        {
            SelectObject(Dc, ancien);
            DeleteObject(dib);
            DeleteDC(Dc);
        }
    }

    private const uint SPI_GETFONTSMOOTHINGCONTRAST = 0x200C, SPI_GETFONTSMOOTHINGORIENTATION = 0x2012;
    [DllImport("user32.dll")] private static extern bool SystemParametersInfo(uint action, uint param, ref uint valeur, uint ini);

    private static uint Bgr(uint rgb) => ((rgb & 0xFF) << 16) | (rgb & 0xFF00) | ((rgb >> 16) & 0xFF);

    private static void Remplir(IntPtr dc, int x, int y, int l, int h, uint rgb)
    {
        var r = new Rect32 { G = x, H = y, D = x + l, B = y + h };
        IntPtr p = CreateSolidBrush(Bgr(rgb));
        FillRect(dc, ref r, p);
        DeleteObject(p);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public int Taille, Largeur, Hauteur;
        public short Plans, Bits;
        public int Compression, TailleImage, XPpm, YPpm, Couleurs, Importantes;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect32 { public int G, H, D, B; }

    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfoHeader info, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] private static extern int SetBkMode(IntPtr dc, int mode);
    [DllImport("gdi32.dll")] private static extern uint SetTextColor(IntPtr dc, uint c);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateSolidBrush(uint c);
    [DllImport("gdi32.dll")] private static extern bool GdiFlush();
    [DllImport("user32.dll")] private static extern int FillRect(IntPtr dc, ref Rect32 r, IntPtr brush);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateFontW")]
    private static extern IntPtr CreateFont(int h, int l, int esc, int orient, int poids, uint italique, uint souligne, uint barre, uint jeu, uint precision, uint clip, uint qualite, uint famille, string police);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "DrawTextW")]
    private static extern int DrawText(IntPtr dc, string s, int n, ref Rect32 r, uint format);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, EntryPoint = "TextOutW")]
    private static extern bool TextOut(IntPtr dc, int x, int y, string s, int n);
}
