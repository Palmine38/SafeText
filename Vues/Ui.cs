// SafeText by Palmine (github.com/Palmine38), window and theme from ImageShack by Palmine & antquu
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace SafeText.Vues;

// Small builders shared by the pages
internal static class Ui
{
    public static Brush Pinceau(string cle) => (Brush)Application.Current.FindResource(cle);
    public static ImageSource Icone(string cle) => (ImageSource)Application.Current.FindResource(cle);
    public static Style Style(string cle) => (Style)Application.Current.FindResource(cle);

    // Explorer group header: blue text with a fading line
    public static ContentControl Entete(string texte) => new() { Content = texte, Style = Style("EnteteGroupe") };

    public static TextBlock Texte(string t, double taille = 12, Brush? couleur = null, FontWeight? poids = null) => new()
    {
        Text = t,
        FontSize = taille,
        Foreground = couleur ?? Brushes.Black,
        FontWeight = poids ?? FontWeights.Normal,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    public static TextBlock Gris(string t, double taille = 12) => Texte(t, taille, Pinceau("Texte.Gris"));

    public static TextBlock Paragraphe(string t, double marge = 8) => new()
    {
        Text = t,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(2, 0, 0, marge),
        LineHeight = 18,
    };

    // "Title: text" paragraph with a bold start
    public static TextBlock Gras(string debut, string suite, double marge = 8)
    {
        var t = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 0, 0, marge), LineHeight = 18 };
        t.Inlines.Add(new Bold(new Run(debut)));
        t.Inlines.Add(new Run(" " + suite));
        return t;
    }

    // Numbered step: blue circle with a number, then the text
    public static FrameworkElement Etape(int n, string titre, string texte)
    {
        var g = new DockPanel { Margin = new Thickness(2, 0, 0, 10) };
        var rond = new Border
        {
            Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Top,
            Background = new LinearGradientBrush(Color.FromRgb(0x5F, 0xA6, 0xEA), Color.FromRgb(0x1F, 0x67, 0xC0), 90),
            Child = new TextBlock { Text = n.ToString(), Foreground = Brushes.White, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        DockPanel.SetDock(rond, Dock.Left);
        g.Children.Add(rond);
        var p = new StackPanel();
        p.Children.Add(Texte(titre, 13, Pinceau("Texte.Bleu")));
        p.Children.Add(new TextBlock { Text = texte, TextWrapping = TextWrapping.Wrap, Foreground = Pinceau("Texte.Gris"), Margin = new Thickness(0, 1, 0, 0) });
        g.Children.Add(p);
        return g;
    }

    // Content tile with Explorer's hover box (like the items of the Control Panel)
    public static ListBoxItem Tuile(string icone, string valeur, string libelle, string? detail, double largeur = 232)
    {
        var g = new Grid { Width = largeur - 12, Height = 56 };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44) });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.Children.Add(new Image { Source = Icone(icone), Width = 32, Height = 32, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(2, 4, 0, 0) });
        var texte = new StackPanel();
        Grid.SetColumn(texte, 1);
        texte.Children.Add(Texte(valeur, 17, Pinceau("Texte.Bleu")));
        texte.Children.Add(Texte(libelle));
        if (detail != null) texte.Children.Add(Gris(detail, 11));
        g.Children.Add(texte);
        return new ListBoxItem { Content = g, Style = Style("ElementListe"), Padding = new Thickness(4, 3, 4, 3) };
    }

    // List that looks like Explorer's content area: no border, Windows 7 hover and selection
    public static ListBox ListeTuiles()
    {
        var l = new ListBox { BorderThickness = new Thickness(0), Background = Brushes.Transparent, Padding = new Thickness(0) };
        l.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(WrapPanel)));
        ScrollViewer.SetHorizontalScrollBarVisibility(l, ScrollBarVisibility.Disabled);
        ScrollViewer.SetVerticalScrollBarVisibility(l, ScrollBarVisibility.Disabled);
        l.PreviewMouseWheel += (s, e) =>
        {
            e.Handled = true;
            DependencyObject? parent = VisualTreeHelper.GetParent((DependencyObject)s);
            while (parent != null && parent is not ScrollViewer) parent = VisualTreeHelper.GetParent(parent);
            if (parent is ScrollViewer sv) sv.ScrollToVerticalOffset(sv.VerticalOffset - e.Delta / 3.0);
        };
        return l;
    }

    // Page body: white, scrolls vertically, 14 px margin like Explorer's content
    public static (ScrollViewer defilement, StackPanel corps) Page()
    {
        var corps = new StackPanel { Margin = new Thickness(14, 2, 16, 16) };
        var defilement = new ScrollViewer { Content = corps, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Background = Brushes.White };
        return (defilement, corps);
    }

    public static Button Bouton(string texte, Action action, string? icone = null, bool grand = false)
    {
        object contenu = texte;
        if (icone != null)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new Image { Source = Icone(icone), Width = grand ? 20 : 16, Height = grand ? 20 : 16, Margin = new Thickness(0, 0, 7, 0) });
            sp.Children.Add(new TextBlock { Text = texte, VerticalAlignment = VerticalAlignment.Center });
            contenu = sp;
        }
        var b = new Button { Content = contenu, Padding = grand ? new Thickness(22, 6, 22, 6) : new Thickness(12, 2, 12, 2), MinHeight = grand ? 34 : 24, FontSize = grand ? 13.5 : 12, Margin = new Thickness(0, 0, 8, 0) };
        b.Click += (_, _) => action();
        return b;
    }

    public static Button Lien(string texte, Action action)
    {
        var b = new Button { Style = Style("Lien"), Content = texte, HorizontalAlignment = HorizontalAlignment.Left };
        b.Click += (_, _) => action();
        return b;
    }

    public static StackPanel Ligne(params UIElement[] enfants)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var e in enfants) p.Children.Add(e);
        return p;
    }

    // Yellow tip box, like Internet Explorer's information bar
    public static Border Astuce(string icone, UIElement contenu) => new()
    {
        Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xE1)),
        BorderBrush = new SolidColorBrush(Color.FromRgb(0xE5, 0xD8, 0x8A)),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(2),
        Padding = new Thickness(10, 8, 10, 8),
        Margin = new Thickness(0, 4, 0, 8),
        Child = new DockPanel
        {
            Children =
            {
                new Image { Source = Icone(icone), Width = 20, Height = 20, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 10, 0) },
                contenu,
            },
        },
    };
}
