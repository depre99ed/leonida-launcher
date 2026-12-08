using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LauncherGTA6;

// Charge des composants, une fois par seconde : carte graphique (NVML pour NVIDIA, compteurs de
// Windows sinon), processeur cœur par cœur, mémoire vive, part du jeu.
sealed class Capteurs : IDisposable
{
    // ---------- processeur : temps de chaque cœur logique (NtQuerySystemInformation, classe 8) ----------
    [StructLayout(LayoutKind.Sequential)]
    struct PerfCoeur { public long Repos, Noyau, Utilisateur, Dpc, Interruption; public uint NbInterruptions; }
    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int classe, [Out] PerfCoeur[] info, int taille, out int retour);

    [StructLayout(LayoutKind.Sequential)]
    struct MEMOIRE { public uint Longueur, Charge; public ulong Totale, Libre, FichierTotal, FichierLibre, VirtTotale, VirtLibre, VirtEtendue; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMOIRE m);

    readonly int n = Environment.ProcessorCount;
    PerfCoeur[] avant;
    TimeSpan cpuJeuAvant;
    DateTime quandAvant;
    int pidAvant;
    readonly GpuWindows gpuWin;

    public Capteurs()
    {
        avant = LireCoeurs();
        quandAvant = DateTime.UtcNow;
        if (Nvml.Lire().gpu == null) gpuWin = GpuWindows.Ouvrir();
    }

    PerfCoeur[] LireCoeurs()
    {
        var t = new PerfCoeur[n];
        try { return NtQuerySystemInformation(8, t, Marshal.SizeOf<PerfCoeur>() * n, out _) == 0 ? t : null; }
        catch { return null; }
    }

    // Remplit e (sauf fps, lus dans le titre du jeu).
    public void Lire(Echantillon e, Process jeu)
    {
        var maintenant = LireCoeurs();
        if (avant != null && maintenant != null)
        {
            e.Coeurs = new float[n];
            double occupe = 0, total = 0;
            for (int i = 0; i < n; i++)
            {
                double tot = (maintenant[i].Noyau - avant[i].Noyau) + (maintenant[i].Utilisateur - avant[i].Utilisateur);
                double repos = maintenant[i].Repos - avant[i].Repos;
                double u = tot > 0 ? Math.Clamp(1 - repos / tot, 0, 1) : 0;
                e.Coeurs[i] = (float)Math.Round(u * 100, 1);
                occupe += tot - repos; total += tot;
            }
            e.Cpu = total > 0 ? Math.Round(100 * occupe / total, 1) : 0;
        }
        avant = maintenant;

        var quand = DateTime.UtcNow;
        try
        {
            if (jeu != null && !jeu.HasExited)
            {
                jeu.Refresh();
                var cpu = jeu.TotalProcessorTime;
                double s = (quand - quandAvant).TotalSeconds;
                if (pidAvant == jeu.Id && s > 0.2)
                    e.CpuJeu = Math.Round(100 * (cpu - cpuJeuAvant).TotalSeconds / s / n, 1);
                cpuJeuAvant = cpu;
                pidAvant = jeu.Id;
                e.RamJeuMo = (int)(jeu.WorkingSet64 / 1048576);
            }
        }
        catch { }
        quandAvant = quand;

        var m = new MEMOIRE { Longueur = (uint)Marshal.SizeOf<MEMOIRE>() };
        if (GlobalMemoryStatusEx(ref m)) e.RamMo = (int)((m.Totale - m.Libre) / 1048576);

        var (gpu, vram, _, watts) = Nvml.Lire();
        if (gpu != null)
        {
            e.Gpu = gpu; e.VramMo = vram; e.Watts = watts;
            (e.Temp, e.Mhz) = Nvml.TemperatureEtFrequence();
        }
        else if (gpuWin != null) (e.Gpu, e.VramMo) = gpuWin.Lire();
    }

    // « P » / « E » pour chaque cœur logique sur un processeur hybride (Intel 12e génération et après), sinon null.
    public static string[] TypesCoeurs()
    {
        try
        {
            int taille = 0;
            GetLogicalProcessorInformationEx(0, IntPtr.Zero, ref taille);
            if (taille <= 0) return null;
            var buf = Marshal.AllocHGlobal(taille);
            try
            {
                if (!GetLogicalProcessorInformationEx(0, buf, ref taille)) return null;
                var classes = new int[Environment.ProcessorCount];
                Array.Fill(classes, -1);
                int pos = 0;
                while (pos < taille)
                {
                    int tailleEntree = Marshal.ReadInt32(buf, pos + 4);
                    byte classe = Marshal.ReadByte(buf, pos + 9);
                    ushort nbGroupes = (ushort)Marshal.ReadInt16(buf, pos + 30);
                    if (nbGroupes >= 1)
                    {
                        ulong masque = (ulong)Marshal.ReadInt64(buf, pos + 32);
                        ushort groupe = (ushort)Marshal.ReadInt16(buf, pos + 40);
                        if (groupe == 0)
                            for (int b = 0; b < 64; b++)
                                if ((masque & (1UL << b)) != 0 && b < classes.Length) classes[b] = classe;
                    }
                    if (tailleEntree <= 0) break;
                    pos += tailleEntree;
                }
                if (classes.Distinct().Count() < 2 || classes.Contains(-1)) return null;
                int haut = classes.Max();
                return classes.Select(c => c == haut ? "P" : "E").ToArray();
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
        catch { return null; }
    }
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetLogicalProcessorInformationEx(int relation, IntPtr buffer, ref int taille);

    public void Dispose() => gpuWin?.Dispose();
}

// Cartes AMD et Intel : compteurs « GPU Engine » et « GPU Adapter Memory » de Windows (PDH).
sealed class GpuWindows : IDisposable
{
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhOpenQuery(string source, IntPtr data, out IntPtr requete);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounter(IntPtr requete, string chemin, IntPtr data, out IntPtr compteur);
    [DllImport("pdh.dll")] static extern int PdhCollectQueryData(IntPtr requete);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhGetFormattedCounterArray(IntPtr compteur, uint format, ref int taille, out int nb, IntPtr tampon);
    [DllImport("pdh.dll")] static extern int PdhCloseQuery(IntPtr requete);

    IntPtr requete, moteurs, memoire;

    public static GpuWindows Ouvrir()
    {
        try
        {
            var g = new GpuWindows();
            if (PdhOpenQuery(null, IntPtr.Zero, out g.requete) != 0) return null;
            PdhAddEnglishCounter(g.requete, @"\GPU Engine(*engtype_3D)\Utilization Percentage", IntPtr.Zero, out g.moteurs);
            PdhAddEnglishCounter(g.requete, @"\GPU Adapter Memory(*)\Dedicated Usage", IntPtr.Zero, out g.memoire);
            PdhCollectQueryData(g.requete);
            return g;
        }
        catch { return null; }
    }

    static List<double> Valeurs(IntPtr compteur)
    {
        var l = new List<double>();
        if (compteur == IntPtr.Zero) return l;
        int taille = 0;
        PdhGetFormattedCounterArray(compteur, 0x200, ref taille, out _, IntPtr.Zero);
        if (taille <= 0) return l;
        var buf = Marshal.AllocHGlobal(taille);
        try
        {
            if (PdhGetFormattedCounterArray(compteur, 0x200, ref taille, out int nb, buf) != 0) return l;
            int pas = IntPtr.Size + 16;           // nom (pointeur) + PDH_FMT_COUNTERVALUE (statut 4, bourrage 4, double 8)
            for (int i = 0; i < nb; i++)
                l.Add(BitConverter.Int64BitsToDouble(Marshal.ReadInt64(buf, i * pas + IntPtr.Size + 8)));
        }
        finally { Marshal.FreeHGlobal(buf); }
        return l;
    }

    public (int? gpu, int? vramMo) Lire()
    {
        try
        {
            if (PdhCollectQueryData(requete) != 0) return (null, null);
            var u = Valeurs(moteurs);
            var m = Valeurs(memoire);
            return (u.Count > 0 ? (int)Math.Min(100, Math.Round(u.Sum())) : null, m.Count > 0 ? (int)(m.Max() / 1048576) : null);
        }
        catch { return (null, null); }
    }

    public void Dispose()
    {
        if (requete != IntPtr.Zero) PdhCloseQuery(requete);
        requete = IntPtr.Zero;
    }
}
