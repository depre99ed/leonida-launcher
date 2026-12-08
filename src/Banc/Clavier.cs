using System.Runtime.InteropServices;

namespace LauncherGTA6;

// Touches envoyées au jeu pendant un test. LARP lit le clavier comme une manette de secours
// (LARP_CONTROLS=pad) : W/A/S/D = stick gauche, I/J/K/L = stick droit, Entrée = A.
// Une touche n'est jamais enfoncée si la fenêtre au premier plan n'est pas celle du jeu :
// rien ne part vers une autre application.
sealed class Clavier : IDisposable
{
    public const ushort Entree = 0x0D, W = 0x57, L = 0x4C, J = 0x4A;

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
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
    readonly HashSet<ushort> enfoncees = new();

    public Clavier(int pidJeu) { pid = pidJeu; }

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
            if (!JeuDevant) return false;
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
