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
// same text drawn several ways, 1:1; the user clicks the sharpest. Like Windows' ClearType
// Tuner, but with grey smoothing, contrast and the OLED panels in mind.
public sealed class FenetreCalibration : FenetreAero
{
    // How a step's choices are drawn
    private enum Vue { DirectWrite, Gdi, ClearType }

    private sealed record Etape(string Fr, string En, string ConsigneFr, string ConsigneEn, Reglage[] Choix, string[] Noms, Vue Vue = Vue.DirectWrite);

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

    public FenetreCalibration(Ecran ecran, Dalle dalle, Reglage depart, string texte)
    {
        this.ecran = ecran;
        this.dalle = dalle;
        this.texte = texte;
        courant = depart;
        Title = "SafeText - " + L.T("Calibration", "Calibration");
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

    // Steps depend on the first answer: grey needs no strength or gamma
    private List<Etape> Etapes()
    {
        var l = new List<Etape>
        {
            new("Couleurs", "Colors",
                "Cliquez sur le texte le plus net, sans franges colorées autour des lettres.",
                "Click the sharpest text, with no color fringes around the letters.",
                new[]
                {
                    courant with { Structure = Structure.Gris, Couleur = 0 },
                    courant with { Structure = Structure.Rvb, Couleur = 100 },
                    courant with { Structure = Structure.Bvr, Couleur = 100 },
                },
                new[] { L.T("gris", "grey"), L.T("ClearType RVB", "ClearType RGB"), L.T("ClearType BVR", "ClearType BGR") }),
        };
        if (courant.Gris)
            l.Add(new("Applis classiques", "Classic apps",
                "Explorateur et anciennes applis, dessinés ici par Windows lui-même. Choisissez le plus net.",
                "Explorer and older apps, drawn here by Windows itself. Pick the sharpest.",
                new[] { courant with { ClassiquesClearType = false }, courant with { ClassiquesClearType = true } },
                new[] { L.T("gris : aucune frange, lettres calées sur les pixels", "grey: no fringe, letters snapped to pixels"), L.T("ClearType : espacement régulier, franges légères", "ClearType: even spacing, slight fringes") },
                Vue.Gdi));
        if (!courant.Gris)
            l.Add(new("Intensité des couleurs", "Color strength",
                "Moins de couleur réduit les franges. Choisissez le plus net.",
                "Less color means smaller fringes. Pick the sharpest.",
                new[] { courant with { Couleur = 100 }, courant with { Couleur = 50 } },
                new[] { "100 %", "50 %" }));
        l.Add(new("Épaisseur", "Thickness",
            "Choisissez les lettres les plus nettes, ni pâles ni grasses.",
            "Pick the sharpest letters, neither faint nor bold.",
            Reglage.Contrastes.Select(c => courant with { Contraste = c }).ToArray(),
            Reglage.Contrastes.Select(c => L.T("contraste ", "contrast ") + c).ToArray()));
        if (courant.GdiClearType)
            l.Add(new("Gamma", "Gamma",
                "ClearType des applis classiques. Choisissez le texte le plus régulier.",
                "ClearType of classic apps. Pick the most even text.",
                Reglage.Gammas.Select(g => courant with { Gamma = g }).ToArray(),
                Reglage.Gammas.Select(g => "gamma " + (g / 1000.0).ToString("0.0", L.Culture)).ToArray(),
                Vue.ClearType));
        return l;
    }

    private void Afficher()
    {
        var etapes = Etapes();
        etape = Math.Clamp(etape, 0, etapes.Count - 1);
        var e = etapes[etape];
        affichee = e;
        numero.Text = L.T($"Étape {etape + 1} sur {etapes.Count}", $"Step {etape + 1} of {etapes.Count}");
        titre.Text = L.T(e.Fr, e.En);
        consigne.Text = L.T(e.ConsigneFr, e.ConsigneEn);
        precedent.IsEnabled = etape > 0;
        suivant.Content = etape < etapes.Count - 1 ? L.T("Suivant >", "Next >") : L.T("Appliquer", "Apply");

        // Starts on the choice matching the current setting
        choisi = Array.FindIndex(e.Choix, c => c.Equivaut(courant) && c.ClassiquesClearType == courant.ClassiquesClearType);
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
            p.Children.Add(e.Vue switch
            {
                Vue.Gdi => Apercu.TuileGdi(c.ClassiquesClearType, texte, l, 104),
                // GDI's gamma is one setting for all of Windows: DirectWrite stands in for it
                Vue.ClearType when c.Gris => Apercu.Tuile(c with { Structure = Structure.Rvb, Couleur = 100 }, texte, l, 104),
                _ => Apercu.Tuile(c, texte, l, 104),
            });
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
        courant = affichee.Choix[choisi];
        Colorer();
    }

    internal void Suivant()
    {
        if (affichee == null) return;
        courant = affichee.Choix[choisi];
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
