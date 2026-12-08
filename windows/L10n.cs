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
    public static string NewVersionText { get { return T("Click to open the download page.", "Klicke, um die Download-Seite zu öffnen.", "Haz clic para abrir la página de descarga."); } }
}
