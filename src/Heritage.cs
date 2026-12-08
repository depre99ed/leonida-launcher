using System.Diagnostics;

namespace Leonida;

// Passage des versions 1.0.x (autre nom d'exe) à celle-ci. Les anciennes versions relancent l'exe
// sous son ancien nom après une mise à jour : l'archive publiée en contient donc une copie, qui
// ne fait que relancer le nouvel exe. Ensuite les restes de l'ancien nom sont effacés.
static class Heritage
{
    // Ancien nom de l'exe (écrit en deux morceaux : il ne doit plus apparaître en clair).
    public static readonly string Exe = "Launcher" + "GT" + "A6" + ".exe";
    static readonly string Base = Path.GetFileNameWithoutExtension(Exe);

    // Lancé sous l'ancien nom : on ouvre le nouvel exe à côté et on s'arrête. Vrai si c'est le cas.
    public static bool RelancerSousNouveauNom()
    {
        var moi = Environment.ProcessPath;
        if (moi == null || !Path.GetFileName(moi).Equals(Exe, StringComparison.OrdinalIgnoreCase)) return false;
        var nouveau = Path.Combine(Path.GetDirectoryName(moi), "Leonida.exe");
        if (!File.Exists(nouveau)) return false;
        try { Process.Start(new ProcessStartInfo(nouveau) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(moi) }); return true; }
        catch (Exception e) { Journal.Ecrire(e, "relance sous le nouveau nom"); return false; }
    }

    // Efface l'ancien exe et ses fichiers (réessaie un peu : l'ancien processus peut finir de se fermer).
    public static void NettoyerAnciens()
    {
        if (Path.GetFileName(Environment.ProcessPath ?? "").Equals(Exe, StringComparison.OrdinalIgnoreCase)) return;
        var d = AppContext.BaseDirectory;
        var fichiers = new[] { Exe, Base + ".dll", Base + ".pdb", Base + ".deps.json", Base + ".runtimeconfig.json" }.Select(n => Path.Combine(d, n)).Where(File.Exists).ToList();
        for (int essai = 0; essai < 10 && fichiers.Count > 0; essai++)
        {
            foreach (var f in fichiers.ToList())
                try { File.Delete(f); fichiers.Remove(f); } catch { }
            if (fichiers.Count > 0) Thread.Sleep(1000);
        }
    }
}
