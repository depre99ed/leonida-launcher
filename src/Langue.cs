using System.Globalization;

namespace LauncherGTA6;

// Langue du launcher : « fr » ou « en ». Choisie dans le launcher, sinon celle de Windows.
static class Langue
{
    public static string Code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr" ? "fr" : "en";
    public static bool Fr => Code == "fr";
    public static string T(string fr, string en) => Fr ? fr : en;

    public static void Definir(string choix)
    {
        if (choix == "fr" || choix == "en") Code = choix;
        else Code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr" ? "fr" : "en";
    }
}
