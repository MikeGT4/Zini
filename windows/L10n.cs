// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System.Globalization;

static class L10n
{
    public static readonly string Language = Pick(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

    public static string Pick(string code)
    {
        return code == "de" || code == "es" ? code : "en";
    }

    static string T(string en, string de, string es)
    {
        return Language == "de" ? de : Language == "es" ? es : en;
    }

    public static string TurnOff { get { return T("Turn Zini off", "Zini ausschalten", "Desactivar Zini"); } }
    public static string TurnOn { get { return T("Turn Zini on", "Zini einschalten", "Activar Zini"); } }
    public static string StartWithWindows { get { return T("Start with Windows", "Mit Windows starten", "Iniciar con Windows"); } }
    public static string Quit { get { return T("Quit", "Beenden", "Salir"); } }
    public static string Off { get { return T("Zini (off)", "Zini (aus)", "Zini (desactivado)"); } }
    public static string UpdateAvailable(string tag) { return T("Update available (" + tag + ")", "Update verfügbar (" + tag + ")", "Actualización disponible (" + tag + ")"); }
    public static string NewVersionTitle(string tag) { return T("Zini " + tag + " is available", "Zini " + tag + " ist da", "Zini " + tag + " ya está disponible"); }
    public static string InstallUpdate(string tag) { return T("Install update " + tag, "Update " + tag + " installieren", "Instalar actualización " + tag); }
    public static string Updating { get { return T("Updating Zini…", "Zini wird aktualisiert…", "Actualizando Zini…"); } }
    public static string UpdateFailed { get { return T("The update did not work. The download page opens instead.", "Das Update hat nicht geklappt. Die Download-Seite öffnet sich.", "La actualización no ha funcionado. Se abre la página de descarga."); } }
    public static string NewVersionText { get { return T("Click here to install it.", "Klicke hier, um es zu installieren.", "Haz clic aquí para instalarla."); } }
}
