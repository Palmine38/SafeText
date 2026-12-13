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

// Draws text exactly as DirectWrite would with a given setting, into plain pixels.
// The settings in the registry only reach apps once applied: this shows them before.
// With gdi = true, the classic apps part is shown instead: DirectWrite's "GDI classic"
// mode places letters on whole pixels with GDI's widths, like GDI itself does.
public static class Rendu
{
    private static ID2D1Factory? d2d;
    private static IDWriteFactory1? dw;
    private static IWICImagingFactory? wic;

    // Gamma of DirectWrite in Windows (SafeText writes the same value)
    public const int GammaDirectWrite = 1800;

    public static Pixels Dessiner(Reglage r, double echelle, double largeur, double hauteur, Action<Dessin> contenu, bool gdi = false)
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
            using var p = gdi ? ParametresGdi(r) : Parametres(r);
            rt.TextRenderingParams = p;
            rt.TextAntialiasMode = gdi && !r.GdiClearType ? Vortice.Direct2D1.TextAntialiasMode.Grayscale : Vortice.Direct2D1.TextAntialiasMode.Cleartype;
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

    // GDI: no contrast boost, its own gamma for ClearType, whole-pixel letters
    private static IDWriteRenderingParams ParametresGdi(Reglage r)
        => dw!.CreateCustomRenderingParams(r.GdiClearType ? r.Gamma / 1000f : 1.8f, 0f, 0f, r.GdiClearType ? 1f : 0f,
            r.Gdi == Structure.Bvr ? PixelGeometry.Bgr : r.Gdi == Structure.Rvb ? PixelGeometry.Rgb : PixelGeometry.Flat,
            RenderingMode.GdiClassic);

    // ---------- Real GDI text, drawn by Windows itself ----------
    // Quality 0 follows Windows' current setting; 4 forces grey, 5 forces ClearType
    // (with Windows' current pixel order and gamma), so both can be shown side by side.
    public const uint GdiGris = 4, GdiClearType = 5;

    public static Pixels Gdi(double echelle, double largeur, double hauteur, IEnumerable<(string texte, double x, double y, double points, uint fond, uint encre, string police, double hauteurFond)> lignes, uint qualite = 0)
    {
        int l = Math.Max(1, (int)Math.Round(largeur * echelle)), h = Math.Max(1, (int)Math.Round(hauteur * echelle));
        var info = new BitmapInfoHeader { Taille = 40, Largeur = l, Hauteur = -h, Plans = 1, Bits = 32 };
        IntPtr dc = CreateCompatibleDC(IntPtr.Zero);
        IntPtr bits;
        IntPtr dib = CreateDIBSection(dc, ref info, 0, out bits, IntPtr.Zero, 0);
        IntPtr ancien = SelectObject(dc, dib);
        var px = new Pixels(l, h);
        try
        {
            Remplir(dc, 0, 0, l, h, 0xFFFFFF);
            SetBkMode(dc, 1 /* TRANSPARENT */);
            foreach (var (texte, x, y, points, fond, encre, police, hf) in lignes)
            {
                if (hf > 0) Remplir(dc, 0, (int)Math.Round(y * echelle), l, (int)Math.Round(hf * echelle), fond);
                IntPtr f = CreateFont(-(int)Math.Round(points * 96 / 72 * echelle), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, qualite, 0, police);
                IntPtr af = SelectObject(dc, f);
                SetTextColor(dc, Bgr(encre));
                TextOut(dc, (int)Math.Round(x * echelle), (int)Math.Round(y * echelle), texte, texte.Length);
                SelectObject(dc, af);
                DeleteObject(f);
            }
            GdiFlush();
            Marshal.Copy(bits, px.Donnees, 0, px.Donnees.Length);
        }
        finally
        {
            SelectObject(dc, ancien);
            DeleteObject(dib);
            DeleteDC(dc);
        }
        return px;
    }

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
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode, EntryPoint = "TextOutW")]
    private static extern bool TextOut(IntPtr dc, int x, int y, string s, int n);
}
