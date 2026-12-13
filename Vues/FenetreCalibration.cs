// SafeText by Palmine (github.com/Palmine38)
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using SafeText.Aero;
using SafeText.Texte;

namespace SafeText.Vues;

// The calibration: a Windows 7 dialog on the monitor being set up. Each step shows the
// same text drawn several ways, 1:1; the user clicks the sharpest. Modern apps first,
// then classic apps, each with its own setting. Like Windows' ClearType
// Tuner, but with grey smoothing, contrast and the OLED panels in mind.
// What a calibration sets: both engines, or one alone (the other part is kept as it is)
public enum Partie { Tout, Modernes, Classiques }

public sealed class FenetreCalibration : FenetreAero
{
    // Which part of the setting a step is about, and how its choices are drawn
    private enum Vue { DirectWrite, Gdi }

    // Choix: what each tile shows. Prendre: copies into the setting only what this step
    // decides. Pareil: whether a choice matches the setting on what this step decides.
    private sealed record Etape(string Fr, string En, string ConsigneFr, string ConsigneEn, Reglage[] Choix, string[] Noms,
        Func<Reglage, Reglage, Reglage> Prendre, Func<Reglage, Reglage, bool> Pareil, Vue Vue = Vue.DirectWrite);

    // Values not chosen yet are shown at a fixed reference, so a step always shows the
    // same tiles: not the last applied setting, nor what a later step picked
    private const int ContrasteReference = 100, GammaReference = Reglage.GammaConseille;

    private readonly Ecran ecran;
    private readonly Dalle dalle;
    private readonly string texte;
    private Reglage courant;
    private int etape;
    private int choisi;
    private Etape? affichee;

    private readonly TextBlock numero = new() { Foreground = Ui.Pinceau("Texte.Gris") };
    private readonly TextBlock titre = Dialogue.Instruction("");
    private readonly TextBlock consigne = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
    private readonly UniformGrid grille = new();
    private readonly Button precedent = new() { Content = L.T("< Précédent", "< Back") };
    private readonly Button suivant = new() { IsDefault = true };
    private readonly List<Border> tuiles = new();

    public Reglage? Resultat { get; private set; }

    private readonly Partie partie;

    public FenetreCalibration(Ecran ecran, Dalle dalle, Reglage depart, string texte, Partie partie = Partie.Tout)
    {
        this.partie = partie;
        this.ecran = ecran;
        this.dalle = dalle;
        this.texte = texte;
        courant = depart;
        Title = "SafeText - " + partie switch
        {
            Partie.Modernes => L.T("Calibration des applis modernes", "Modern apps calibration"),
            Partie.Classiques => L.T("Calibration des applis classiques", "Classic apps calibration"),
            _ => L.T("Calibration", "Calibration"),
        };
        Icon = Ui.Icone("Ico.Calibration");
        Width = 830;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        AfficherAgrandir = false;
        ShowInTaskbar = false;
        UseLayoutRounding = true;
        WindowStartupLocation = WindowStartupLocation.Manual;

        var pile = new StackPanel();
        pile.Children.Add(numero);
        pile.Children.Add(titre);
        pile.Children.Add(consigne);
        pile.Children.Add(grille);

        var annuler = new Button { Content = L.T("Annuler", "Cancel"), IsCancel = true };
        precedent.Click += (_, _) => Precedent();
        suivant.Click += (_, _) => Suivant();
        annuler.Click += (_, _) => Close();
        var aide = new TextBlock { Text = L.T("← → choisir  ·  Entrée suivant", "← → pick  ·  Enter next"), Foreground = Ui.Pinceau("Texte.Gris"), VerticalAlignment = VerticalAlignment.Center };
        Content = Dialogue.Corps(pile, aide, precedent, suivant, annuler);

        PreviewKeyDown += Touche;
        Loaded += (_, _) => { Afficher(); if (App.DossierCapture == null) Placer(); };
    }

    // Two parts, one per text engine. Steps depend on the answers: grey needs no
    // color strength, GDI grey no gamma.
    private List<Etape> Etapes()
    {
        string[] ordres = { L.T("gris", "grey"), L.T("ClearType RVB", "ClearType RGB"), L.T("ClearType BVR", "ClearType BGR") };
        var l = new List<Etape>
        {
            new("Couleurs", "Colors",
                "Navigateurs, Windows 11, Office. Cliquez sur le texte le plus net, sans franges colorées autour des lettres.",
                "Browsers, Windows 11, Office. Click the sharpest text, with no color fringes around the letters.",
                new[]
                {
                    courant with { Structure = Structure.Gris, Couleur = 0, Contraste = ContrasteReference },
                    courant with { Structure = Structure.Rvb, Couleur = 100, Contraste = ContrasteReference },
                    courant with { Structure = Structure.Bvr, Couleur = 100, Contraste = ContrasteReference },
                },
                ordres,
                (r, c) => r with { Structure = c.Structure, Couleur = c.Gris ? 0 : r.Gris ? 100 : r.Couleur },
                (c, r) => c.Gris == r.Gris && (c.Gris || c.Structure == r.Structure)),
        };
        if (!courant.Gris)
            l.Add(new("Intensité des couleurs", "Color strength",
                "Moins de couleur réduit les franges. Choisissez le plus net.",
                "Less color means smaller fringes. Pick the sharpest.",
                new[] { courant with { Couleur = 100, Contraste = ContrasteReference }, courant with { Couleur = 50, Contraste = ContrasteReference } },
                new[] { "100 %", "50 %" },
                (r, c) => r with { Couleur = c.Couleur },
                (c, r) => c.Couleur == r.Couleur));
        l.Add(new("Épaisseur", "Thickness",
            "Choisissez les lettres les plus nettes, ni pâles ni grasses.",
            "Pick the sharpest letters, neither faint nor bold.",
            Reglage.Contrastes.Select(c => courant with { Contraste = c }).ToArray(),
            Reglage.Contrastes.Select(c => L.T("contraste ", "contrast ") + c).ToArray(),
            (r, c) => r with { Contraste = c.Contraste },
            (c, r) => c.Contraste == r.Contraste));
        l.Add(new("Lissage", "Smoothing",
            "Explorateur, Panneau de configuration, anciennes applis. En gris, les lettres sont calées sur les pixels ; en ClearType, l'espacement est régulier mais les bords sont colorés.",
            "Explorer, Control Panel, older apps. In grey, letters are snapped to pixels; in ClearType, spacing is even but edges are colored.",
            new[] { Structure.Gris, Structure.Rvb, Structure.Bvr }.Select(g => courant with { Gdi = g, Gamma = GammaReference }).ToArray(),
            ordres,
            (r, c) => r with { Gdi = c.Gdi },
            (c, r) => c.Gdi == r.Gdi,
            Vue.Gdi));
        if (courant.GdiClearType)
            l.Add(new("Gamma", "Gamma",
                "Choisissez le texte le plus régulier, traits fins et épais équilibrés.",
                "Pick the most even text, thin and thick strokes balanced.",
                Reglage.Gammas.Select(g => courant with { Gamma = g }).ToArray(),
                Reglage.Gammas.Select(g => "gamma " + (g / 1000.0).ToString("0.0", L.Culture)).ToArray(),
                (r, c) => r with { Gamma = c.Gamma },
                (c, r) => c.Gamma == r.Gamma,
                Vue.Gdi));
        return l.Where(e => partie == Partie.Tout || (partie == Partie.Classiques) == (e.Vue == Vue.Gdi)).ToList();
    }

    private void Afficher()
    {
        var etapes = Etapes();
        etape = Math.Clamp(etape, 0, etapes.Count - 1);
        var e = etapes[etape];
        affichee = e;
        numero.Text = (e.Vue == Vue.Gdi ? L.T("Applis classiques (GDI)", "Classic apps (GDI)") : L.T("Applis modernes (DirectWrite)", "Modern apps (DirectWrite)"))
            + L.T($"  ·  étape {etape + 1} sur {etapes.Count}", $"  ·  step {etape + 1} of {etapes.Count}");
        titre.Text = L.T(e.Fr, e.En);
        consigne.Text = L.T(e.ConsigneFr, e.ConsigneEn);
        precedent.IsEnabled = etape > 0;
        MajBouton();

        // Starts on the choice matching the current setting
        choisi = Array.FindIndex(e.Choix, c => e.Pareil(c, courant));
        if (choisi < 0) choisi = 0;

        grille.Children.Clear();
        tuiles.Clear();
        grille.Columns = e.Choix.Length == 4 || e.Choix.Length == 2 ? 2 : 3;
        double l = grille.Columns == 2 ? 370 : 240;
        for (int i = 0; i < e.Choix.Length; i++)
        {
            int index = i;
            var p = new StackPanel { Margin = new Thickness(6) };
            var c = e.Choix[i];
            p.Children.Add(e.Vue == Vue.Gdi ? Apercu.TuileGdi(c, texte, l, 104) : Apercu.Tuile(c, texte, l, 104));
            p.Children.Add(new DockPanel
            {
                Margin = new Thickness(0, 4, 0, 0),
                Children =
                {
                    new TextBlock { Text = (i + 1).ToString(), FontSize = 15, Foreground = Ui.Pinceau("Texte.Bleu"), Margin = new Thickness(2, 0, 8, 0) },
                    new TextBlock { Text = e.Noms[i], Foreground = Ui.Pinceau("Texte.Gris"), VerticalAlignment = VerticalAlignment.Center },
                },
            });
            var b = new Border { Child = p, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Margin = new Thickness(2), Cursor = Cursors.Hand };
            b.MouseLeftButtonUp += (_, _) => Choisir(index);
            b.MouseEnter += (_, _) => { if (index != choisi) b.Background = Ui.Pinceau("Selection.Survol"); };
            b.MouseLeave += (_, _) => Colorer();
            tuiles.Add(b);
            grille.Children.Add(b);
        }
        Colorer();
    }

    // Windows 7 selection: light blue box with a blue border
    private void Colorer()
    {
        for (int i = 0; i < tuiles.Count; i++)
        {
            bool s = i == choisi;
            tuiles[i].Background = s ? new SolidColorBrush(Color.FromRgb(0xDC, 0xEB, 0xFC)) : Brushes.Transparent;
            tuiles[i].BorderBrush = s ? new SolidColorBrush(Color.FromRgb(0x7D, 0xA2, 0xCE)) : Brushes.Transparent;
        }
    }

    internal void Choisir(int i)
    {
        if (affichee == null) return;
        choisi = Math.Clamp(i, 0, affichee.Choix.Length - 1);
        courant = affichee.Prendre(courant, affichee.Choix[choisi]);
        Colorer();
        MajBouton();
    }

    // The number of steps can change with the choice (ClearType adds steps)
    private void MajBouton() => suivant.Content = etape < Etapes().Count - 1 ? L.T("Suivant >", "Next >") : L.T("Appliquer", "Apply");

    internal void Suivant()
    {
        if (affichee == null) return;
        courant = affichee.Prendre(courant, affichee.Choix[choisi]);
        if (etape >= Etapes().Count - 1)
        {
            Resultat = courant;
            DialogResult = true;
            return;
        }
        etape++;
        Afficher();
    }

    private void Precedent()
    {
        if (etape == 0) return;
        etape--;
        Afficher();
    }

    private void Touche(object s, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Left: case Key.Up: Choisir(choisi - (e.Key == Key.Up ? grille.Columns : 1)); break;
            case Key.Right: case Key.Down: Choisir(choisi + (e.Key == Key.Down ? grille.Columns : 1)); break;
            case Key.Back: Precedent(); break;
            case >= Key.D1 and <= Key.D6: Choisir(e.Key - Key.D1); break;
            case >= Key.NumPad1 and <= Key.NumPad6: Choisir(e.Key - Key.NumPad1); break;
            default: return;
        }
        e.Handled = true;
    }

    // Middle of the monitor being calibrated, in its own pixels
    private void Placer()
    {
        var h = new WindowInteropHelper(this).Handle;
        if (!GetWindowRect(h, out var r) || ecran.Largeur == 0) return;
        int l = r.Droite - r.Gauche, ht = r.Bas - r.Haut;
        SetWindowPos(h, IntPtr.Zero, ecran.X + (ecran.Largeur - l) / 2, ecran.Y + Math.Max(0, (ecran.Hauteur - ht) / 2), 0, 0, 0x0001 | 0x0004 /* NOSIZE | NOZORDER */);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect32 { public int Gauche, Haut, Droite, Bas; }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out Rect32 r);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr apres, int x, int y, int l, int ht, uint flags);
}
