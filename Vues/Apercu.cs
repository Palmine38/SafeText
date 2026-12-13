// SafeText by Palmine (github.com/Palmine38)
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SafeText.Texte;

namespace SafeText.Vues;

// A picture drawn pixel for pixel at the screen's own scale: WPF must not resize it,
// or the smoothing being judged would be blurred by WPF's own.
public sealed class Apercu : Image
{
    private readonly Func<double, Pixels> dessin;

    public Apercu(double largeur, double hauteur, Func<double, Pixels> dessin)
    {
        this.dessin = dessin;
        Width = largeur;
        Height = hauteur;
        Stretch = Stretch.None;
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Top;
        SnapsToDevicePixels = true;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
        Loaded += (_, _) => Redessiner();
    }

    protected override void OnDpiChanged(DpiScale ancien, DpiScale nouveau)
    {
        base.OnDpiChanged(ancien, nouveau);
        Redessiner();
    }

    public void Redessiner()
    {
        if (!IsLoaded) return;
        double e = VisualTreeHelper.GetDpi(this).DpiScaleX;
        try { Source = dessin(e).Bitmap(e); }
        catch (Exception ex) { ToolTip = ex.Message; }
    }

    // Light half and dark half (OLED black), the two cases people read in
    public static Apercu Tuile(Reglage r, string texte, double l = 236, double h = 100) => new(l, h, e => Rendu.Dessiner(r, e, l, h, d => Echantillons.Tuile(d, texte)));

    // Classic apps part of the setting, drawn by GDI
    public static Apercu TuileGdi(Reglage r, string texte, double l = 236, double h = 100) => TuileGdi(() => r, texte, l, h);
    public static Apercu TuileGdi(Func<Reglage> r, string texte, double l = 236, double h = 100) => new(l, h, e => Rendu.Gdi(r(), e, l, h, Echantillons.TuileGdi(texte, l, h)));

    // Magnified view of a short sample as the panel lights it
    public static Apercu Loupe(Func<Reglage> reglage, Func<Dalle> dalle, string texte, double l = 54, double h = 15)
        => new(l * Texte.Loupe.Zoom, h * Texte.Loupe.Zoom, e => Texte.Loupe.Simuler(Rendu.Dessiner(reglage(), e, l, h, d => Echantillons.Mot(d, texte)), dalle()));

    // The same for classic apps, drawn by GDI
    public static Apercu LoupeGdi(Func<Reglage> reglage, Func<Dalle> dalle, string texte, double l = 54, double h = 15)
        => new(l * Texte.Loupe.Zoom, h * Texte.Loupe.Zoom, e => Texte.Loupe.Simuler(Rendu.Gdi(reglage(), e, l, h, Echantillons.MotGdi(texte, h)), dalle()));
}

// What the previews show
public static class Echantillons
{
    public const uint Blanc = 0xFFFFFF, Noir = 0x000000, EncreClaire = 0xE4E4E4;

    public static void Tuile(Dessin d, string texte)
    {
        float m = d.Hauteur / 2;
        d.Fond(0, 0, d.Largeur, m, Blanc);
        d.Texte(texte, 6, 5, d.Largeur - 10, m - 6, 9, Noir);
        d.Fond(0, m, d.Largeur, d.Hauteur - m, Noir);
        d.Texte(texte, 6, m + 5, d.Largeur - 10, m - 6, 9, EncreClaire);
    }

    public static void Mot(Dessin d, string texte)
    {
        d.Fond(0, 0, d.Largeur, d.Hauteur, Noir);
        d.Texte(texte, 1, 0, d.Largeur + 400, d.Hauteur, 9, EncreClaire, aLaLigne: false);
    }

    // Tuile and Mot for GDI: (text, x, y, points, background, ink, font, background height)
    public static IEnumerable<LigneGdi> TuileGdi(string texte, double l, double h)
    {
        double m = h / 2;
        yield return new LigneGdi("", 0, 0, 1, Blanc, Blanc, "Segoe UI", m);
        yield return new LigneGdi(texte, 6, 5, 9, Blanc, Noir, Largeur: l - 10);
        yield return new LigneGdi("", 0, m, 1, Noir, Noir, "Segoe UI", h - m);
        yield return new LigneGdi(texte, 6, m + 5, 9, Noir, EncreClaire, Largeur: l - 10);
    }

    public static IEnumerable<LigneGdi> MotGdi(string texte, double h)
    {
        yield return new LigneGdi("", 0, 0, 1, Noir, Noir, "Segoe UI", h);
        yield return new LigneGdi(texte, 1, 0, 9, Noir, EncreClaire, "Segoe UI", 0);
    }

    // Sizes from 8 to 14 pt, links, code, on white and on black
    public static void Feuille(Dessin d, string texte, bool sombre, bool etiquettes = true)
    {
        uint fond = sombre ? Noir : Blanc, encre = sombre ? EncreClaire : 0x1A1A1A;
        d.Fond(0, 0, d.Largeur, d.Hauteur, fond);
        float y = 6;
        foreach (float pt in new[] { 8f, 9f, 10f, 11f, 12f, 14f })
        {
            if (etiquettes) d.Texte(pt + " pt", 6, y + 1, 36, 30, 7.5f, sombre ? 0x8A8A8Au : 0x808080u);
            d.Texte(texte, etiquettes ? 44 : 6, y, d.Largeur * 4, 40, pt, encre, aLaLigne: false);
            y += pt * 1.75f;
        }
        d.Texte(L.T("Lien bleu · Texte rouge · Fichier  Édition  Affichage", "Blue link · Red text · File  Edit  View"), etiquettes ? 44 : 6, y, d.Largeur - 50, 30, 9, sombre ? 0x4CA6FFu : 0x0066CCu);
        y += 17;
        d.Texte("int main() { return 0x1Il|; } // Consolas", etiquettes ? 44 : 6, y, d.Largeur - 50, 30, 9, sombre ? 0xFF7070u : 0xC00000u, "Consolas");
    }

    public static double HauteurFeuille => 6 + new[] { 8, 9, 10, 11, 12, 14 }.Sum(p => p * 1.75) + 17 + 22;

    // The same sheet drawn by GDI (classic apps)
    public static IEnumerable<LigneGdi> FeuilleGdi(string texte, bool sombre)
    {
        uint fond = sombre ? Noir : Blanc, encre = sombre ? EncreClaire : 0x1A1A1A;
        double y = 6;
        yield return new LigneGdi("", 0, 0, 1, fond, fond, "Segoe UI", 4000);
        foreach (double pt in new[] { 8.0, 9, 10, 11, 12, 14 })
        {
            yield return new LigneGdi(pt + " pt", 6, y + 1, 7.5, fond, sombre ? 0x8A8A8Au : 0x808080u, "Segoe UI", 0);
            yield return new LigneGdi(texte, 44, y, pt, fond, encre, "Segoe UI", 0);
            y += pt * 1.75;
        }
        yield return new LigneGdi(L.T("Lien bleu · Texte rouge · Fichier  Édition  Affichage", "Blue link · Red text · File  Edit  View"), 44, y, 9, fond, sombre ? 0x4CA6FFu : 0x0066CCu, "Segoe UI", 0);
        y += 17;
        yield return new LigneGdi("int main() { return 0x1Il|; } // Consolas", 44, y, 9, fond, sombre ? 0xFF7070u : 0xC00000u, "Consolas", 0);
    }
}
