using System.Runtime.InteropServices;

namespace Leonida;

// Touches envoyées au jeu pendant un test. LARP lit le clavier comme une manette de secours
// (LARP_CONTROLS=pad) : W/A/S/D = stick gauche, I/J/K/L = stick droit, Entrée = A.
// Une touche n'est jamais enfoncée si la fenêtre au premier plan n'est pas celle du jeu :
// rien ne part vers une autre application. Si le jeu n'est plus devant (long chargement,
// clic ailleurs), sa fenêtre est d'abord ramenée au premier plan (Ramener).
sealed class Clavier : IDisposable
{
    public const ushort Entree = 0x0D, W = 0x57, L = 0x4C, J = 0x4A;
    const ushort Alt = 0x12;

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int commande);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, ENTREE[] entrees, int taille);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);

    [StructLayout(LayoutKind.Sequential)]
    struct TOUCHE { public ushort Vk, Scan; public uint Drapeaux, Temps; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)]
    struct SOURIS { public int Dx, Dy; public uint Donnee, Drapeaux, Temps; public IntPtr Extra; }
    [StructLayout(LayoutKind.Explicit)]
    struct UNION { [FieldOffset(0)] public SOURIS Souris; [FieldOffset(0)] public TOUCHE Touche; }
    [StructLayout(LayoutKind.Sequential)]
    struct ENTREE { public uint Type; public UNION U; }

    readonly int pid;
    readonly Func<IntPtr> fenetreJeu;
    readonly HashSet<ushort> enfoncees = new();
    DateTime dernierRappel = DateTime.MinValue;

    public Clavier(int pidJeu, Func<IntPtr> fenetre = null) { pid = pidJeu; fenetreJeu = fenetre; }

    // Nombre de fois où la fenêtre du jeu a été ramenée devant pendant ce test.
    public int Rappels { get; private set; }

    // Ramène la fenêtre du jeu au premier plan. Windows refuse SetForegroundWindow à un programme
    // qui n'a pas reçu la dernière saisie : un appui sur Alt seul (sans autre touche, donc sans
    // raccourci) lève ce verrou. Au plus une tentative toutes les 5 s, pour ne pas lutter
    // contre quelqu'un qui utilise le PC.
    public bool Ramener()
    {
        if (JeuDevant) return true;
        var h = fenetreJeu?.Invoke() ?? IntPtr.Zero;
        if (h == IntPtr.Zero || !IsWindow(h)) return false;
        if ((DateTime.Now - dernierRappel).TotalSeconds < 5) return false;
        dernierRappel = DateTime.Now;
        if (IsIconic(h)) ShowWindow(h, 9);   // SW_RESTORE
        Envoyer(Alt, false);
        Envoyer(Alt, true);
        SetForegroundWindow(h);
        for (int i = 0; i < 10 && !JeuDevant; i++) Thread.Sleep(50);
        if (JeuDevant) Rappels++;
        return JeuDevant;
    }

    public static int PidPremierPlan()
    {
        GetWindowThreadProcessId(GetForegroundWindow(), out var p);
        return (int)p;
    }

    public bool JeuDevant => PidPremierPlan() == pid;

    static void Envoyer(ushort vk, bool haut)
    {
        var e = new ENTREE { Type = 1 };
        e.U.Touche = new TOUCHE { Vk = vk, Scan = (ushort)MapVirtualKey(vk, 0), Drapeaux = haut ? 2u : 0u };
        SendInput(1, new[] { e }, Marshal.SizeOf<ENTREE>());
    }

    public bool Enfoncer(ushort vk)
    {
        lock (enfoncees)
        {
            if (!JeuDevant && !Ramener()) return false;
            Envoyer(vk, false);
            enfoncees.Add(vk);
            return true;
        }
    }

    public bool EstEnfoncee(ushort vk) { lock (enfoncees) return enfoncees.Contains(vk); }

    public void Relacher(ushort vk)
    {
        lock (enfoncees)
        {
            if (!enfoncees.Remove(vk)) return;
            Envoyer(vk, true);
        }
    }

    public async Task<bool> Appui(ushort vk, int ms, CancellationToken ct)
    {
        if (!Enfoncer(vk)) return false;
        try { await Task.Delay(ms, ct); }
        finally { Relacher(vk); }
        return true;
    }

    public void ToutRelacher()
    {
        List<ushort> l;
        lock (enfoncees) l = enfoncees.ToList();
        foreach (var vk in l) Relacher(vk);
    }

    // Comme un clic sur la croix : LARP range alors ses pipelines compilés avant de quitter.
    public static void FermerFenetre(IntPtr fenetre)
    {
        if (fenetre != IntPtr.Zero) PostMessage(fenetre, 0x0112, (IntPtr)0xF060, IntPtr.Zero);
    }

    public void Dispose() => ToutRelacher();
}
