using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Leonida;

// Lecture et écriture JSON (UTF-8 sans BOM, écriture atomique).
static class Json
{
    public static readonly UTF8Encoding Utf8 = new(false);

    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        IncludeFields = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static readonly JsonSerializerOptions Compact = new(Options) { WriteIndented = false };

    public static T Lire<T>(string chemin) where T : class
    {
        try
        {
            return File.Exists(chemin) ? JsonSerializer.Deserialize<T>(File.ReadAllText(chemin, Utf8), Options) : null;
        }
        catch (Exception ex)
        {
            Journal.Ecrire(ex, chemin);
            return null;
        }
    }

    public static void Ecrire(string chemin, object valeur)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(chemin));
        var tmp = chemin + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(valeur, Options), Utf8);
        File.Move(tmp, chemin, true);
    }

    public static string S(JsonNode p, string cle)
    {
        var n = p?[cle];
        if (n == null) return null;
        try { return n.GetValue<string>(); } catch { return n.ToJsonString().Trim('"'); }
    }

    public static int I(JsonNode p, string cle, int defaut)
    {
        var n = p?[cle];
        if (n == null) return defaut;
        try { return n.GetValue<int>(); } catch { return int.TryParse(n.ToString(), out var v) ? v : defaut; }
    }
}

// Dossiers du launcher : tout est rangé à côté de l'exe (installation portable).
static class Dossiers
{
    public static readonly string App = AppContext.BaseDirectory;
    public static string Ui => Path.Combine(App, "ui");
    public static string Runners => Creer(Path.Combine(App, "runners"));
    public static string Fiches => Path.Combine(App, "fiches");
    public static string Donnees => Creer(Path.Combine(App, "donnees"));
    public static string Mesures => Creer(Path.Combine(Donnees, "mesures"));
    public static string Corbeille => Creer(Path.Combine(Donnees, "corbeille"));
    public static string Tests => Creer(Path.Combine(Donnees, "tests"));
    public static string Historique(string runner) => Creer(Path.Combine(Donnees, "historique", Nom(runner)));
    public static string Presets(string runner) => Creer(Path.Combine(Donnees, "presets", Nom(runner)));

    static string Creer(string d)
    {
        Directory.CreateDirectory(d);
        return d;
    }

    // Nom de fichier sûr (sans caractères interdits par Windows).
    public static string Nom(string s)
    {
        var interdits = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder();
        foreach (var c in (s ?? "").Trim()) sb.Append(interdits.Contains(c) ? '-' : c);
        var r = sb.ToString().Trim('.', ' ');
        return r.Length == 0 ? "sans-nom" : r;
    }
}

static class Journal
{
    static readonly object verrou = new();

    public static void Ecrire(Exception ex, string contexte = null) =>
        Ecrire((contexte != null ? contexte + " : " : "") + ex);

    public static void Ecrire(string texte)
    {
        try
        {
            lock (verrou)
                File.AppendAllText(Path.Combine(Dossiers.Donnees, "launcher.log"),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {texte}{Environment.NewLine}", Json.Utf8);
        }
        catch { }
    }
}

// Ce que le launcher retient entre deux ouvertures.
sealed class Etat
{
    public string RunnerActif;
    public Dictionary<string, string> PresetActif = new();   // runner -> id du preset chargé
    public DateTime? MajVerifieLe;
    public Dictionary<string, string> MajDispo = new();      // runner -> version disponible
    public string DossierJeu;                                // dossier du jeu choisi dans le launcher
    public string Langue;                                    // fr | en (vide : langue de Windows)
    public bool Accueilli;                                   // premier lancement terminé
    public DateTime? LauncherVerifieLe;
    public bool ImportSauvegardesPropose;                    // l'import de sauvegardes d'un autre runner a été proposé une fois
    public Telechargeable MajLauncher;                       // nouvelle version du launcher, s'il y en a une
    public List<string> ImportDiffere;                       // guide du premier lancement : emplacements à importer dès qu'un runner est installé
    public Dictionary<string, string> NomsAffiches = new();  // runner -> nom choisi par le joueur (affichage seulement : l'identifiant et le dossier ne changent pas)

    static string Chemin => Path.Combine(Dossiers.Donnees, "etat.json");

    public static Etat Charger()
    {
        var e = Json.Lire<Etat>(Chemin) ?? new Etat();
        e.PresetActif ??= new();
        e.MajDispo ??= new();
        e.NomsAffiches ??= new();
        return e;
    }

    public void Sauver()
    {
        try { Json.Ecrire(Chemin, this); } catch (Exception ex) { Journal.Ecrire(ex); }
    }
}
