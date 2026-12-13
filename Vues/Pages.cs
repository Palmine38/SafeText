// SafeText by Palmine (github.com/Palmine38)
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SafeText.Texte;

namespace SafeText.Vues;

// Base of the pages with previews: they are redrawn when the sample text changes
public abstract class VueApercus : ContentControl, IVue
{
    protected readonly List<Apercu> apercus = new();
    public virtual string? SousTitre => null;

    protected Apercu Garder(Apercu a)
    {
        apercus.Add(a);
        return a;
    }

    public void TexteEssaiChange()
    {
        foreach (var a in apercus) a.Redessiner();
    }

    // Preview in a thin Explorer frame, with a caption under it
    protected static Border Cadre(FrameworkElement contenu, string? legende = null, string? detail = null)
    {
        var p = new StackPanel();
        p.Children.Add(new Border { Style = Ui.Style("CadreMiniature"), Child = contenu, HorizontalAlignment = HorizontalAlignment.Left });
        if (legende != null) p.Children.Add(Ui.Texte(legende, 13, Ui.Pinceau("Texte.Bleu")));
        if (detail != null) p.Children.Add(Ui.Gris(detail, 11.5));
        return new Border { Child = p, Margin = new Thickness(0, 0, 14, 10) };
    }
}

// ===================================================================== Home
public sealed class VueAccueil : VueApercus
{
    public override string? SousTitre => L.T("Texte net sur écrans OLED", "Sharp text on OLED screens");

    public VueAccueil(MainWindow f)
    {
        var (defil, corps) = Ui.Page();
        Content = defil;
        var e = f.Ecran;
        var dalle = f.Dalle;
        var actuel = f.Actuel;
        var conseil = Reglage.Recommande(dalle);

        var zone = new Border { Style = Ui.Style("ZoneDepot"), Cursor = Cursors.Arrow, Margin = new Thickness(0, 12, 0, 6), BorderBrush = new SolidColorBrush(Color.FromRgb(0x7E, 0xA8, 0xD8)), BorderThickness = new Thickness(1) };
        var g = new DockPanel { HorizontalAlignment = HorizontalAlignment.Center };
        var logo = new Image { Source = new BitmapImage(new Uri("pack://application:,,,/Images/logo-256.png")), Width = 120, Height = 120, Margin = new Thickness(0, 0, 26, 0) };
        DockPanel.SetDock(logo, Dock.Left);
        g.Children.Add(logo);
        var droite = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 470 };
        var titre = new TextBlock { FontSize = 24, Foreground = Ui.Pinceau("Texte.Bleu"), TextWrapping = TextWrapping.Wrap };
        titre.Inlines.Add(new Run(L.T("Un texte net sur l'", "Sharp text on ")));
        titre.Inlines.Add(new Run("OLED") { Foreground = new LinearGradientBrush(Color.FromRgb(0xE0, 0x2F, 0x6B), Color.FromRgb(0x2F, 0x6B, 0xE0), 0) });
        droite.Children.Add(titre);
        droite.Children.Add(new TextBlock
        {
            Text = L.T("ClearType a été pensé pour les écrans LCD. Sur une dalle OLED, il laisse des franges colorées autour des lettres. SafeText règle le lissage pour votre dalle.",
                       "ClearType was made for LCD screens. On an OLED panel, it leaves color fringes around letters. SafeText sets smoothing for your panel."),
            TextWrapping = TextWrapping.Wrap, Foreground = Ui.Pinceau("Texte.Gris"), Margin = new Thickness(0, 6, 0, 14), LineHeight = 18,
        });
        droite.Children.Add(Ui.Ligne(Ui.Bouton(L.T("Lancer la calibration", "Start calibration"), f.LancerCalibration, "Ico.Calibrer", true),
                                     Ui.Bouton(L.T("Réglage conseillé", "Suggested setting"), f.AppliquerRecommande, "Ico.Ok", true)));
        g.Children.Add(droite);
        zone.Child = g;
        corps.Children.Add(zone);

        if (e == null) return;
        corps.Children.Add(Ui.Entete(L.T("Écran", "Screen")));
        var tuiles = Ui.ListeTuiles();
        tuiles.Items.Add(Ui.Tuile("Ico.Tableau", e.Nom, e.Resolution, e.Principal ? L.T("écran principal", "main monitor") : null, 250));
        tuiles.Items.Add(Ui.Tuile("Ico.LoupeEcran", dalle.Court(), L.T("Type de dalle", "Panel type"),
            f.Reglages.Dalles.ContainsKey(e.Chemin) ? L.T("choisi", "chosen") : e.DetectionSure ? L.T("détecté", "detected") : L.T("supposé · menu de l'écran pour changer", "guessed · change it in the monitor menu"), 250));
        bool libre = !dalle.Oled() || dalle == Dalle.WoledRgwb;
        tuiles.Items.Add(Ui.Tuile(libre || actuel.Gris ? "Ico.Ok" : "Ico.Attention", actuel.NomModernes(), L.T("Applis modernes", "Modern apps"),
            L.T($"contraste {actuel.Contraste}", $"contrast {actuel.Contraste}"), 220));
        // ClearType for classic apps on OLED is fine once chosen on purpose
        tuiles.Items.Add(Ui.Tuile(libre || !actuel.GdiClearType || f.Reglages.Origine != null ? "Ico.Ok" : "Ico.Attention", actuel.NomClassiques(), L.T("Applis classiques", "Classic apps"),
            actuel.GdiClearType ? "gamma " + (actuel.Gamma / 1000.0).ToString("0.0", L.Culture) : L.T("lettres calées sur les pixels", "letters snapped to pixels"), 230));
        tuiles.SelectionChanged += (_, _) => { if (tuiles.SelectedIndex == 1) f.Naviguer("souspixels"); else if (tuiles.SelectedIndex >= 2) f.Naviguer("reglages"); tuiles.SelectedIndex = -1; };
        corps.Children.Add(tuiles);

        corps.Children.Add(Ui.Entete(L.T("Aperçu", "Preview")));
        var ap = new WrapPanel();
        ap.Children.Add(Cadre(Garder(Apercu.Tuile(actuel, f.TexteEssai, 300)), L.T("Applis modernes · maintenant", "Modern apps · now"), actuel.ResumeModernes()));
        ap.Children.Add(Cadre(Garder(Apercu.Tuile(f.Propose, f.TexteEssai, 300)), L.T("Applis modernes · SafeText", "Modern apps · SafeText"), f.Propose.ResumeModernes()));
        ap.Children.Add(Cadre(Garder(Apercu.TuileGdi(actuel, f.TexteEssai, 300)), L.T("Applis classiques · maintenant", "Classic apps · now"), actuel.ResumeClassiques()));
        ap.Children.Add(Cadre(Garder(Apercu.TuileGdi(f.Propose, f.TexteEssai, 300)), L.T("Applis classiques · SafeText", "Classic apps · SafeText"), f.Propose.ResumeClassiques()));
        corps.Children.Add(ap);

        corps.Children.Add(Ui.Entete(L.T("Étapes", "Steps")));
        corps.Children.Add(Ui.Etape(1, L.T("Lancer la calibration", "Start the calibration"),
            L.T("Une fenêtre s'ouvre sur l'écran choisi.", "A window opens on the chosen screen.")));
        corps.Children.Add(Ui.Etape(2, L.T("Choisir", "Pick"),
            L.T("À chaque étape, cliquez sur le texte le plus net.", "At each step, click the sharpest text.")));
        corps.Children.Add(Ui.Etape(3, L.T("Appliqué", "Applied"),
            L.T("Le réglage est appliqué à Windows. Pas de droits administrateur.", "The setting is applied to Windows. No administrator rights.")));
    }
}

// ===================================================================== Calibrate
public sealed class VueCalibrer : VueApercus
{
    private readonly string? sousTitre;
    public override string? SousTitre => sousTitre;

    public VueCalibrer(MainWindow f)
    {
        var (defil, corps) = Ui.Page();
        Content = defil;
        if (f.Resultat is Reglage r)
        {
            sousTitre = L.T("Calibration terminée", "Calibration done");
            Resultat(f, corps, r);
            corps.Children.Add(Ui.Entete(L.T("Nouvelle calibration", "New calibration")));
        }
        else sousTitre = L.T("3 à 5 choix", "3 to 5 choices");

        corps.Children.Add(Ui.Astuce("Ico.Attention", new StackPanel
        {
            Children =
            {
                new TextBlock { Text = L.T("Avant de commencer", "Before you start"), FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 3) },
                Ui.Paragraphe(L.T("• Regardez l'écran à distance habituelle. Ne vous approchez pas.", "• Look at the screen from your usual distance. Don't lean in."), 2),
                Ui.Paragraphe(L.T("• Clavier : ← → choisir, Entrée suivant, Retour arrière précédent, Échap annuler.", "• Keyboard: ← → pick, Enter next, Backspace back, Esc cancel."), 0),
            },
        }));

        corps.Children.Add(Ui.Entete(L.T("Applis modernes (DirectWrite)", "Modern apps (DirectWrite)")));
        corps.Children.Add(Ui.Etape(1, L.T("Couleurs", "Colors"),
            L.T("Choisissez le texte sans franges colorées. Sur OLED : en général le gris.", "Pick the text without color fringes. On OLED: usually the grey one.")));
        corps.Children.Add(Ui.Etape(2, L.T("Intensité", "Strength"),
            L.T("ClearType seulement. Moins de couleur, moins de franges.", "ClearType only. Less color, fewer fringes.")));
        corps.Children.Add(Ui.Etape(3, L.T("Épaisseur", "Thickness"),
            L.T("Choisissez les lettres nettes sans être grasses.", "Pick letters that are sharp without being bold.")));
        corps.Children.Add(Ui.Entete(L.T("Applis classiques (GDI) : Explorateur, Panneau de configuration", "Classic apps (GDI): Explorer, Control Panel")));
        corps.Children.Add(Ui.Etape(4, L.T("Lissage", "Smoothing"),
            L.T("Gris : aucune frange, lettres calées sur les pixels. ClearType : espacement régulier, bords colorés.", "Grey: no fringe, letters snapped to pixels. ClearType: even spacing, colored edges.")));
        corps.Children.Add(Ui.Etape(5, L.T("Gamma", "Gamma"),
            L.T("ClearType seulement. Équilibre des traits fins et épais.", "ClearType only. Balance of thin and thick strokes.")));

        var b = Ui.Ligne(Ui.Bouton(L.T("Tout calibrer", "Calibrate all"), f.LancerCalibration, "Ico.Calibrer", true),
                         Ui.Bouton(L.T("Applis modernes seulement", "Modern apps only"), () => f.LancerCalibration(Partie.Modernes), null, true),
                         Ui.Bouton(L.T("Applis classiques seulement", "Classic apps only"), () => f.LancerCalibration(Partie.Classiques), null, true));
        b.Margin = new Thickness(2, 8, 0, 0);
        corps.Children.Add(b);
        corps.Children.Add(new TextBlock { Text = L.T("Une partie seule garde l'autre partie du réglage actuel.", "One part alone keeps the other part of the current setting."), Foreground = Ui.Pinceau("Texte.Gris"), Margin = new Thickness(2, 6, 0, 0) });
    }

    private void Resultat(MainWindow f, StackPanel corps, Reglage r)
    {
        var tete = new DockPanel { Margin = new Thickness(0, 12, 0, 4) };
        var ico = new Image { Source = Ui.Icone("Ico.Ok"), Width = 48, Height = 48, Margin = new Thickness(0, 0, 14, 0) };
        DockPanel.SetDock(ico, Dock.Left);
        tete.Children.Add(ico);
        var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        t.Children.Add(Ui.Texte(L.T("Texte calibré", "Text calibrated"), 19, Ui.Pinceau("Texte.Bleu")));
        t.Children.Add(new TextBlock
        {
            Text = L.T("Réglage appliqué. Les applis déjà ouvertes changent à leur redémarrage.", "Setting applied. Apps already open change when restarted."),
            TextWrapping = TextWrapping.Wrap, Foreground = Ui.Pinceau("Texte.Gris"), Margin = new Thickness(0, 2, 0, 0),
        });
        tete.Children.Add(t);
        corps.Children.Add(tete);

        corps.Children.Add(Ui.Entete(L.T("Valeurs", "Values")));
        var tuiles = Ui.ListeTuiles();
        tuiles.Items.Add(Ui.Tuile("Ico.Texte", r.NomModernes(), L.T("Applis modernes", "Modern apps"), r.Gris ? L.T("sans couleur", "no color") : L.T($"intensité {r.Couleur} %", $"strength {r.Couleur} %")));
        tuiles.Items.Add(Ui.Tuile("Ico.Graphique", r.Contraste.ToString(), L.T("Épaisseur", "Thickness"), L.T("applis modernes", "modern apps")));
        tuiles.Items.Add(Ui.Tuile("Ico.Activite", r.NomClassiques(), L.T("Applis classiques", "Classic apps"), r.GdiClearType ? "gamma " + (r.Gamma / 1000.0).ToString("0.0", L.Culture) : L.T("lettres calées sur les pixels", "letters snapped to pixels")));
        corps.Children.Add(tuiles);
        var ap = new WrapPanel();
        ap.Children.Add(Cadre(Garder(Apercu.Tuile(r, f.TexteEssai, 340)), L.T("Applis modernes", "Modern apps")));
        ap.Children.Add(Cadre(Garder(Apercu.TuileGdi(r, f.TexteEssai, 340)), L.T("Applis classiques", "Classic apps")));
        corps.Children.Add(ap);

        corps.Children.Add(Ui.Ligne(
            Ui.Bouton(L.T("Comparer avec ClearType", "Compare with ClearType"), () => f.Naviguer("comparer"), "Ico.Comparer", true),
            Ui.Bouton(L.T("Mes réglages", "My settings"), () => f.Naviguer("reglages"), "Ico.Reglages", true)));
    }
}

// ===================================================================== My settings
public sealed class VueReglages : VueApercus
{
    private readonly string? sousTitre;
    public override string? SousTitre => sousTitre;

    public VueReglages(MainWindow f)
    {
        var (defil, corps) = Ui.Page();
        Content = defil;
        var e = f.Ecran;
        var actuel = f.Actuel;
        sousTitre = L.T("Lissage du texte de Windows", "Windows text smoothing");
        f.AjouterAction(L.T("Ajusteur ClearType de Windows", "Windows ClearType Tuner"), () => MainWindow.Ouvrir("cttune.exe"));
        f.AjouterAction(L.T("Polices", "Fonts"), () => MainWindow.Ouvrir("ms-settings:fonts"));

        corps.Children.Add(Ui.Entete(L.T("Réglage utilisé par Windows", "Setting used by Windows")));
        var ligne = new DockPanel { Margin = new Thickness(2, 0, 0, 6) };
        var ico = new Image { Source = Ui.Icone("Ico.Texte"), Width = 32, Height = 32, Margin = new Thickness(0, 0, 10, 0) };
        DockPanel.SetDock(ico, Dock.Left);
        ligne.Children.Add(ico);
        var tp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        tp.Children.Add(Ui.Texte(L.T("Modernes : ", "Modern: ") + actuel.ResumeModernes(), 13, Ui.Pinceau("Texte.Bleu")));
        tp.Children.Add(Ui.Texte(L.T("Classiques : ", "Classic: ") + actuel.ResumeClassiques(), 13, Ui.Pinceau("Texte.Bleu")));
        tp.Children.Add(Ui.Gris(f.Reglages.Origine is Instantane o
            ? L.T($"Modifié par SafeText. Réglage d'origine gardé du {o.Date.ToString("g", L.Culture)}.", $"Changed by SafeText. Original setting kept from {o.Date.ToString("g", L.Culture)}.")
            : L.T("Réglage de Windows, non modifié par SafeText.", "Windows' setting, not changed by SafeText.")));
        ligne.Children.Add(tp);
        corps.Children.Add(ligne);
        if (f.Reglages.Origine != null)
        {
            var b = Ui.Bouton(L.T("Revenir au réglage d'origine", "Back to the original setting"), f.RevenirOrigine, "Ico.Actualiser");
            b.HorizontalAlignment = HorizontalAlignment.Left;
            b.Margin = new Thickness(44, 0, 0, 6);
            corps.Children.Add(b);
        }

        corps.Children.Add(Ui.Entete(L.T("Réglages prêts", "Ready-made settings")));
        Ligne(f, corps, actuel, "Ico.Ok", L.T($"Conseillé pour {f.Dalle.Court()}", $"Suggested for {f.Dalle.Court()}"), Reglage.Recommande(f.Dalle), null);
        var conseil = Reglage.Recommande(f.Dalle);
        if (!conseil.Equivaut(Reglage.GrisPartout))
            Ligne(f, corps, actuel, "Ico.Texte", L.T("Gris partout", "Grey everywhere"), Reglage.GrisPartout, null);
        // Keeps the modern apps part already chosen
        var mixte = (actuel.Gris ? actuel : Reglage.GrisPartout) with { Gdi = Structure.Rvb, Gamma = Reglage.GammaConseille };
        if (!conseil.Equivaut(mixte))
            Ligne(f, corps, actuel, "Ico.Texte", L.T("Modernes en gris, classiques en ClearType", "Modern in grey, classic in ClearType"), mixte, null);
        Ligne(f, corps, actuel, "Ico.Tableau", L.T("ClearType de Windows", "Windows' ClearType"), Reglage.ClearTypeWindows, null);

        Manuel(f, corps, actuel);

        corps.Children.Add(Ui.Entete(L.T("Mes calibrations", "My calibrations")));
        if (f.Reglages.Historique.Count == 0)
        {
            corps.Children.Add(Ui.Paragraphe(L.T("Aucune calibration.", "No calibration.")));
            corps.Children.Add(Ui.Ligne(Ui.Bouton(L.T("Lancer la calibration", "Start calibration"), f.LancerCalibration, "Ico.Calibrer", true)));
        }
        foreach (var h in f.Reglages.Historique)
        {
            string ecran = f.Ecrans.FirstOrDefault(x => x.Chemin == h.Ecran)?.Nom ?? L.T("autre écran", "other monitor");
            Ligne(f, corps, actuel, h.Calibre ? "Ico.Calibrer" : "Ico.Disque", $"{ecran} — {h.Dalle.Court()} — {h.Date.ToString("g", L.Culture)}", h.Reglage, () =>
            {
                f.Reglages.Historique.Remove(h);
                f.Reglages.Sauver();
                f.Naviguer("reglages");
            });
        }
    }

    // Each engine set apart, by hand, with its preview
    private void Manuel(MainWindow f, StackPanel corps, Reglage depart)
    {
        corps.Children.Add(Ui.Entete(L.T("Réglage manuel", "Manual setting")));
        var brouillon = depart;
        var grille = new Grid { Margin = new Thickness(2, 0, 0, 6) };
        grille.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grille.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        grille.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        Apercu apModernes = Garder(new Apercu(330, 100, s => Rendu.Dessiner(brouillon, s, 330, 100, d => Echantillons.Tuile(d, f.TexteEssai))));
        Apercu apClassiques = Garder(Apercu.TuileGdi(() => brouillon, f.TexteEssai, 330, 100));
        var appliquer = Ui.Bouton(L.T("Appliquer ce réglage", "Apply this setting"), () => { f.Appliquer(brouillon, false); f.Naviguer("reglages"); }, "Ico.Ok", true);
        ComboBox? intensite = null, gamma = null;

        void Maj()
        {
            if (intensite != null) intensite.IsEnabled = !brouillon.Gris;
            if (gamma != null) gamma.IsEnabled = brouillon.GdiClearType;
            apModernes.Redessiner();
            apClassiques.Redessiner();
            appliquer.IsEnabled = !f.EstApplique(brouillon);
        }

        StackPanel Ordres(Structure valeur, Action<Structure> choisir)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 6) };
            string groupe = Guid.NewGuid().ToString();
            foreach (var (s, t) in new[] { (Structure.Gris, L.T("Gris", "Grey")), (Structure.Rvb, L.T("ClearType RVB", "ClearType RGB")), (Structure.Bvr, L.T("ClearType BVR", "ClearType BGR")) })
            {
                var r = new RadioButton { Content = t, GroupName = groupe, IsChecked = s == valeur, Margin = new Thickness(0, 0, 14, 0) };
                r.Checked += (_, _) => { choisir(s); Maj(); };
                p.Children.Add(r);
            }
            return p;
        }

        ComboBox Liste(IEnumerable<string> textes, int index, Action<int> choisir)
        {
            var c = new ComboBox { Width = 130, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 6) };
            foreach (var t in textes) c.Items.Add(t);
            c.SelectedIndex = Math.Max(0, index);
            c.SelectionChanged += (_, _) => { choisir(c.SelectedIndex); Maj(); };
            return c;
        }

        static DockPanel Champ(string etiquette, FrameworkElement controle)
        {
            var d = new DockPanel();
            var t = new TextBlock { Text = etiquette, Width = 80, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 3, 0, 0) };
            DockPanel.SetDock(t, Dock.Left);
            d.Children.Add(t);
            d.Children.Add(controle);
            return d;
        }

        var gauche = new StackPanel();
        gauche.Children.Add(Ui.Texte(L.T("Applis modernes (DirectWrite)", "Modern apps (DirectWrite)"), 13, Ui.Pinceau("Texte.Bleu")));
        gauche.Children.Add(Ui.Gris(L.T("Navigateurs, Windows 11, Office", "Browsers, Windows 11, Office")));
        gauche.Children.Add(Ui.Lien(L.T("Calibrer cette partie", "Calibrate this part"), () => f.LancerCalibration(Partie.Modernes)));
        gauche.Children.Add(new Border { Height = 6 });
        gauche.Children.Add(Champ(L.T("Lissage", "Smoothing"), Ordres(brouillon.Gris ? Structure.Gris : brouillon.Structure,
            s => brouillon = s == Structure.Gris ? brouillon with { Structure = s, Couleur = 0 } : brouillon with { Structure = s, Couleur = brouillon.Couleur == 0 ? 100 : brouillon.Couleur })));
        intensite = Liste(new[] { "50 %", "100 %" }, brouillon.Couleur == 50 ? 0 : 1, i => brouillon = brouillon with { Couleur = i == 0 ? 50 : 100 });
        gauche.Children.Add(Champ(L.T("Intensité", "Strength"), intensite));
        gauche.Children.Add(Champ(L.T("Épaisseur", "Thickness"), Liste(Reglage.Contrastes.Select(c => c.ToString()), Array.IndexOf(Reglage.Contrastes, brouillon.Contraste), i => brouillon = brouillon with { Contraste = Reglage.Contrastes[i] })));
        gauche.Children.Add(Cadre(apModernes));
        grille.Children.Add(gauche);

        var droite = new StackPanel();
        Grid.SetColumn(droite, 2);
        droite.Children.Add(Ui.Texte(L.T("Applis classiques (GDI)", "Classic apps (GDI)"), 13, Ui.Pinceau("Texte.Bleu")));
        droite.Children.Add(Ui.Gris(L.T("Explorateur, Panneau de configuration, anciennes applis", "Explorer, Control Panel, older apps")));
        droite.Children.Add(Ui.Lien(L.T("Calibrer cette partie", "Calibrate this part"), () => f.LancerCalibration(Partie.Classiques)));
        droite.Children.Add(new Border { Height = 6 });
        droite.Children.Add(Champ(L.T("Lissage", "Smoothing"), Ordres(brouillon.Gdi, s => brouillon = brouillon with { Gdi = s })));
        gamma = Liste(Reglage.Gammas.Select(g => (g / 1000.0).ToString("0.0", L.Culture)), Array.IndexOf(Reglage.Gammas, brouillon.Gamma), i => brouillon = brouillon with { Gamma = Reglage.Gammas[i] });
        droite.Children.Add(Champ("Gamma", gamma));
        droite.Children.Add(new Border { Height = 31 });
        droite.Children.Add(Cadre(apClassiques));
        grille.Children.Add(droite);

        corps.Children.Add(grille);
        appliquer.HorizontalAlignment = HorizontalAlignment.Left;
        appliquer.Margin = new Thickness(2, 0, 0, 10);
        corps.Children.Add(appliquer);
        Maj();
    }

    private static void Ligne(MainWindow f, StackPanel corps, Reglage actuel, string icone, string titre, Reglage r, Action? supprimer)
    {
        bool applique = f.EstApplique(r);
        var g = new DockPanel { Margin = new Thickness(2, 2, 0, 8) };
        var i = new Image { Source = Ui.Icone(applique ? "Ico.Ok" : icone), Width = 32, Height = 32, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Top };
        DockPanel.SetDock(i, Dock.Left);
        g.Children.Add(i);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(actions, Dock.Right);
        if (!applique)
            actions.Children.Add(Ui.Bouton(L.T("Appliquer", "Apply"), () => { f.Appliquer(r, false); f.Naviguer("reglages"); }));
        if (supprimer != null)
            actions.Children.Add(Ui.Bouton(L.T("Supprimer", "Delete"), supprimer));
        g.Children.Add(actions);
        var txt = new StackPanel();
        txt.Children.Add(Ui.Texte(titre + (applique ? L.T("  (appliqué)", "  (applied)") : ""), 13, Ui.Pinceau("Texte.Bleu"), applique ? FontWeights.SemiBold : null));
        txt.Children.Add(Ui.Gris(L.T("Modernes : ", "Modern: ") + r.ResumeModernes()));
        txt.Children.Add(Ui.Gris(L.T("Classiques : ", "Classic: ") + r.ResumeClassiques()));
        g.Children.Add(txt);
        corps.Children.Add(g);
    }
}

// ===================================================================== Test
public sealed class VueTest : VueApercus
{
    public override string? SousTitre => L.T("Le texte avec le réglage actuel de Windows", "Text with Windows' current setting");

    public VueTest(MainWindow f)
    {
        var (defil, corps) = Ui.Page();
        Content = defil;
        double h = Echantillons.HauteurFeuille, l = 420;
        f.AjouterAction(L.T("Actualiser", "Refresh"), () => f.Naviguer("test"));

        corps.Children.Add(new TextBlock
        {
            Text = L.T("Regardez à distance habituelle : les lettres doivent être nettes, sans liseré rouge, vert ou bleu.", "Look from your usual distance: letters should be sharp, with no red, green or blue edges."),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 12, 0, 6), LineHeight = 18,
        });

        corps.Children.Add(Ui.Entete(L.T("Applis modernes (DirectWrite) : navigateurs, Windows 11, Office", "Modern apps (DirectWrite): browsers, Windows 11, Office")));
        var m = new WrapPanel();
        foreach (bool sombre in new[] { false, true })
            m.Children.Add(Cadre(Garder(new Apercu(l, h, s => Rendu.Dessiner(f.Actuel, s, l, h, d => Echantillons.Feuille(d, f.TexteEssai, sombre))))));
        corps.Children.Add(m);

        corps.Children.Add(Ui.Entete(L.T("Applis classiques (GDI) : dessiné par Windows lui-même", "Classic apps (GDI): drawn by Windows itself")));
        var c = new WrapPanel();
        foreach (bool sombre in new[] { false, true })
            c.Children.Add(Cadre(Garder(new Apercu(l, h, s => Rendu.Gdi(s, l, h, Echantillons.FeuilleGdi(f.TexteEssai, sombre))))));
        corps.Children.Add(c);

        corps.Children.Add(Ui.Entete(L.T($"Loupe : ce que la dalle {f.Dalle.Court()} allume", $"Magnifier: what the {f.Dalle.Court()} panel lights")));
        corps.Children.Add(Cadre(Garder(Apercu.Loupe(() => f.Actuel, () => f.Dalle, Mot(f.TexteEssai)))));
    }

    public static string Mot(string t) => t.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(m => m.Length >= 4) ?? t;
}

// ===================================================================== ClearType / SafeText
public sealed class VueComparer : VueApercus
{
    public override string? SousTitre => L.T("ClearType à gauche, SafeText à droite. Déplacez la souris.", "ClearType left, SafeText right. Move the mouse.");

    public VueComparer(MainWindow f)
    {
        var (defil, corps) = Ui.Page();
        Content = defil;
        var propose = f.Propose;
        double l = 640, h = Echantillons.HauteurFeuille;

        corps.Children.Add(Ui.Entete(L.T($"Applis modernes · SafeText : {propose.ResumeModernes()}", $"Modern apps · SafeText: {propose.ResumeModernes()}")));
        foreach (bool sombre in new[] { true, false })
            corps.Children.Add(Cadre(Rideau(
                Garder(new Apercu(l, h, s => Rendu.Dessiner(Reglage.ClearTypeWindows, s, l, h, d => Echantillons.Feuille(d, f.TexteEssai, sombre)))),
                Garder(new Apercu(l, h, s => Rendu.Dessiner(f.Propose, s, l, h, d => Echantillons.Feuille(d, f.TexteEssai, sombre)))),
                l, h)));

        // Classic apps: drawn by GDI itself, with each setting
        corps.Children.Add(Ui.Entete(L.T($"Applis classiques · SafeText : {propose.ResumeClassiques()}", $"Classic apps · SafeText: {propose.ResumeClassiques()}")));
        foreach (bool sombre in new[] { true, false })
            corps.Children.Add(Cadre(Rideau(
                Garder(new Apercu(l, h, s => Rendu.Gdi(Reglage.ClearTypeWindows, s, l, h, Echantillons.FeuilleGdi(f.TexteEssai, sombre)))),
                Garder(new Apercu(l, h, s => Rendu.Gdi(f.Propose, s, l, h, Echantillons.FeuilleGdi(f.TexteEssai, sombre)))),
                l, h)));

        string mot = VueTest.Mot(f.TexteEssai);
        corps.Children.Add(Ui.Entete(L.T($"Loupe sur la dalle {f.Dalle.Court()} · applis modernes", $"Magnified on the {f.Dalle.Court()} panel · modern apps")));
        corps.Children.Add(Cadre(Garder(Apercu.Loupe(() => Reglage.ClearTypeWindows, () => f.Dalle, mot)), "ClearType", L.T("Couleurs sur les bords : franges", "Colors on the edges: fringes")));
        corps.Children.Add(Cadre(Garder(Apercu.Loupe(() => f.Propose, () => f.Dalle, mot)), "SafeText", f.Propose.ResumeModernes()));
        corps.Children.Add(Ui.Entete(L.T($"Loupe sur la dalle {f.Dalle.Court()} · applis classiques", $"Magnified on the {f.Dalle.Court()} panel · classic apps")));
        corps.Children.Add(Cadre(Garder(Apercu.LoupeGdi(() => Reglage.ClearTypeWindows, () => f.Dalle, mot)), "ClearType", Reglage.ClearTypeWindows.ResumeClassiques()));
        corps.Children.Add(Cadre(Garder(Apercu.LoupeGdi(() => f.Propose, () => f.Dalle, mot)), "SafeText", f.Propose.ResumeClassiques()));
        corps.Children.Add(Ui.Ligne(Ui.Bouton(L.T("Appliquer SafeText", "Apply SafeText"), () => { f.Appliquer(f.Propose, false); f.Naviguer("comparer"); }, "Ico.Ok", true),
                                    Ui.Bouton(L.T("Lancer la calibration", "Start calibration"), f.LancerCalibration, "Ico.Calibrer", true)));
    }

    // Two pictures on top of each other; the mouse moves the border between them
    private static FrameworkElement Rideau(Apercu gauche, Apercu droite, double l, double h)
    {
        var g = new Grid { Width = l, Height = h, ClipToBounds = true, Cursor = Cursors.SizeWE };
        g.Children.Add(gauche);
        var coupe = new RectangleGeometry(new Rect(l / 2, 0, l / 2, h));
        droite.Clip = coupe;
        g.Children.Add(droite);
        var trait = new Border { Width = 1, Background = new SolidColorBrush(Color.FromRgb(0x3D, 0x8E, 0xE0)), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(l / 2, 0, 0, 0) };
        g.Children.Add(trait);
        var etiquetteG = Etiquette("ClearType", HorizontalAlignment.Left);
        var etiquetteD = Etiquette("SafeText", HorizontalAlignment.Right);
        g.Children.Add(etiquetteG);
        g.Children.Add(etiquetteD);
        g.MouseMove += (_, e) =>
        {
            double x = Math.Round(Math.Clamp(e.GetPosition(g).X, 0, l));
            coupe.Rect = new Rect(x, 0, l - x, h);
            trait.Margin = new Thickness(x, 0, 0, 0);
        };
        return g;
    }

    private static Border Etiquette(string t, HorizontalAlignment a) => new()
    {
        HorizontalAlignment = a,
        VerticalAlignment = VerticalAlignment.Bottom,
        Margin = new Thickness(6),
        Padding = new Thickness(6, 1, 6, 2),
        CornerRadius = new CornerRadius(2),
        Background = new SolidColorBrush(Color.FromArgb(0xD8, 0x1E, 0x39, 0x5B)),
        IsHitTestVisible = false,
        Child = new TextBlock { Text = t, Foreground = Brushes.White, FontSize = 11 },
    };
}

// ===================================================================== Subpixels
public sealed class VueSousPixels : VueApercus
{
    public override string? SousTitre => L.T("Ce que chaque dalle allume, agrandi 12 fois", "What each panel lights, magnified 12 times");

    private Dalle dalle;
    private Reglage reglage;

    public VueSousPixels(MainWindow f)
    {
        dalle = f.Dalle;
        reglage = Reglage.ClearTypeWindows;
        var (defil, corps) = Ui.Page();
        Content = defil;
        string mot = VueTest.Mot(f.TexteEssai);

        corps.Children.Add(new TextBlock
        {
            Text = L.T("ClearType colore le bord des lettres en supposant des bandes rouge, verte, bleue. Une dalle OLED range ses points autrement : les couleurs tombent au mauvais endroit et forment des franges.",
                       "ClearType colors the edges of letters assuming red, green, blue stripes. An OLED panel lays out its dots differently: the colors land in the wrong place and make fringes."),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 12, 0, 6), LineHeight = 18,
        });

        var loupe = Garder(Apercu.Loupe(() => reglage, () => dalle, mot));
        var description = Ui.Gris("");
        void Maj()
        {
            loupe.Redessiner();
            description.Text = dalle switch
            {
                Dalle.Woled => L.T("Rouge, blanc, bleu, vert. Aucun ordre ClearType ne correspond : gris pour les applis modernes. Applis classiques : ClearType RVB gamma 1.8, le moins de franges.", "Red, white, blue, green. No ClearType order matches: grey for modern apps. Classic apps: ClearType RGB gamma 1.8, the fewest fringes."),
                Dalle.WoledRgwb => L.T("Rouge, vert, blanc, bleu. Proche du RVB : ClearType RVB à 50 % possible.", "Red, green, white, blue. Close to RGB: ClearType RGB at 50 % works."),
                Dalle.QdOled => L.T("Triangle : vert en haut, rouge et bleu en bas. Aucun ordre ClearType ne correspond : gris conseillé.", "Triangle: green on top, red and blue below. No ClearType order matches: grey suggested."),
                Dalle.LcdBvr => L.T("Bandes bleu, vert, rouge : ClearType BVR.", "Blue, green, red stripes: ClearType BGR."),
                _ => L.T("Bandes rouge, vert, bleu : ce que ClearType attend.", "Red, green, blue stripes: what ClearType expects."),
            };
        }

        corps.Children.Add(Ui.Entete(L.T("Dalle", "Panel")));
        corps.Children.Add(Choix(Dalles.Toutes.Select(d => (d.Court(), (Action)(() => { dalle = d; Maj(); }), d == dalle)).ToArray()));
        corps.Children.Add(Ui.Entete(L.T("Lissage", "Smoothing")));
        corps.Children.Add(Choix(
            ("ClearType RVB", () => { reglage = Reglage.ClearTypeWindows; Maj(); }, true),
            (L.T("ClearType BVR", "ClearType BGR"), () => { reglage = Reglage.ClearTypeWindows with { Structure = Structure.Bvr }; Maj(); }, false),
            (L.T("ClearType RVB 50 %", "ClearType RGB 50 %"), () => { reglage = Reglage.ClearTypeWindows with { Couleur = 50 }; Maj(); }, false),
            (L.T("Gris", "Grey"), () => { reglage = Reglage.GrisPartout; Maj(); }, false),
            (L.T("Mon réglage", "My setting"), () => { reglage = f.Propose; Maj(); }, false)));
        corps.Children.Add(new Border { Height = 8 });
        corps.Children.Add(Cadre(loupe));
        corps.Children.Add(description);
        Maj();
    }

    // Row of radio buttons
    private static StackPanel Choix(params (string texte, Action action, bool coche)[] choix)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0, 0, 4) };
        string groupe = Guid.NewGuid().ToString();
        foreach (var (texte, action, coche) in choix)
        {
            var r = new RadioButton { Content = texte, GroupName = groupe, IsChecked = coche, Margin = new Thickness(0, 0, 16, 0) };
            r.Checked += (_, _) => action();
            p.Children.Add(r);
        }
        return p;
    }
}
