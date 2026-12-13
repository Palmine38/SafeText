// SafeText by Palmine (github.com/Palmine38)
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Windows;
using System.Windows.Controls;

namespace SafeText.Vues;

// "How it works" and "Help"
public sealed class VueTexte : ContentControl, IVue
{
    public string? SousTitre { get; }

    public VueTexte(MainWindow f, string cle)
    {
        var (defil, corps) = Ui.Page();
        Content = defil;
        corps.Margin = new Thickness(14, 2, 24, 16);
        if (cle == "comment")
        {
            SousTitre = L.T("Fonctionnement", "How it works");
            Section(corps, L.T("Le problème", "The problem"),
                L.T("ClearType affine le texte en allumant séparément le rouge, le vert et le bleu de chaque pixel. Il suppose des bandes verticales R V B, celles des écrans LCD.",
                    "ClearType sharpens text by lighting each pixel's red, green and blue separately. It assumes vertical R G B stripes, those of LCD screens."),
                L.T("Les dalles OLED rangent leurs points autrement : R B V avec un blanc chez LG (WOLED), en triangle chez Samsung (QD-OLED). Les couleurs de ClearType tombent au mauvais endroit : franges rouges, vertes ou violettes autour des lettres.",
                    "OLED panels lay out their dots differently: R W B G at LG (WOLED), a triangle at Samsung (QD-OLED). ClearType's colors land in the wrong place: red, green or purple fringes around letters."));
            Section(corps, L.T("Ce que fait SafeText", "What SafeText does"),
                L.T("1. Il reconnaît le type de dalle d'après le nom de l'écran (modifiable dans le menu de l'écran).", "1. It recognizes the panel type from the monitor's name (can be changed in the monitor menu)."),
                L.T("2. La calibration montre le même texte de plusieurs façons, en taille réelle, dessiné par DirectWrite comme dans Windows. Vous choisissez le plus net.", "2. The calibration shows the same text several ways, at actual size, drawn by DirectWrite as in Windows. You pick the sharpest."),
                L.T("3. Il règle séparément les deux moteurs de texte de Windows : applis modernes (DirectWrite : gris ou ClearType, intensité, épaisseur) et applis classiques (GDI : gris ou ClearType, gamma). L'Ajusteur ClearType de Windows ne propose que des variantes de ClearType, liées entre elles.", "3. It sets Windows' two text engines apart: modern apps (DirectWrite: grey or ClearType, strength, thickness) and classic apps (GDI: grey or ClearType, gamma). Windows' ClearType Tuner only offers ClearType variants, tied together."));
            Section(corps, L.T("Où le réglage est écrit", "Where the setting is written"),
                L.T("Applis classiques (GDI) : HKCU\\Control Panel\\Desktop, par SystemParametersInfo (FontSmoothingType, FontSmoothingOrientation, FontSmoothingGamma).", "Classic apps (GDI): HKCU\\Control Panel\\Desktop, through SystemParametersInfo (FontSmoothingType, FontSmoothingOrientation, FontSmoothingGamma)."),
                L.T("Applis modernes (DirectWrite, WPF) : EnhancedContrastLevel et GrayscaleEnhancedContrastLevel dans le même dossier, ClearTypeLevel et PixelStructure dans HKCU\\Software\\Microsoft\\Avalon.Graphics\\DISPLAYn.", "Modern apps (DirectWrite, WPF): EnhancedContrastLevel and GrayscaleEnhancedContrastLevel in the same key, ClearTypeLevel and PixelStructure in HKCU\\Software\\Microsoft\\Avalon.Graphics\\DISPLAYn."),
                L.T("Tout est dans les réglages de l'utilisateur : pas de droits administrateur. Les valeurs d'origine sont gardées pour pouvoir revenir en arrière.", "Everything is in the user's own settings: no administrator rights. The original values are kept so you can go back."));
            Section(corps, L.T("Limites", "Limits"),
                L.T("Windows n'a pas de lissage prévu pour les points des dalles OLED. Le gris est le plus propre en attendant : net, sans aucune frange.", "Windows has no smoothing made for OLED dot layouts. Grey is the cleanest meanwhile: sharp, with no fringe at all."),
                L.T("Windows utilise un seul réglage pour tous les écrans (celui de l'écran principal).", "Windows uses a single setting for every monitor (the main monitor's)."));
        }
        else
        {
            SousTitre = L.T("Questions fréquentes", "Frequently asked questions");
            Section(corps, L.T("Rien ne change dans une appli", "Nothing changes in an app"),
                L.T("Fermez-la et rouvrez-la. L'Explorateur et la barre des tâches changent après une déconnexion de session.", "Close and reopen it. Explorer and the taskbar change after signing out."));
            Section(corps, L.T("Chrome, Edge", "Chrome, Edge"),
                L.T("Suivent le réglage de Windows après redémarrage du navigateur.", "Follow Windows' setting after restarting the browser."));
            Section(corps, L.T("Firefox", "Firefox"),
                L.T("A ses propres réglages. Dans about:config, mettez gfx.font_rendering.cleartype_params.cleartype_level à 0 pour le gris.", "Has its own settings. In about:config, set gfx.font_rendering.cleartype_params.cleartype_level to 0 for grey."));
            Section(corps, L.T("L'Explorateur est bizarre en gris", "Explorer looks odd in grey"),
                L.T("Les applis classiques (GDI) calent chaque lettre sur un pixel en gris : traits fins, espacement irrégulier. Windows ne sait pas faire mieux pour elles. Choisissez ClearType pour les applis classiques (calibration ou Mes réglages > Réglage manuel), les applis modernes restent en gris. Déconnectez-vous ensuite pour que l'Explorateur prenne tout.",
                    "Classic apps (GDI) snap each letter to a pixel in grey: thin strokes, uneven spacing. Windows can't do better for them. Pick ClearType for classic apps (calibration or My settings > Manual setting), modern apps stay grey. Then sign out so Explorer picks it all up."));
            Section(corps, L.T("Le texte semble plus fin qu'avant", "Text looks thinner than before"),
                L.T("Normal sans ClearType. Relancez la calibration et choisissez une épaisseur plus forte.", "Normal without ClearType. Run the calibration again and pick a stronger thickness."));
            Section(corps, L.T("Le type de dalle est faux", "The panel type is wrong"),
                L.T("Menu de l'écran (barre de commandes) > Type de dalle.", "Monitor menu (command bar) > Panel type."));
            Section(corps, L.T("Revenir comme avant", "Go back to how it was"),
                L.T("Mes réglages > Revenir au réglage d'origine.", "My settings > Back to the original setting."));
            Section(corps, L.T("Ligne de commande", "Command line"),
                L.T("SafeText.exe --appliquer oled | cleartype | origine : applique sans ouvrir la fenêtre.", "SafeText.exe --appliquer oled | cleartype | origine: applies without opening the window."));
            var b = Ui.Ligne(Ui.Bouton(L.T("Ajusteur ClearType de Windows", "Windows ClearType Tuner"), () => MainWindow.Ouvrir("cttune.exe"), "Ico.Texte"));
            b.Margin = new Thickness(2, 6, 0, 0);
            corps.Children.Add(b);
        }
    }

    private static void Section(StackPanel corps, string titre, params string[] paragraphes)
    {
        corps.Children.Add(Ui.Entete(titre));
        foreach (var p in paragraphes) corps.Children.Add(Ui.Paragraphe(p));
    }
}
