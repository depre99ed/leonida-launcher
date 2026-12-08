namespace Leonida;

// Nom affiché du launcher : « Leonida Launcher » par défaut. Un marque.json posé à côté de l'exe
// (nom, icône, dépôt…) l'emporte ; il n'est pas dans le dépôt, chacun peut donc avoir le sien.
static class Marque
{
    public sealed class Defaut { public string Nom, Depot; }
    sealed class Fichier { public string Nom, Icone, Depot; public Defaut RunnerDefaut; }

    static readonly Fichier f = Json.Lire<Fichier>(Path.Combine(AppContext.BaseDirectory, "marque.json")) ?? new Fichier();

    public static string Nom => string.IsNullOrWhiteSpace(f.Nom) ? "Leonida Launcher" : f.Nom.Trim();

    // Icône de la fenêtre et du jeu (fichier .ico à côté de l'exe).
    public static string Icone => Path.Combine(AppContext.BaseDirectory, string.IsNullOrWhiteSpace(f.Icone) ? "icone-vi.ico" : f.Icone.Trim());

    // Dépôt GitHub « propriétaire/nom » d'où viennent les mises à jour du launcher (vide : pas de mise à jour).
    public static string Depot => f.Depot?.Trim();

    // Runner proposé au premier lancement (dépôt GitHub qui publie la LARP optimisée).
    public static Defaut RunnerDefaut => string.IsNullOrWhiteSpace(f.RunnerDefaut?.Depot) ? null : f.RunnerDefaut;
}
