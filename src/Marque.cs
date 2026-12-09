namespace Leonida;

// Nom affiché du launcher : « T2 Launcher » par défaut. Un marque.json posé à côté de l'exe
// (nom, icône, dépôt…) l'emporte ; il n'est pas dans le dépôt, chacun peut donc avoir le sien.
static class Marque
{
    public sealed class Defaut { public string Nom, Depot; }
    sealed class Fichier { public string Nom, Icone, Depot; public Defaut RunnerDefaut; }

    static readonly Fichier f = Json.Lire<Fichier>(Path.Combine(AppContext.BaseDirectory, "marque.json")) ?? new Fichier();

    public static string Nom => string.IsNullOrWhiteSpace(f.Nom) ? "T2 Launcher" : f.Nom.Trim();

    // Icône de la fenêtre et du jeu (fichier .ico à côté de l'exe) : celle du marque.json, sinon icone.ico (version
    // publique), sinon icone-vi.ico (copie personnelle). Le premier fichier qui existe ; à défaut, le premier nom.
    public static string Icone
    {
        get
        {
            var noms = new List<string>();
            if (!string.IsNullOrWhiteSpace(f.Icone)) noms.Add(f.Icone.Trim());
            noms.AddRange(new[] { "icone.ico", "icone-vi.ico" });
            var chemins = noms.Select(n => Path.Combine(AppContext.BaseDirectory, n)).ToList();
            return chemins.FirstOrDefault(File.Exists) ?? chemins[0];
        }
    }

    // Icône de la fenêtre : le fichier d'icône, sinon l'icône du programme lui-même (une fenêtre WinForms
    // sans icône affiche l'icône générique, pas celle de l'exe : elle est donc posée à la main).
    public static System.Drawing.Icon IconeFenetre()
    {
        try { if (File.Exists(Icone)) return new System.Drawing.Icon(Icone); } catch (Exception e) { Journal.Ecrire(e, "icône " + Icone); }
        try { if (Environment.ProcessPath is string exe) return System.Drawing.Icon.ExtractAssociatedIcon(exe); } catch (Exception e) { Journal.Ecrire(e, "icône du programme"); }
        return null;
    }

    // Dépôt GitHub « propriétaire/nom » d'où viennent les mises à jour du launcher (vide : pas de mise à jour).
    public static string Depot => f.Depot?.Trim();

    // Runner proposé au premier lancement (dépôt GitHub qui publie la LARP optimisée).
    public static Defaut RunnerDefaut => string.IsNullOrWhiteSpace(f.RunnerDefaut?.Depot) ? null : f.RunnerDefaut;
}
