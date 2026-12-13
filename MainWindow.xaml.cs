// SafeText by Palmine (github.com/Palmine38)
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using SafeText.Aero;
using SafeText.Texte;
using SafeText.Vues;

namespace SafeText;

public sealed class ElementNav
{
    public string Titre { get; init; } = "";
    public ImageSource? Icone { get; init; }
    public string Cle { get; init; } = "";
    public Thickness Retrait { get; init; }
    public bool Groupe { get; init; }
}

public sealed record DefPage(string Cle, string Fr, string En, string Section, string Icone)
{
    public string Titre => L.T(Fr, En);
}

// What a page can tell the window
public interface IVue
{
    string? SousTitre => null;
    void TexteEssaiChange() { }
}

public partial class MainWindow : FenetreAero
{
    public static readonly (string cle, string fr, string en, string icone)[] Sections =
    {
        ("calibration", "Calibration", "Calibration", "Ico.Calibration"),
        ("tester", "Tester", "Test", "Ico.Ok"),
        ("comparer", "Comparer", "Compare", "Ico.Image"),
        ("infos", "Infos", "Info", "Ico.Infos"),
    };

    public static readonly DefPage[] Pages =
    {
        new("accueil", "Accueil", "Home", "calibration", "Ico.Etoile"),
        new("calibrer", "Calibrer le texte", "Calibrate text", "calibration", "Ico.Calibrer"),
        new("reglages", "Mes réglages", "My settings", "calibration", "Ico.Reglages"),
        new("test", "Tester le texte", "Test text", "tester", "Ico.Texte"),
        new("comparer", "ClearType / SafeText", "ClearType / SafeText", "comparer", "Ico.Comparer"),
        new("souspixels", "Sous-pixels", "Subpixels", "comparer", "Ico.LoupeEcran"),
        new("comment", "Comment ça marche", "How it works", "infos", "Ico.Exporter"),
        new("aide", "Aide", "Help", "infos", "Ico.Aide"),
    };

    public readonly Reglages Reglages = Reglages.Charger();
    private readonly List<ElementNav> elements = new();
    private readonly List<string> historique = new();
    private int position = -1;
    private bool navigationInterne;
    private DefPage page = Pages[0];
    private readonly DispatcherTimer saisie = new() { Interval = TimeSpan.FromMilliseconds(250) };

    public List<Ecran> Ecrans { get; private set; } = new();
    public Ecran? Ecran { get; private set; }
    // Setting applied by the calibration of this session (shown on the "Calibrate" page)
    public Reglage? Resultat { get; private set; }

    public static MainWindow Instance { get; private set; } = null!;

    public MainWindow()
    {
        Instance = this;
        L.Choisir(Reglages.Langue);
        InitializeComponent();
        ActualiserEcrans();
        AppliquerLangue();
        ChampEssai.Text = Reglages.TexteEssai ?? "";
        saisie.Tick += (_, _) =>
        {
            saisie.Stop();
            Reglages.TexteEssai = string.IsNullOrWhiteSpace(ChampEssai.Text) ? null : ChampEssai.Text;
            Reglages.Sauver();
            (Page.Content as IVue)?.TexteEssaiChange();
        };

        PreviewKeyDown += Touches;
        // Settings changed elsewhere (ClearType Text Tuner, monitor plugged...) are picked up
        // when the window comes back
        Activated += (_, _) => { if (!occupe) { ActualiserEcrans(); MajDetails(); } };
        Loaded += (_, _) =>
        {
            if (App.DossierCapture is string dossier) { _ = Capturer(dossier); return; }
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "--page");
            Naviguer(i >= 0 && i + 1 < args.Length ? args[i + 1] : "accueil");
            int j = Array.IndexOf(args, "--lancer");
            // --lancer calibration | modernes | classiques
            if (j >= 0 && j + 1 < args.Length && args[j + 1] is "calibration" or "modernes" or "classiques")
            {
                var partie = args[j + 1] == "modernes" ? Partie.Modernes : args[j + 1] == "classiques" ? Partie.Classiques : Partie.Tout;
                Dispatcher.BeginInvoke(() => LancerCalibration(partie), DispatcherPriority.ApplicationIdle);
            }
        };
    }

    public ImageSource Icone(string cle) => (ImageSource)FindResource(cle);

    // Text shown in the previews: the user's own, or a sentence that shows every problem
    public string TexteEssai => Reglages.TexteEssai ?? L.T("Portez ce vieux whisky au juge blond qui fume. Illisible ? il1| rn m 0O 123",
                                                          "The quick brown fox jumps over the lazy dog. Illegible? il1| rn m 0O 123");

    // ---------- Monitors ----------
    public void ActualiserEcrans()
    {
        string? choisi = Ecran?.Chemin ?? Reglages.Ecran;
        Ecrans = Texte.Ecrans.Lister();
        Ecran = Ecrans.FirstOrDefault(e => e.Chemin == choisi && !string.IsNullOrEmpty(choisi))
            ?? Ecrans.FirstOrDefault(e => e.Detectee.Oled())
            ?? Ecrans.FirstOrDefault();
        TexteEcran.Text = Ecran?.Nom ?? L.T("Aucun écran", "No monitor");
        MajBandeau();
    }

    public Dalle Dalle => Ecran == null ? Dalle.LcdRvb : Reglages.Dalles.TryGetValue(Ecran.Chemin, out var d) ? d : Ecran.Detectee;

    // What Windows uses now
    public Reglage Actuel => Lissage.Lire(Ecrans.FirstOrDefault(e => e.Principal) ?? Ecran);

    // Applied everywhere: modern apps and classic apps agree with it
    public bool EstApplique(Reglage r) => r.Equivaut(Actuel);

    public string ResumeActuel() => Actuel.Resume();

    // The setting SafeText offers: the last one applied for this monitor, or the panel's preset
    public Reglage Propose => Reglages.Historique.FirstOrDefault(h => h.Ecran == Ecran?.Chemin)?.Reglage ?? Reglage.Recommande(Dalle);

    public void ChoisirEcran(Ecran e)
    {
        Ecran = e;
        Reglages.Ecran = e.Chemin;
        Reglages.Sauver();
        ActualiserEcrans();
        Afficher(historique[position]);
    }

    public void ChoisirDalle(Dalle d)
    {
        if (Ecran == null) return;
        Reglages.Dalles[Ecran.Chemin] = d;
        Reglages.Sauver();
        ActualiserEcrans();
        Afficher(historique[position]);
    }

    private void MenuEcran_Click(object sender, RoutedEventArgs e)
    {
        ActualiserEcrans();
        var menu = new ContextMenu { PlacementTarget = (UIElement)sender, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var ec in Ecrans)
        {
            var item = new MenuItem
            {
                Header = $"{ec.Nom}  —  {ec.Resolution}" + (ec.Principal ? L.T("  (principal)", "  (main)") : ""),
                IsChecked = ec == Ecran,
                Icon = new Image { Source = Icone("Ico.Tableau"), Width = 16, Height = 16 },
            };
            item.Click += (_, _) => ChoisirEcran(ec);
            menu.Items.Add(item);
        }
        if (Ecran != null)
        {
            menu.Items.Add(new Separator());
            var type = new MenuItem { Header = L.T("Type de dalle", "Panel type"), Icon = new Image { Source = Icone("Ico.LoupeEcran"), Width = 16, Height = 16 } };
            foreach (var d in Dalles.Toutes)
            {
                var item = new MenuItem { Header = d.Nom() + (d == Ecran.Detectee ? L.T("  (détecté)", "  (detected)") : ""), IsChecked = d == Dalle };
                item.Click += (_, _) => ChoisirDalle(d);
                type.Items.Add(item);
            }
            menu.Items.Add(type);
        }
        menu.IsOpen = true;
    }

    private void MajBandeau()
    {
        string? t = null;
        var a = Actuel;
        if (Ecran == null) t = L.T("Aucun écran trouvé.", "No monitor found.");
        else if (Dalle.Oled() && !a.Gris && !(Dalle == Dalle.WoledRgwb && a.Structure == Structure.Rvb))
            t = L.T("ClearType crée des franges colorées sur cette dalle OLED. Lancez la calibration.", "ClearType makes color fringes on this OLED panel. Start the calibration.");
        else if (Dalle.Oled() && Dalle != Dalle.WoledRgwb && a.GdiClearType && Reglages.Origine == null)
            t = L.T("Les applis classiques utilisent encore ClearType : franges colorées sur cette dalle OLED.", "Classic apps still use ClearType: color fringes on this OLED panel.");
        else if (!Ecran.Principal && Ecrans.Count > 1)
            t = L.T("Windows applique le réglage de l'écran principal à tous les écrans.", "Windows uses the main monitor's setting on every monitor.");
        Bandeau.Visibility = t == null ? Visibility.Collapsed : Visibility.Visible;
        TexteBandeau.Text = t ?? "";
    }

    // ---------- Language ----------
    private void AppliquerLangue()
    {
        Title = "SafeText";
        Precedent.ToolTip = L.T("Précédent (Alt+Gauche)", "Back (Alt+Left)");
        Suivant.ToolTip = L.T("Suivant (Alt+Droite)", "Forward (Alt+Right)");
        BoutonRecents.ToolTip = L.T("Pages récentes", "Recent pages");
        BoutonActualiser.ToolTip = L.T("Actualiser (F5)", "Refresh (F5)");
        TexteEssaiVide.Text = L.T("Taper un texte d'essai...", "Type a sample text...");
        TexteCalibrer.Text = L.T("Lancer la calibration", "Start calibration");
        TexteComparer.Text = L.T("Comparer avec ClearType", "Compare with ClearType");
        TexteRecommande.Text = L.T("Réglage conseillé", "Suggested setting");
        TexteAjusteur.Text = L.T("Ajusteur ClearType", "ClearType Tuner");
        BoutonLangue.Content = L.T("English", "Français");
        BoutonAPropos.ToolTip = L.T("À propos de SafeText", "About SafeText");
        ActualiserEcrans();
        ConstruireNavigation();
    }

    private void Langue_Click(object sender, RoutedEventArgs e)
    {
        Reglages.Langue = L.En ? "fr" : "en";
        Reglages.Sauver();
        L.Choisir(Reglages.Langue);
        AppliquerLangue();
        if (position >= 0) Afficher(historique[position]);
    }

    private void ChampEssai_TextChanged(object sender, TextChangedEventArgs e)
    {
        TexteEssaiVide.Visibility = ChampEssai.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        saisie.Stop();
        saisie.Start();
    }

    // ---------- Navigation pane ----------
    private void ConstruireNavigation()
    {
        elements.Clear();
        foreach (var (cle, fr, en, icone) in Sections)
        {
            var pages = Pages.Where(p => p.Section == cle).ToList();
            elements.Add(new ElementNav { Titre = L.T(fr, en), Icone = Icone(icone), Cle = pages[0].Cle, Groupe = true });
            foreach (var p in pages)
                elements.Add(new ElementNav { Titre = p.Titre, Icone = Icone(p.Icone), Cle = p.Cle, Retrait = new Thickness(18, 0, 0, 0) });
        }
        navigationInterne = true;
        Navigation.ItemsSource = null;
        Navigation.ItemsSource = elements;
        Navigation.SelectedItem = elements.FirstOrDefault(e => e.Cle == page.Cle && !e.Groupe);
        navigationInterne = false;
        Navigation.ItemContainerGenerator.StatusChanged += (_, _) =>
        {
            foreach (var e in elements.Where(e => e.Groupe && e != elements[0]))
                if (Navigation.ItemContainerGenerator.ContainerFromItem(e) is ListBoxItem li) li.Margin = new Thickness(0, 12, 0, 0);
        };
    }

    private void Navigation_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (navigationInterne || Navigation.SelectedItem is not ElementNav el) return;
        Naviguer(el.Cle);
    }

    // ---------- Pages ----------
    public static DefPage Def(string cle) => Pages.FirstOrDefault(p => p.Cle == cle) ?? Pages[0];

    public void Naviguer(string cle)
    {
        cle = Def(cle).Cle;
        if (position >= 0 && historique[position] == cle) { Afficher(cle); return; }
        historique.RemoveRange(position + 1, historique.Count - position - 1);
        historique.Add(cle);
        position = historique.Count - 1;
        Afficher(cle);
    }

    private void Afficher(string cle)
    {
        page = Def(cle);
        Precedent.IsEnabled = position > 0;
        Suivant.IsEnabled = position < historique.Count - 1;

        navigationInterne = true;
        Navigation.SelectedItem = elements.FirstOrDefault(e => e.Cle == page.Cle && !e.Groupe);
        navigationInterne = false;

        ActionsPage.Children.Clear();
        FrameworkElement contenu = page.Cle switch
        {
            "calibrer" => new VueCalibrer(this),
            "reglages" => new VueReglages(this),
            "test" => new VueTest(this),
            "comparer" => new VueComparer(this),
            "souspixels" => new VueSousPixels(this),
            "comment" => new VueTexte(this, "comment"),
            "aide" => new VueTexte(this, "aide"),
            _ => new VueAccueil(this),
        };
        Page.Content = contenu;
        TitrePage.Text = page.Titre;
        SousTitrePage.Text = (contenu as IVue)?.SousTitre ?? "";
        SousTitrePage.Visibility = string.IsNullOrEmpty(SousTitrePage.Text) ? Visibility.Collapsed : Visibility.Visible;
        IconeAdresse.Source = Icone(page.Icone);
        MajFilAriane();
        MajDetails();
    }

    public void AjouterAction(string texte, Action action)
    {
        if (ActionsPage.Children.Count > 0) ActionsPage.Children.Add(new TextBlock { Text = "|", Foreground = Ui.Pinceau("Texte.Gris"), Margin = new Thickness(6, 0, 6, 0) });
        var b = new Button { Style = (Style)FindResource("Lien"), Content = texte };
        b.Click += (_, _) => action();
        ActionsPage.Children.Add(b);
    }

    private void MajFilAriane()
    {
        FilAriane.Children.Clear();
        void Partie(string texte, string? cle, string? menu)
        {
            var chevron = new Button { Style = (Style)FindResource("BoutonAdresse"), Padding = new Thickness(3, 0, 3, 0), Content = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 L4,3.5 L0,7 Z"), Fill = Brushes.Black } };
            chevron.Click += (_, _) => MenuSection(chevron, menu);
            FilAriane.Children.Add(chevron);
            var b = new Button { Style = (Style)FindResource("BoutonAdresse"), Content = texte, Padding = new Thickness(4, 0, 4, 0) };
            if (cle != null) b.Click += (_, _) => Naviguer(cle);
            FilAriane.Children.Add(b);
        }
        var s = Sections.First(x => x.cle == page.Section);
        Partie("SafeText", "accueil", null);
        Partie(L.T(s.fr, s.en), Pages.First(p => p.Section == s.cle).Cle, s.cle);
        Partie(page.Titre, null, s.cle);
    }

    private void MenuSection(FrameworkElement ancre, string? section)
    {
        var menu = new ContextMenu { PlacementTarget = ancre, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        if (section == null)
            foreach (var (cle, fr, en, icone) in Sections)
            {
                var item = new MenuItem { Header = L.T(fr, en), Icon = new Image { Source = Icone(icone), Width = 16, Height = 16 } };
                string premiere = Pages.First(p => p.Section == cle).Cle;
                item.Click += (_, _) => Naviguer(premiere);
                menu.Items.Add(item);
            }
        else
            foreach (var p in Pages.Where(p => p.Section == section))
            {
                var item = new MenuItem { Header = p.Titre, Icon = new Image { Source = Icone(p.Icone), Width = 16, Height = 16 }, FontWeight = p.Cle == page.Cle ? FontWeights.Bold : FontWeights.Normal };
                item.Click += (_, _) => Naviguer(p.Cle);
                menu.Items.Add(item);
            }
        menu.IsOpen = true;
    }

    private void Precedent_Click(object sender, RoutedEventArgs e)
    {
        if (position <= 0) return;
        position--;
        Afficher(historique[position]);
    }

    private void Suivant_Click(object sender, RoutedEventArgs e)
    {
        if (position >= historique.Count - 1) return;
        position++;
        Afficher(historique[position]);
    }

    private void Historique_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = (UIElement)sender, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        for (int i = historique.Count - 1; i >= Math.Max(0, historique.Count - 12); i--)
        {
            int index = i;
            var item = new MenuItem { Header = Def(historique[i]).Titre, IsChecked = i == position };
            item.Click += (_, _) => { position = index; Afficher(historique[index]); };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    private void Actualiser_Click(object sender, RoutedEventArgs e)
    {
        ActualiserEcrans();
        if (position >= 0) Afficher(historique[position]);
    }

    private void Touches(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F5) Actualiser_Click(this, e);
        else if (e.SystemKey == Key.Left && Keyboard.Modifiers == ModifierKeys.Alt) Precedent_Click(this, e);
        else if (e.SystemKey == Key.Right && Keyboard.Modifiers == ModifierKeys.Alt) Suivant_Click(this, e);
        else return;
        e.Handled = true;
    }

    // ---------- Details pane ----------
    public void MajDetails()
    {
        VoletDetails.Children.Clear();
        VoletDetails.ColumnDefinitions.Clear();
        VoletDetails.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        VoletDetails.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        VoletDetails.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        VoletDetails.Children.Add(new Image { Source = Icone("Ico.Tableau"), Width = 48, Height = 48, Margin = new Thickness(4, 0, 14, 0) });
        if (Ecran is not Ecran e) return;
        var gauche = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        gauche.Children.Add(Ui.Texte(e.Nom, 15, Ui.Pinceau("Texte.Bleu")));
        gauche.Children.Add(Ui.Gris(Dalle.Nom() + (Reglages.Dalles.ContainsKey(e.Chemin) ? L.T(" · choisi", " · chosen") : e.DetectionSure ? L.T(" · détecté", " · detected") : L.T(" · supposé", " · guessed")) + " · " + e.Resolution));
        Grid.SetColumn(gauche, 1);
        VoletDetails.Children.Add(gauche);

        var droite = new Grid { VerticalAlignment = VerticalAlignment.Center };
        droite.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        droite.ColumnDefinitions.Add(new ColumnDefinition());
        void Ligne(int i, string etiquette, string valeur)
        {
            droite.RowDefinitions.Add(new RowDefinition());
            var a = new TextBlock { Text = etiquette, Style = (Style)FindResource("EtiquetteDetails") };
            var b = new TextBlock { Text = valeur, Style = (Style)FindResource("ValeurDetails"), TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetRow(a, i); Grid.SetRow(b, i); Grid.SetColumn(b, 1);
            droite.Children.Add(a); droite.Children.Add(b);
        }
        var a = Actuel;
        Ligne(0, L.T("Applis modernes :", "Modern apps:"), a.ResumeModernes());
        Ligne(1, L.T("Applis classiques :", "Classic apps:"), a.ResumeClassiques());
        Grid.SetColumn(droite, 2);
        VoletDetails.Children.Add(droite);
    }

    // ---------- Busy veil and messages ----------
    private bool occupe;

    public void Attente(string? texte)
    {
        occupe = texte != null;
        VoileAttente.Visibility = texte == null ? Visibility.Collapsed : Visibility.Visible;
        TexteAttente.Text = texte ?? "";
    }

    public void AfficherToast(string texte)
    {
        TexteToast.Text = texte;
        var a = new DoubleAnimationUsingKeyFrames();
        a.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(150))));
        a.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(3200))));
        a.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(3600))));
        Toast.BeginAnimation(OpacityProperty, a);
    }

    // =====================================================================
    // Actions
    // =====================================================================

    public void Appliquer(Reglage r, bool calibre)
    {
        // Windows' own values are kept once, the first time, to put them back later
        Reglages.Origine ??= Lissage.Sauvegarder(Ecrans);
        try { Lissage.Appliquer(r, Ecrans); }
        catch (Exception ex)
        {
            Dialogue.Message(this, L.T("Windows a refusé le réglage", "Windows refused the setting"), ex.Message, erreur: true);
            return;
        }
        Reglages.Historique.RemoveAll(h => h.Ecran == (Ecran?.Chemin ?? "") && h.Reglage.Equivaut(r));
        Reglages.Historique.Insert(0, new ReglageEnregistre { Ecran = Ecran?.Chemin ?? "", Dalle = Dalle, Reglage = r, Calibre = calibre });
        if (Reglages.Historique.Count > 20) Reglages.Historique.RemoveRange(20, Reglages.Historique.Count - 20);
        Reglages.Sauver();
        ActualiserEcrans();
        MajDetails();
        AfficherToast(L.T("Réglage appliqué. Les applis déjà ouvertes changent à leur redémarrage.", "Setting applied. Apps already open change when restarted."));
    }

    public void RevenirOrigine()
    {
        if (Reglages.Origine is not Instantane o) return;
        if (!FenetreMessage.Demander(this, L.T("Revenir au réglage d'origine ?", "Go back to the original setting?"),
            L.T($"Les valeurs de Windows du {o.Date.ToString("g", L.Culture)} sont remises.", $"Windows' values from {o.Date.ToString("g", L.Culture)} are put back."), L.T("Revenir", "Go back"))) return;
        Lissage.Restaurer(o);
        Reglages.Origine = null;
        Reglages.Sauver();
        ActualiserEcrans();
        Afficher(historique[position]);
        AfficherToast(L.T("Réglage d'origine remis", "Original setting put back"));
    }

    public void AppliquerRecommande()
    {
        Appliquer(Reglage.Recommande(Dalle), false);
        Afficher(historique[position]);
    }

    public void LancerCalibration() => LancerCalibration(Partie.Tout);

    // One part alone keeps the other part of Windows' current setting
    public void LancerCalibration(Partie partie)
    {
        if (Ecran is not Ecran e || occupe) return;
        var a = Actuel;
        var conseil = Reglage.Recommande(Dalle);
        var depart = partie == Partie.Classiques ? a
            : a.Gris || !Dalle.Oled() ? a
            : partie == Partie.Modernes ? conseil with { Gdi = a.Gdi, Gamma = a.Gamma } : conseil;
        var f = new FenetreCalibration(e, Dalle, depart, TexteEssai, partie) { Owner = this };
        if (f.ShowDialog() != true || f.Resultat is not Reglage r) return;
        Appliquer(r, true);
        Resultat = r;
        Naviguer("calibrer");
    }

    private void Calibrer_Click(object sender, RoutedEventArgs e) => LancerCalibration();
    private void Comparer_Click(object sender, RoutedEventArgs e) => Naviguer("comparer");
    private void Recommande_Click(object sender, RoutedEventArgs e) => AppliquerRecommande();
    private void AjusteurClearType_Click(object sender, RoutedEventArgs e) => Ouvrir("cttune.exe");
    private void APropos_Click(object sender, RoutedEventArgs e) => new FenetreAPropos { Owner = this }.ShowDialog();

    // ---------- Off-screen pictures of every page (--capture) ----------
    private async Task Capturer(string dossier)
    {
        System.IO.Directory.CreateDirectory(dossier);
        async Task Attendre() { await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle); await Task.Delay(400); }
        foreach (var p in Pages)
        {
            Naviguer(p.Cle);
            await Attendre();
            Photographier(this, System.IO.Path.Combine(dossier, p.Cle + ".png"));
            // Long pages: the bottom too
            if ((Page.Content as ContentControl)?.Content is ScrollViewer sv && sv.ScrollableHeight > 0)
            {
                sv.ScrollToEnd();
                await Attendre();
                Photographier(this, System.IO.Path.Combine(dossier, p.Cle + "-bas.png"));
            }
        }
        if (Ecran is Ecran e)
        {
            var f = new FenetreCalibration(e, Dalle, Reglage.Recommande(Dalle), TexteEssai) { Owner = this, WindowStartupLocation = WindowStartupLocation.Manual, Left = -30000, Top = 0, ShowActivated = false };
            f.Show();
            await Attendre();
            Photographier(f, System.IO.Path.Combine(dossier, "calibration-1.png"));
            f.Choisir(0);
            f.Suivant();
            await Attendre();
            Photographier(f, System.IO.Path.Combine(dossier, "calibration-2.png"));
            f.Suivant();
            await Attendre();
            Photographier(f, System.IO.Path.Combine(dossier, "calibration-3.png"));
            f.Close();
            // The same part from two very different settings must show the same tiles
            foreach (var (nom, depart, partie) in new[]
            {
                ("classiques-a", Actuel with { Gdi = Structure.Gris, Gamma = 1000 }, Partie.Classiques),
                ("classiques-b", Actuel with { Gdi = Structure.Bvr, Gamma = 2200 }, Partie.Classiques),
                ("modernes-a", Actuel with { Structure = Structure.Gris, Couleur = 0, Contraste = 0 }, Partie.Modernes),
                ("modernes-b", Actuel with { Structure = Structure.Rvb, Couleur = 50, Contraste = 400 }, Partie.Modernes),
            })
            {
                var c = new FenetreCalibration(e, Dalle, depart, TexteEssai, partie) { Owner = this, WindowStartupLocation = WindowStartupLocation.Manual, Left = -30000, Top = 0, ShowActivated = false };
                c.Show();
                await Attendre();
                Photographier(c, System.IO.Path.Combine(dossier, $"calibration-{nom}.png"));
                c.Close();
            }
        }
        Application.Current.Shutdown();
    }

    private static void Photographier(Window w, string fichier)
    {
        if (w.Content is not FrameworkElement el) return;
        double k = VisualTreeHelper.GetDpi(w).PixelsPerDip;
        var v = new DrawingVisual();
        using (var dc = v.RenderOpen())
        {
            // The glass is not drawn off screen: a plain Aero blue stands in for it
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xB9, 0xD1, 0xEA)), null, new Rect(0, 0, el.ActualWidth, el.ActualHeight));
            dc.DrawRectangle(new VisualBrush(el), null, new Rect(0, 0, el.ActualWidth, el.ActualHeight));
        }
        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(el.ActualWidth * k), (int)Math.Ceiling(el.ActualHeight * k), 96 * k, 96 * k, PixelFormats.Pbgra32);
        rtb.Render(v);
        var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
        using var s = System.IO.File.Create(fichier);
        png.Save(s);
    }

    public static void Ouvrir(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }
}
