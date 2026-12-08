namespace LauncherGTA6;

// Nom affiché du launcher. La copie personnelle garde « Launcher GTA VI » ; la version publiée
// apporte son propre marque.json (autre nom, icône originale) à côté de l'exe.
static class Marque
{
    public sealed class Defaut { public string Nom, Depot; }
    sealed class Fichier { public string Nom, Icone, Depot; public Defaut RunnerDefaut; }

    static readonly Fichier f = Json.Lire<Fichier>(Path.Combine(AppContext.BaseDirectory, "marque.json")) ?? new Fichier();

    public static string Nom => string.IsNullOrWhiteSpace(f.Nom) ? "Launcher GTA VI" : f.Nom.Trim();

    // Icône de la fenêtre et du jeu (fichier .ico à côté de l'exe).
    public static string Icone => Path.Combine(AppContext.BaseDirectory, string.IsNullOrWhiteSpace(f.Icone) ? "icone-vi.ico" : f.Icone.Trim());

    // Dépôt GitHub « propriétaire/nom » d'où viennent les mises à jour du launcher (vide : pas de mise à jour).
    public static string Depot => f.Depot?.Trim();

    // Runner proposé au premier lancement (dépôt GitHub qui publie la LARP optimisée).
    public static Defaut RunnerDefaut => string.IsNullOrWhiteSpace(f.RunnerDefaut?.Depot) ? null : f.RunnerDefaut;
}
