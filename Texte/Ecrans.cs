// SafeText by Palmine (github.com/Palmine38)
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Runtime.InteropServices;

namespace SafeText.Texte;

// How the red, green and blue dots of one pixel are laid out on the panel
public enum Dalle
{
    LcdRvb,     // LCD, vertical stripes R G B (what ClearType was made for)
    LcdBvr,     // LCD, stripes B G R
    Woled,      // LG WOLED up to 2024: R W B G
    WoledRgwb,  // LG WOLED from 2025 (some models): R G W B
    QdOled,     // Samsung QD-OLED: triangle, green above red and blue
}

public static class Dalles
{
    public static readonly Dalle[] Toutes = { Dalle.Woled, Dalle.WoledRgwb, Dalle.QdOled, Dalle.LcdRvb, Dalle.LcdBvr };

    public static bool Oled(this Dalle d) => d is Dalle.Woled or Dalle.WoledRgwb or Dalle.QdOled;

    public static string Nom(this Dalle d) => d switch
    {
        Dalle.Woled => L.T("OLED LG (WOLED, RWBG)", "LG OLED (WOLED, RWBG)"),
        Dalle.WoledRgwb => L.T("OLED LG récent (RGWB)", "Newer LG OLED (RGWB)"),
        Dalle.QdOled => L.T("OLED Samsung (QD-OLED)", "Samsung OLED (QD-OLED)"),
        Dalle.LcdBvr => L.T("LCD BVR", "LCD BGR"),
        _ => L.T("LCD RVB", "LCD RGB"),
    };

    public static string Court(this Dalle d) => d switch
    {
        Dalle.Woled => "WOLED",
        Dalle.WoledRgwb => "WOLED RGWB",
        Dalle.QdOled => "QD-OLED",
        Dalle.LcdBvr => L.T("LCD BVR", "LCD BGR"),
        _ => L.T("LCD RVB", "LCD RGB"),
    };

    // Best guess from the name and maker the monitor gives Windows (EDID).
    // Never sure: the user can pick the panel type in the monitor menu.
    public static (Dalle dalle, bool sur) Deviner(string nom, string fabricant)
    {
        string n = nom.ToUpperInvariant().Replace(" ", "");
        string[] qd = { "QD-OLED", "QDOLED", "AW3423", "AW2725DF", "AW3225QF", "AW2725Q", "AW3425DW", "ODYSSEYOLED", "G60SD", "G80SD", "G85SB", "G93SC", "G95SC", "MPG271QRX", "MPG321URX", "MPG341CQR", "MPG491CQP", "MAG271QPX", "MAG321UP", "PG32UCDM", "PG27UCDM", "PG49WCD", "XG27AQDMG", "FO32U2", "FO27Q3", "C34W", "S32DG8", "S27DG6" };
        if (qd.Any(n.Contains)) return (Dalle.QdOled, true);
        string[] woled = { "27GR95QE", "27GS95QE", "45GR95QE", "45GS95QE", "39GS95QE", "32GS95UE", "34GS95QE", "PG27AQDM", "PG27AQDP", "PG34WCDM", "PG39WCDM", "PG42UQ", "PG48UQ", "XG27ACDNG", "AW2524HF", "FO27Q2", "LGTV" };
        if (fabricant == "GSM" && (n.Contains("ULTRAGEAR+") || n.Contains("OLED"))) return (Dalle.Woled, true);
        if (woled.Any(n.Contains)) return (Dalle.Woled, true);
        if (n.Contains("OLED")) return (Dalle.Woled, false);
        return (Dalle.LcdRvb, false);
    }
}

// One active monitor
public sealed class Ecran
{
    public required string NomGdi { get; init; }        // \\.\DISPLAY1
    public required string Nom { get; init; }           // LG ULTRAGEAR+
    public string Chemin { get; init; } = "";           // device path, identifies the monitor
    public string Fabricant { get; init; } = "";        // EDID maker: GSM (LG), SAM, DEL...
    public int X { get; set; }
    public int Y { get; set; }
    public int Largeur { get; set; }
    public int Hauteur { get; set; }
    public bool Principal { get; set; }
    public Dalle Detectee { get; set; }
    public bool DetectionSure { get; set; }

    // "DISPLAY1": name of the per-monitor ClearType key
    public string Cle => NomGdi.TrimStart('\\', '.');
    public string Resolution => $"{Largeur} × {Hauteur}";
    public override string ToString() => $"{Nom} ({Resolution})";
}

public static class Ecrans
{
    public static List<Ecran> Lister()
    {
        var liste = new List<Ecran>();
        var places = Places();
        if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out uint nbChemins, out uint nbModes) == 0)
        {
            var chemins = new PathInfo[nbChemins];
            var modes = new ModeInfo[nbModes];
            if (QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref nbChemins, chemins, ref nbModes, modes, IntPtr.Zero) == 0)
                for (int i = 0; i < nbChemins; i++)
                {
                    var c = chemins[i];
                    var source = new SourceName { Entete = Entete(INFO_SOURCE_NAME, Marshal.SizeOf<SourceName>(), c.SourceAdaptateur, c.SourceId) };
                    DisplayConfigGetDeviceInfo(ref source);
                    var cible = new TargetName { Entete = Entete(INFO_TARGET_NAME, Marshal.SizeOf<TargetName>(), c.CibleAdaptateur, c.CibleId) };
                    DisplayConfigGetDeviceInfo(ref cible);
                    string nom = string.IsNullOrWhiteSpace(cible.NomConvivial) ? (cible.Technologie == 11 /* internal */ ? L.T("Écran intégré", "Built-in screen") : L.T("Écran ", "Screen ") + (i + 1)) : cible.NomConvivial;
                    if (liste.Any(x => x.NomGdi == source.NomGdi)) continue; // duplicated (clone) output
                    liste.Add(Nouveau(source.NomGdi, nom, cible.Chemin ?? "", places));
                }
        }
        // Without DisplayConfig (remote desktop...): GDI's own list
        foreach (var (gdi, p) in places)
            if (!liste.Any(x => x.NomGdi == gdi)) liste.Add(Nouveau(gdi, L.T("Écran", "Screen") + " " + gdi.TrimStart('\\', '.').Replace("DISPLAY", ""), "", places));
        return liste.OrderByDescending(e => e.Principal).ThenBy(e => e.X).ToList();
    }

    private static Ecran Nouveau(string gdi, string nom, string chemin, Dictionary<string, (Rect32 r, bool principal)> places)
    {
        // \\?\DISPLAY#GSM5BBF#... : the maker's three letters follow "DISPLAY#"
        int k = chemin.IndexOf("DISPLAY#", StringComparison.OrdinalIgnoreCase);
        string fab = k >= 0 && chemin.Length >= k + 11 ? chemin.Substring(k + 8, 3).ToUpperInvariant() : "";
        var (dalle, sur) = Dalles.Deviner(nom, fab);
        var e = new Ecran { NomGdi = gdi, Nom = nom, Chemin = chemin, Fabricant = fab, Detectee = dalle, DetectionSure = sur };
        if (places.TryGetValue(gdi, out var p))
        {
            e.X = p.r.Gauche; e.Y = p.r.Haut;
            e.Largeur = p.r.Droite - p.r.Gauche; e.Hauteur = p.r.Bas - p.r.Haut;
            e.Principal = p.principal;
        }
        return e;
    }

    // Place of each monitor on the desktop, in pixels
    private static Dictionary<string, (Rect32 r, bool principal)> Places()
    {
        var r = new Dictionary<string, (Rect32, bool)>(StringComparer.OrdinalIgnoreCase);
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (h, _, _, _) =>
        {
            var info = new MonitorInfoEx { Taille = Marshal.SizeOf<MonitorInfoEx>() };
            if (GetMonitorInfo(h, ref info)) r[info.Nom] = (info.Ecran, (info.Flags & 1) != 0);
            return true;
        }, IntPtr.Zero);
        return r;
    }

    // ---------- Win32 ----------
    private const uint QDC_ONLY_ACTIVE_PATHS = 2;
    private const int INFO_SOURCE_NAME = 1;
    private const int INFO_TARGET_NAME = 2;

    private static DeviceInfoHeader Entete(int type, int taille, Luid adaptateur, uint id) => new() { Type = type, Taille = taille, Adaptateur = adaptateur, Id = id };

    [StructLayout(LayoutKind.Sequential)]
    private struct Luid { public uint Bas; public int Haut; }

    [StructLayout(LayoutKind.Sequential)]
    private struct DeviceInfoHeader
    {
        public int Type;
        public int Taille;
        public Luid Adaptateur;
        public uint Id;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PathInfo
    {
        public Luid SourceAdaptateur;
        public uint SourceId;
        public uint SourceModeIdx;
        public uint SourceFlags;
        public Luid CibleAdaptateur;
        public uint CibleId;
        public uint CibleModeIdx;
        public uint Technologie;
        public uint Rotation;
        public uint Echelle;
        public uint FrequenceNum;
        public uint FrequenceDen;
        public uint Balayage;
        public int Disponible;
        public uint CibleFlags;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential, Size = 64)]
    private struct ModeInfo { public uint Type; public uint Id; public Luid Adaptateur; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SourceName
    {
        public DeviceInfoHeader Entete;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string NomGdi;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct TargetName
    {
        public DeviceInfoHeader Entete;
        public uint Flags;
        public uint Technologie;
        public ushort Fabricant;
        public ushort Produit;
        public uint Connecteur;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string NomConvivial;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Chemin;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect32 { public int Gauche, Haut, Droite, Bas; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public int Taille;
        public Rect32 Ecran;
        public Rect32 Travail;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Nom;
    }

    private delegate bool MonitorEnumProc(IntPtr h, IntPtr hdc, IntPtr rect, IntPtr data);

    [DllImport("user32.dll")] private static extern int GetDisplayConfigBufferSizes(uint flags, out uint nbChemins, out uint nbModes);
    [DllImport("user32.dll")] private static extern int QueryDisplayConfig(uint flags, ref uint nbChemins, [Out] PathInfo[] chemins, ref uint nbModes, [Out] ModeInfo[] modes, IntPtr topologie);
    [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref SourceName info);
    [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref TargetName info);
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr h, ref MonitorInfoEx info);
}
