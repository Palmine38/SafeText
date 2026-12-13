// SafeText by Palmine (github.com/Palmine38)
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace SafeText.Texte;

// Which dots of the pixel the edges of letters are drawn on
public enum Structure
{
    Gris = 0,   // whole pixels, no color around letters
    Rvb = 1,    // ClearType for R G B stripes
    Bvr = 2,    // ClearType for B G R stripes
}

// One text smoothing setting, as Windows stores it. Two engines draw text on Windows and
// each has its own part, set apart:
//  - modern apps (DirectWrite, WPF): browsers, Windows 11, Office...
//  - classic apps (GDI): Explorer's tree and menus, Control Panel, older programs
public sealed record Reglage
{
    // ---- Modern apps (DirectWrite) ----
    public Structure Structure { get; init; } = Structure.Gris;
    public int Couleur { get; init; }               // ClearType level: 0, 50 or 100 (0 = grey)
    public int Contraste { get; init; } = 100;      // 0..400, letter thickness (enhanced contrast)

    // ---- Classic apps (GDI) ----
    // GDI's grey puts every letter on a whole pixel (thin strokes, uneven spacing);
    // its ClearType spaces letters evenly but has color edges
    public Structure Gdi { get; init; } = Structure.Gris;
    public int Gamma { get; init; } = 1400;         // 1000..2200, GDI ClearType only

    public static readonly int[] Contrastes = { 0, 50, 100, 200, 300, 400 };
    public static readonly int[] Gammas = { 1000, 1200, 1400, 1600, 1800, 2200 };

    // What Windows does out of the box
    public static Reglage ClearTypeWindows => new() { Structure = Structure.Rvb, Couleur = 100, Contraste = 50, Gdi = Structure.Rvb, Gamma = 1400 };

    public const int GammaConseille = 1800;
    public static Reglage GrisPartout => new() { Structure = Structure.Gris, Couleur = 0, Contraste = 100, Gdi = Structure.Gris, Gamma = 1400 };

    // A good start for each panel, before any calibration
    public static Reglage Recommande(Dalle d) => d switch
    {
        Dalle.LcdRvb => ClearTypeWindows,
        Dalle.LcdBvr => ClearTypeWindows with { Structure = Structure.Bvr, Gdi = Structure.Bvr },
        // R G W B: red left, blue right, like an RGB stripe; half the color keeps fringes small
        Dalle.WoledRgwb => new() { Structure = Structure.Rvb, Couleur = 50, Contraste = 100, Gdi = Structure.Rvb, Gamma = GammaConseille },
        // R W B G: no stripe order matches, grey for modern apps. GDI's grey snaps letters to
        // whole pixels (uneven spacing), so classic apps get ClearType RGB (red is on the left)
        // at gamma 1.8: on this panel it has the fewest fringes in dark and light mode, and it
        // is the gamma SafeText gives modern apps, so both kinds of apps have the same weight.
        Dalle.Woled => new() { Structure = Structure.Gris, Couleur = 0, Contraste = 100, Gdi = Structure.Rvb, Gamma = GammaConseille },
        // Triangles: only grey is clean
        _ => GrisPartout,
    };

    [System.Text.Json.Serialization.JsonIgnore]
    public bool Gris => Structure == Structure.Gris || Couleur == 0;

    [System.Text.Json.Serialization.JsonIgnore]
    public bool GdiClearType => Gdi != Structure.Gris;

    private static string Ordre(Structure s) => s == Structure.Bvr ? L.T("BVR", "BGR") : L.T("RVB", "RGB");

    public string NomModernes() => Gris ? L.T("Gris", "Grey") : "ClearType " + Ordre(Structure);
    public string NomClassiques() => GdiClearType ? "ClearType " + Ordre(Gdi) : L.T("Gris", "Grey");

    public string ResumeModernes() => Gris
        ? L.T($"Gris · contraste {Contraste}", $"Grey · contrast {Contraste}")
        : L.T($"ClearType {Ordre(Structure)} {Couleur} % · contraste {Contraste}", $"ClearType {Ordre(Structure)} {Couleur} % · contrast {Contraste}");

    public string ResumeClassiques() => GdiClearType
        ? $"ClearType {Ordre(Gdi)} · gamma {(Gamma / 1000.0).ToString("0.0", L.Culture)}"
        : L.T("Gris", "Grey");

    public string Resume() => L.T("Modernes : ", "Modern: ") + ResumeModernes() + L.T("  |  Classiques : ", "  |  Classic: ") + ResumeClassiques();

    // Same result on screen: values that have no effect are not compared
    public bool Equivaut(Reglage o) => Gris == o.Gris && Contraste == o.Contraste && (Gris || (Structure == o.Structure && Couleur == o.Couleur))
        && Gdi == o.Gdi && (!GdiClearType || Gamma == o.Gamma);
}

// A saved copy of every value SafeText changes, to put Windows back as it was
public sealed class Instantane
{
    public Dictionary<string, int?> Bureau { get; set; } = new();
    public Dictionary<string, Dictionary<string, int?>> Ecrans { get; set; } = new();
    public DateTime Date { get; set; } = DateTime.Now;
}

// Reads and writes Windows' text smoothing. Three places hold it:
//  - HKCU\Control Panel\Desktop: GDI (classic apps) through SystemParametersInfo,
//    and the contrast DirectWrite uses (EnhancedContrastLevel, GrayscaleEnhancedContrastLevel)
//  - HKCU\Software\Microsoft\Avalon.Graphics\DISPLAYn: ClearType level and pixel order of
//    DirectWrite and WPF (modern apps, browsers, Windows' own interface)
// No administrator rights are needed: everything is in the user's own settings.
public static class Lissage
{
    private const string Bureau = @"Control Panel\Desktop";
    private const string Avalon = @"Software\Microsoft\Avalon.Graphics";
    private static readonly string[] ValeursBureau = { "FontSmoothing", "FontSmoothingType", "FontSmoothingOrientation", "FontSmoothingGamma", "EnhancedContrastLevel", "GrayscaleEnhancedContrastLevel" };
    private static readonly string[] ValeursEcran = { "ClearTypeLevel", "PixelStructure", "GammaLevel", "EnhancedContrastLevel", "GrayscaleEnhancedContrastLevel" };

    // ---------- Reading ----------
    public static Reglage Lire(Ecran? e)
    {
        bool lisse = Spi(SPI_GETFONTSMOOTHING) != 0;
        int type = Spi(SPI_GETFONTSMOOTHINGTYPE);
        int orientation = Spi(SPI_GETFONTSMOOTHINGORIENTATION);
        int gamma = Spi(SPI_GETFONTSMOOTHINGCONTRAST);
        int? niveau = null, structure = null, contraste = null, contrasteGris = null;
        if (e != null)
        {
            using var k = Registry.CurrentUser.OpenSubKey(Avalon + "\\" + e.Cle);
            niveau = k?.GetValue("ClearTypeLevel") as int?;
            structure = k?.GetValue("PixelStructure") as int?;
        }
        using (var b = Registry.CurrentUser.OpenSubKey(Bureau))
        {
            contraste = Entier(b?.GetValue("EnhancedContrastLevel"));
            contrasteGris = Entier(b?.GetValue("GrayscaleEnhancedContrastLevel"));
        }
        bool gdi = lisse && type == 2;
        // Modern apps follow their own key when it exists, GDI's setting otherwise
        bool clearType = niveau is int nv ? nv > 0 && structure != 0 : gdi;
        var s = !clearType ? Structure.Gris : structure == 2 || (structure == null && orientation == 0) ? Structure.Bvr : Structure.Rvb;
        int couleur = s == Structure.Gris ? 0 : niveau is int n ? (n >= 75 ? 100 : 50) : 100;
        return new Reglage
        {
            Structure = s,
            Couleur = couleur,
            Contraste = Proche(s == Structure.Gris ? contrasteGris ?? 100 : contraste ?? 50, Reglage.Contrastes),
            Gdi = !gdi ? Structure.Gris : orientation == 0 ? Structure.Bvr : Structure.Rvb,
            Gamma = gamma is >= 1000 and <= 2200 ? Proche(gamma, Reglage.Gammas) : 1400,
        };
    }

    private static int? Entier(object? o) => o switch
    {
        int i => i,
        string s when int.TryParse(s, out int i) => i,
        _ => null,
    };

    private static int Proche(int v, int[] choix) => choix.MinBy(c => Math.Abs(c - v));

    // ---------- Writing ----------
    public static void Appliquer(Reglage r, IEnumerable<Ecran> ecrans)
    {
        bool gris = r.Gris;
        // GDI, applied at once and broadcast to open windows
        SystemParametersInfo(SPI_SETFONTSMOOTHING, 1, IntPtr.Zero, SPIF);
        SystemParametersInfo(SPI_SETFONTSMOOTHINGTYPE, 0, r.GdiClearType ? 2 : 1, SPIF);
        if (r.GdiClearType)
        {
            SystemParametersInfo(SPI_SETFONTSMOOTHINGORIENTATION, 0, r.Gdi == Structure.Bvr ? 0 : 1, SPIF);
            SystemParametersInfo(SPI_SETFONTSMOOTHINGCONTRAST, 0, r.Gamma, SPIF);
        }
        // DirectWrite contrast: the same thickness in color and in grey
        using (var b = Registry.CurrentUser.CreateSubKey(Bureau))
        {
            b.SetValue("EnhancedContrastLevel", r.Contraste, RegistryValueKind.DWord);
            b.SetValue("GrayscaleEnhancedContrastLevel", r.Contraste, RegistryValueKind.DWord);
        }
        // DirectWrite / WPF, per monitor (Windows reads the main monitor's key)
        foreach (var e in ecrans)
        {
            using var k = Registry.CurrentUser.CreateSubKey(Avalon + "\\" + e.Cle);
            k.SetValue("ClearTypeLevel", gris ? 0 : r.Couleur, RegistryValueKind.DWord);
            k.SetValue("PixelStructure", gris ? 0 : (int)r.Structure, RegistryValueKind.DWord);
            k.SetValue("GammaLevel", Rendu.GammaDirectWrite, RegistryValueKind.DWord);
            k.SetValue("EnhancedContrastLevel", r.Contraste, RegistryValueKind.DWord);
            k.SetValue("GrayscaleEnhancedContrastLevel", r.Contraste, RegistryValueKind.DWord);
        }
        Diffuser();
    }

    // Tells every open window the setting changed (most apps redraw, some need a restart)
    private static void Diffuser()
    {
        SendMessageTimeout(new IntPtr(0xFFFF), WM_SETTINGCHANGE, new IntPtr(SPI_SETFONTSMOOTHING), "Windows", 2 /* ABORTIFHUNG */, 1000, out _);
        SendMessageTimeout(new IntPtr(0xFFFF), WM_SETTINGCHANGE, IntPtr.Zero, @"Control Panel\Desktop", 2, 1000, out _);
    }

    // ---------- Saving and putting back Windows' values ----------
    public static Instantane Sauvegarder(IEnumerable<Ecran> ecrans)
    {
        var s = new Instantane();
        using (var b = Registry.CurrentUser.OpenSubKey(Bureau))
            foreach (var v in ValeursBureau) s.Bureau[v] = Entier(b?.GetValue(v));
        using (var a = Registry.CurrentUser.OpenSubKey(Avalon))
            foreach (var nom in (a?.GetSubKeyNames() ?? Array.Empty<string>()).Concat(ecrans.Select(e => e.Cle)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                using var k = a?.OpenSubKey(nom);
                s.Ecrans[nom] = ValeursEcran.ToDictionary(v => v, v => Entier(k?.GetValue(v)));
            }
        return s;
    }

    public static void Restaurer(Instantane s)
    {
        int Val(string v, int defaut) => s.Bureau.TryGetValue(v, out var x) && x is int i ? i : defaut;
        SystemParametersInfo(SPI_SETFONTSMOOTHING, Val("FontSmoothing", 2) != 0 ? 1u : 0u, IntPtr.Zero, SPIF);
        SystemParametersInfo(SPI_SETFONTSMOOTHINGTYPE, 0, Val("FontSmoothingType", 2), SPIF);
        SystemParametersInfo(SPI_SETFONTSMOOTHINGORIENTATION, 0, Val("FontSmoothingOrientation", 1), SPIF);
        SystemParametersInfo(SPI_SETFONTSMOOTHINGCONTRAST, 0, Val("FontSmoothingGamma", 1400) is int g && g >= 1000 ? g : 1400, SPIF);
        using (var b = Registry.CurrentUser.CreateSubKey(Bureau))
            foreach (var v in new[] { "EnhancedContrastLevel", "GrayscaleEnhancedContrastLevel" })
                Ecrire(b, v, s.Bureau.GetValueOrDefault(v));
        foreach (var (nom, valeurs) in s.Ecrans)
        {
            using var k = Registry.CurrentUser.CreateSubKey(Avalon + "\\" + nom);
            foreach (var (v, x) in valeurs) Ecrire(k, v, x);
        }
        Diffuser();
    }

    private static void Ecrire(RegistryKey k, string nom, int? valeur)
    {
        if (valeur is int i) k.SetValue(nom, i, RegistryValueKind.DWord);
        else k.DeleteValue(nom, false);
    }

    // ---------- Win32 ----------
    private const uint SPI_GETFONTSMOOTHING = 0x004A;
    private const uint SPI_SETFONTSMOOTHING = 0x004B;
    private const uint SPI_GETFONTSMOOTHINGTYPE = 0x200A;
    private const uint SPI_SETFONTSMOOTHINGTYPE = 0x200B;
    private const uint SPI_GETFONTSMOOTHINGCONTRAST = 0x200C;
    private const uint SPI_SETFONTSMOOTHINGCONTRAST = 0x200D;
    private const uint SPI_GETFONTSMOOTHINGORIENTATION = 0x2012;
    private const uint SPI_SETFONTSMOOTHINGORIENTATION = 0x2013;
    private const uint SPIF = 0x01 | 0x02; // UPDATEINIFILE | SENDCHANGE
    private const uint WM_SETTINGCHANGE = 0x001A;

    private static int Spi(uint action)
    {
        uint v = 0;
        SystemParametersInfo(action, 0, ref v, 0);
        return (int)v;
    }

    private static void SystemParametersInfo(uint action, uint ui, int valeur, uint flags) => SystemParametersInfo(action, ui, new IntPtr(valeur), flags);

    [DllImport("user32.dll", SetLastError = true)] private static extern bool SystemParametersInfo(uint action, uint ui, IntPtr pv, uint flags);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SystemParametersInfo(uint action, uint ui, ref uint pv, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, string l, uint flags, uint timeout, out IntPtr resultat);
}
