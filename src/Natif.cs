using System.Runtime.InteropServices;
using System.Text;

namespace LauncherGTA6;

// Appels Windows (fenêtre, processus, écran, mémoire).
static class Natif
{
    // Identifiant de barre des tâches partagé par le launcher et le jeu (BarreDesTaches, LARP_APP_ID).
    public const string AppId = "LauncherGTA6.GrandTheftAutoVI";

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    [DllImport("user32.dll")] public static extern bool ReleaseCapture();
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int cmd);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string classe, string titre);

    [StructLayout(LayoutKind.Sequential)] struct MARGES { public int Gauche, Droite, Haut, Bas; }
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGES marges);

    // Fenêtre sans cadre (Windows 11) : coins arrondis, ombre dessinée par Windows, filet de bord gris foncé.
    public static void HabillerFenetre(IntPtr hwnd)
    {
        try
        {
            int politique = 2; DwmSetWindowAttribute(hwnd, 2, ref politique, 4);          // rendu DWM actif (ombre)
            var m = new MARGES { Gauche = 1, Droite = 1, Haut = 1, Bas = 1 };
            DwmExtendFrameIntoClientArea(hwnd, ref m);
            int rond = 2; DwmSetWindowAttribute(hwnd, 33, ref rond, 4);                   // coins arrondis
            int sombre = 1; DwmSetWindowAttribute(hwnd, 20, ref sombre, 4);               // mode sombre
            int bord = 0x00302C2C; DwmSetWindowAttribute(hwnd, 34, ref bord, 4);          // bord rgb(44,44,48)
        }
        catch { }
    }

    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder name, ref int size);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    // Chemin complet de l'exe d'un processus (sans droits administrateur).
    public static string CheminProcessus(int pid)
    {
        var h = OpenProcess(0x1000, false, pid);
        if (h == IntPtr.Zero) return null;
        try
        {
            var sb = new StringBuilder(1024);
            int n = sb.Capacity;
            return QueryFullProcessImageName(h, 0, sb, ref n) ? sb.ToString(0, n) : null;
        }
        finally { CloseHandle(h); }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);

    public static ulong RamTotale()
    {
        var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        return GlobalMemoryStatusEx(ref m) ? m.ullTotalPhys : 0;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string device, int mode, ref DEVMODE dm);

    // Mode réel de l'écran principal (la fréquence de Win32_VideoController peut être périmée).
    public static (int largeur, int hauteur, int hz) ModeEcran()
    {
        var dm = new DEVMODE { dmDeviceName = "", dmFormName = "" };
        dm.dmSize = (short)Marshal.SizeOf<DEVMODE>();
        return EnumDisplaySettingsW(null, -1, ref dm) ? (dm.dmPelsWidth, dm.dmPelsHeight, dm.dmDisplayFrequency) : (0, 0, 0);
    }
}

// NVML (livré avec le pilote NVIDIA) : charge GPU, VRAM, puissance.
static class Nvml
{
    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr carte);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr carte, out Utilisation u);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMemoryInfo_v2(IntPtr carte, ref MemoireV2 m);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMemoryInfo(IntPtr carte, out Memoire m);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerUsage(IntPtr carte, out uint milliwatts);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetName(IntPtr carte, byte[] nom, uint taille);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr carte, int capteur, out uint degres);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetClockInfo(IntPtr carte, int horloge, out uint mhz);

    [StructLayout(LayoutKind.Sequential)] struct Utilisation { public uint Gpu, Memoire; }
    [StructLayout(LayoutKind.Sequential)] struct Memoire { public ulong Total, Libre, Utilisee; }
    [StructLayout(LayoutKind.Sequential)] struct MemoireV2 { public uint Version; public ulong Total, Reservee, Libre, Utilisee; }

    static bool essaye, ok, v2 = true;
    static IntPtr carte;

    static bool Pret()
    {
        if (essaye) return ok;
        essaye = true;
        try { ok = nvmlInit_v2() == 0 && nvmlDeviceGetHandleByIndex_v2(0, out carte) == 0; }
        catch { ok = false; }
        return ok;
    }

    static (long utilisee, long totale) Memoires()
    {
        if (v2)
        {
            try
            {
                var m2 = new MemoireV2 { Version = (uint)(Marshal.SizeOf<MemoireV2>() | (2 << 24)) };
                if (nvmlDeviceGetMemoryInfo_v2(carte, ref m2) == 0) return ((long)m2.Utilisee, (long)m2.Total);
            }
            catch (EntryPointNotFoundException) { v2 = false; }
        }
        return nvmlDeviceGetMemoryInfo(carte, out var m1) == 0 ? ((long)m1.Utilisee, (long)m1.Total) : (-1, -1);
    }

    public static (int? gpu, int? vramMo, int? vramTotaleMo, double? watts) Lire()
    {
        if (!Pret()) return (null, null, null, null);
        int? g = null, v = null, t = null;
        double? w = null;
        try { if (nvmlDeviceGetUtilizationRates(carte, out var u) == 0) g = (int)u.Gpu; } catch { }
        try
        {
            var (utilisee, totale) = Memoires();
            if (utilisee >= 0) { v = (int)(utilisee / 1048576); t = (int)(totale / 1048576); }
        }
        catch { }
        try { if (nvmlDeviceGetPowerUsage(carte, out var mw) == 0) w = Math.Round(mw / 1000.0, 1); } catch { }
        return (g, v, t, w);
    }

    // Température du cœur (°C) et fréquence graphique (MHz).
    public static (int? temp, int? mhz) TemperatureEtFrequence()
    {
        if (!Pret()) return (null, null);
        int? t = null, f = null;
        try { if (nvmlDeviceGetTemperature(carte, 0, out var d) == 0) t = (int)d; } catch { }
        try { if (nvmlDeviceGetClockInfo(carte, 0, out var m) == 0) f = (int)m; } catch { }
        return (t, f);
    }

    public static (string nom, long octets) Carte()
    {
        if (!Pret()) return (null, 0);
        string nom = null;
        try
        {
            var b = new byte[96];
            if (nvmlDeviceGetName(carte, b, (uint)b.Length) == 0) nom = Encoding.ASCII.GetString(b).TrimEnd('\0').Trim();
        }
        catch { }
        long total = 0;
        try { total = Memoires().totale; } catch { }
        return (nom, total);
    }
}
