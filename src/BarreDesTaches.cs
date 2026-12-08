using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace LauncherGTA6;

// Un seul bouton dans la barre des tâches pour le launcher et le jeu : le même identifiant
// d'application (AppUserModelID) pour le processus du launcher, pour le jeu (LARP_APP_ID, lu par
// LARP 1.2.3 modifié) et pour les raccourcis qui ouvrent le launcher (Bureau, menu Démarrer, épinglés).
static class BarreDesTaches
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SetCurrentProcessExplicitAppUserModelID(string id);
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT pvar);

    // À appeler avant d'ouvrir la moindre fenêtre.
    public static void DefinirProcessus()
    {
        try { SetCurrentProcessExplicitAppUserModelID(Natif.AppId); }
        catch (Exception e) { Journal.Ecrire(e, "barre des tâches"); }
    }

    // Met l'identifiant sur les raccourcis qui ouvrent ce launcher (sans toucher aux autres).
    public static void ReparerRaccourcis()
    {
        string exe = Environment.ProcessPath ?? "";
        if (exe.Length == 0) return;
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var dossiers = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Path.Combine(appData, @"Microsoft\Windows\Start Menu\Programs"),
            Path.Combine(appData, @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"),
        };
        foreach (var d in dossiers)
        {
            if (!Directory.Exists(d)) continue;
            foreach (var lnk in Directory.EnumerateFiles(d, "*.lnk"))
            {
                try { Reparer(lnk, exe); }
                catch (Exception e) { Journal.Ecrire(e, "raccourci " + Path.GetFileName(lnk)); }
            }
        }
    }

    static void Reparer(string lnk, string exe)
    {
        var lien = (IShellLinkW)new CShellLink();
        try
        {
            var fichier = (IPersistFile)lien;
            fichier.Load(lnk, 2);                                   // STGM_READWRITE
            var cible = new StringBuilder(1024);
            lien.GetPath(cible, cible.Capacity, IntPtr.Zero, 0);
            if (!string.Equals(Path.GetFullPath(cible.ToString().Length == 0 ? "." : cible.ToString()), Path.GetFullPath(exe), StringComparison.OrdinalIgnoreCase)) return;

            var store = (IPropertyStore)lien;
            var cle = CleAppId;
            store.GetValue(ref cle, out var actuel);
            string valeur = actuel.vt == 31 ? Marshal.PtrToStringUni(actuel.p) : null;   // VT_LPWSTR
            PropVariantClear(ref actuel);
            if (valeur == Natif.AppId) return;

            var nouveau = new PROPVARIANT { vt = 31, p = Marshal.StringToCoTaskMemUni(Natif.AppId) };
            try
            {
                store.SetValue(ref cle, ref nouveau);
                store.Commit();
            }
            finally { PropVariantClear(ref nouveau); }
            fichier.Save(null, true);
            Journal.Ecrire($"Raccourci « {Path.GetFileName(lnk)} » : identifiant de barre des tâches ajouté.");
        }
        finally { Marshal.FinalReleaseComObject(lien); }
    }

    // System.AppUserModel.ID
    static PROPERTYKEY CleAppId => new() { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = 5 };

    [StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid fmtid; public uint pid; }
    [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public ushort vt; ushort r1, r2, r3; public IntPtr p; public IntPtr p2; }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class CShellLink { }

    // Seule la première méthode est appelée : les suivantes n'ont pas besoin d'être déclarées.
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
    }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
    interface IPropertyStore
    {
        void GetCount(out uint c);
        void GetAt(uint i, out PROPERTYKEY k);
        void GetValue(ref PROPERTYKEY k, out PROPVARIANT v);
        void SetValue(ref PROPERTYKEY k, ref PROPVARIANT v);
        void Commit();
    }
}
