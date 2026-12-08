// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.IO;

static class SettingsTests
{
    public static void Run(Action<string, bool, string> check)
    {
        check("IsNewerSemver",
            UpdateCheck.IsNewer("1.0.0", "v1.0.1") && !UpdateCheck.IsNewer("1.0.0", "1.0.0")
            && UpdateCheck.IsNewer("1.2.0", "v1.10.0") && !UpdateCheck.IsNewer("1.0.0", "garbage")
            && !UpdateCheck.IsNewer("1.1.0", "v1.0.9"), "");
        check("LanguagePick", L10n.Pick("de") == "de" && L10n.Pick("es") == "es" && L10n.Pick("en") == "en" && L10n.Pick("fr") == "en" && L10n.Pick("") == "en", "");
        string path = Path.Combine(Path.GetTempPath(), "zini-settings-test.ini");
        Settings a = new Settings { Enabled = false, StartWithWindows = true, LastUpdateCheck = new DateTime(2026, 12, 4, 21, 0, 0, DateTimeKind.Utc), LatestSeen = "1.0.1" };
        a.Save(path);
        Settings b = Settings.Load(path);
        File.Delete(path);
        check("SettingsRoundTrip", b.Enabled == a.Enabled && b.StartWithWindows == a.StartWithWindows && b.LastUpdateCheck == a.LastUpdateCheck && b.LatestSeen == a.LatestSeen,
            b.Enabled + " " + b.StartWithWindows + " " + b.LastUpdateCheck.ToString("o") + " " + b.LatestSeen);
        Settings fresh = Settings.Load(Path.Combine(Path.GetTempPath(), "zini-missing.ini"));
        check("SettingsDefaults", fresh.Enabled && !fresh.StartWithWindows && fresh.LatestSeen == "", "");
    }
}
