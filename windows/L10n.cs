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
    public static string Sound { get { return T("Sound", "Ton", "Sonido"); } }
    public static string CheckForUpdates { get { return T("Check for updates", "Nach Updates suchen", "Buscar actualizaciones"); } }
    public static string UpToDate { get { return T("Zini is up to date.", "Zini ist aktuell.", "Zini está actualizado."); } }
    public static string PlayMenu { get { return T("Play", "Spielen", "Jugar"); } }
    public static string Yarn { get { return T("Ball of yarn", "Wollknäuel", "Ovillo de lana"); } }
    public static string MouseToy { get { return T("Toy mouse", "Maus", "Ratón de juguete"); } }
    public static string Laser { get { return T("Laser pointer", "Laserpointer", "Puntero láser"); } }
    public static string Butterfly { get { return T("Butterfly", "Schmetterling", "Mariposa"); } }
    public static string CardboardBox { get { return T("Cardboard box (on the taskbar)", "Karton (auf der Taskleiste)", "Caja de cartón (en la barra de tareas)"); } }
    public static string Cup { get { return T("Cup (on a window)", "Tasse (auf einem Fenster)", "Taza (sobre una ventana)"); } }
    public static string Surprise { get { return T("Surprise me", "Überraschung", "Sorpréndeme"); } }
    public static string Feed { get { return T("Feed Zini", "Füttern", "Dar de comer"); } }
    public static string InstallQuestion { get { return T("Install Zini? He is copied to your programs folder and added to the Start menu, from where you can pin him to the taskbar. Choose No to just run him from here.", "Zini installieren? Er wird in deinen Programme-Ordner kopiert und ins Startmenü eingetragen, von dort kannst du ihn an die Taskleiste anheften. Mit Nein läuft er einfach von hier.", "¿Instalar Zini? Se copia a tu carpeta de programas y se añade al menú Inicio, desde donde puedes anclarlo a la barra de tareas. Con No se ejecuta simplemente desde aquí."); } }
    public static string Quit { get { return T("Quit", "Beenden", "Salir"); } }
    public static string Off { get { return T("Zini (off)", "Zini (aus)", "Zini (desactivado)"); } }
    public static string UpdateAvailable(string tag) { return T("Update available (" + tag + ")", "Update verfügbar (" + tag + ")", "Actualización disponible (" + tag + ")"); }
    public static string NewVersionTitle(string tag) { return T("Zini " + tag + " is available", "Zini " + tag + " ist da", "Zini " + tag + " ya está disponible"); }
    public static string InstallUpdate(string tag) { return T("Install update " + tag, "Update " + tag + " installieren", "Instalar actualización " + tag); }
    public static string Updating { get { return T("Updating Zini…", "Zini wird aktualisiert…", "Actualizando Zini…"); } }
    public static string UpdateFailed { get { return T("The update did not work. The download page opens instead.", "Das Update hat nicht geklappt. Die Download-Seite öffnet sich.", "La actualización no ha funcionado. Se abre la página de descarga."); } }
    public static string NewVersionText { get { return T("Click here to install it.", "Klicke hier, um es zu installieren.", "Haz clic aquí para instalarla."); } }
}
