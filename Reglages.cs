// SafeText by Palmine (github.com/Palmine38)
// SPDX-License-Identifier: GPL-3.0-or-later

using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using SafeText.Texte;

namespace SafeText;

// A setting applied by SafeText, kept in "My settings"
public sealed class ReglageEnregistre
{
    public DateTime Date { get; set; } = DateTime.Now;
    public string Ecran { get; set; } = "";
    public Dalle Dalle { get; set; }
    public Reglage Reglage { get; set; } = new();
    public bool Calibre { get; set; }                // from a calibration (or a preset)
}

// Settings, kept in %APPDATA%\SafeText\reglages.json
public sealed class Reglages
{
    public string? Langue { get; set; }
    public string? Ecran { get; set; }                                  // monitor device path
    public Dictionary<string, Dalle> Dalles { get; set; } = new();       // panel type picked by the user, per monitor
    public Instantane? Origine { get; set; }                             // Windows' values before SafeText
    public List<ReglageEnregistre> Historique { get; set; } = new();
    public string? TexteEssai { get; set; }

    private static string Fichier => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SafeText", "reglages.json");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public static Reglages Charger()
    {
        try { return JsonSerializer.Deserialize<Reglages>(File.ReadAllText(Fichier), Options) ?? new(); }
        catch { return new(); }
    }

    public void Sauver()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Fichier)!);
            File.WriteAllText(Fichier, JsonSerializer.Serialize(this, Options));
        }
        catch { }
    }
}
