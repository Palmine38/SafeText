// SafeText by Palmine (github.com/Palmine38)
// SPDX-License-Identifier: GPL-3.0-or-later

using System.IO;
using System.Windows;
using SafeText.Texte;

namespace SafeText;

public partial class App : Application
{
    // --capture <folder>: draws every page off screen into PNG files and exits (README, tests).
    // The window stays off screen and never takes the focus.
    public static string? DossierCapture { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        var args = e.Args;
        string? Arg(string nom) { int i = Array.IndexOf(args, nom); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        var reglages = Reglages.Charger();
        if (Arg("--langue") is string l) { reglages.Langue = l; reglages.Sauver(); }
        L.Choisir(reglages.Langue);

        // --appliquer oled|cleartype|origine: applies a setting and exits (shortcuts, scripts)
        if (Arg("--appliquer") is string quoi)
        {
            var ecrans = Ecrans.Lister();
            var principal = ecrans.FirstOrDefault();
            if (quoi == "origine")
            {
                if (reglages.Origine != null) Lissage.Restaurer(reglages.Origine);
                reglages.Origine = null;
            }
            else
            {
                reglages.Origine ??= Lissage.Sauvegarder(ecrans);
                var dalle = principal == null ? Dalle.Woled : reglages.Dalles.TryGetValue(principal.Chemin, out var d) ? d : principal.Detectee;
                Lissage.Appliquer(quoi == "cleartype" ? Reglage.ClearTypeWindows : Reglage.Recommande(dalle.Oled() ? dalle : Dalle.Woled), ecrans);
            }
            reglages.Sauver();
            Shutdown(0);
            return;
        }

        base.OnStartup(e);
        // An unexpected error is written down instead of closing the app silently
        DispatcherUnhandledException += (_, ev) =>
        {
            try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "safetext-erreurs.txt"), DateTime.Now + Environment.NewLine + ev.Exception + Environment.NewLine + Environment.NewLine); } catch { }
            ev.Handled = true;
        };

        var w = new MainWindow();
        MainWindow = w;
        if (Arg("--capture") is string dossier)
        {
            DossierCapture = Path.GetFullPath(dossier);
            w.WindowStartupLocation = WindowStartupLocation.Manual;
            (w.Left, w.Top, w.Width, w.Height) = (-30000, 0, 1100, 780);
            w.ShowActivated = false;
            w.ShowInTaskbar = false;
            w.Show();
            return;
        }
        if (Arg("--position") is string p && p.Split(',').Select(double.Parse).ToArray() is { Length: 4 } v)
        {
            w.WindowStartupLocation = WindowStartupLocation.Manual;
            (w.Left, w.Top, w.Width, w.Height) = (v[0], v[1], v[2], v[3]);
        }
        w.Show();
        w.Activate();
    }
}
