// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

sealed class Settings
{
    public bool Enabled = true;
    public bool StartWithWindows;
    public DateTime LastUpdateCheck = DateTime.MinValue;
    public string LatestSeen = "";
    public bool InstallDeclined;
    public bool Sound = true;

    public static string DefaultPath
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Zini", "settings.ini"); }
    }

    public static Settings Load(string path)
    {
        Settings s = new Settings();
        if (!File.Exists(path)) return s;
        Dictionary<string, string> values = new Dictionary<string, string>();
        foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
        {
            int eq = line.IndexOf('=');
            if (eq > 0) values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
        }
        string v;
        if (values.TryGetValue("enabled", out v)) s.Enabled = v == "1";
        if (values.TryGetValue("start_with_windows", out v)) s.StartWithWindows = v == "1";
        DateTime t;
        if (values.TryGetValue("last_update_check", out v) && DateTime.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out t)) s.LastUpdateCheck = t;
        if (values.TryGetValue("latest_seen", out v)) s.LatestSeen = v;
        if (values.TryGetValue("install_declined", out v)) s.InstallDeclined = v == "1";
        if (values.TryGetValue("sound", out v)) s.Sound = v == "1";
        return s;
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllLines(path, new string[]
        {
            "enabled=" + (Enabled ? "1" : "0"),
            "start_with_windows=" + (StartWithWindows ? "1" : "0"),
            "last_update_check=" + LastUpdateCheck.ToString("o", CultureInfo.InvariantCulture),
            "latest_seen=" + LatestSeen,
            "install_declined=" + (InstallDeclined ? "1" : "0"),
            "sound=" + (Sound ? "1" : "0")
        }, new UTF8Encoding(false));
    }
}
