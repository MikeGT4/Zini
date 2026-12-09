// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

static class Installer
{
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Zini";
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static string Dir
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Zini"); }
    }

    public static string Target { get { return Path.Combine(Dir, "Zini.exe"); } }

    public static string Shortcut
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Zini.lnk"); }
    }

    public static string UninstallCommand { get { return "\"" + Target + "\" /uninstall"; } }

    public static bool IsInstalledPath(string exe)
    {
        return string.Equals(Path.GetFullPath(exe), Path.GetFullPath(Target), StringComparison.OrdinalIgnoreCase);
    }

    public static string Install(string exe)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.Copy(exe, Target, true);
            Register();
            return null;
        }
        catch (Exception e) { return e.Message; }
    }

    public static void EnsureRegistered()
    {
        try
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UninstallKey, true))
            {
                if (key == null) { Register(); return; }
                if (!UpdateCheck.Current.Equals(key.GetValue("DisplayVersion"))) key.SetValue("DisplayVersion", UpdateCheck.Current);
            }
        }
        catch (Exception) { }
    }

    static void Register()
    {
        CreateShortcut();
        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            key.SetValue("DisplayName", "Zini");
            key.SetValue("DisplayVersion", UpdateCheck.Current);
            key.SetValue("Publisher", "Digitalroots");
            key.SetValue("DisplayIcon", Target);
            key.SetValue("InstallLocation", Dir);
            key.SetValue("UninstallString", UninstallCommand);
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            key.SetValue("EstimatedSize", (int)(new FileInfo(Target).Length / 1024), RegistryValueKind.DWord);
        }
    }

    static void CreateShortcut()
    {
        Type shellType = Type.GetTypeFromProgID("WScript.Shell");
        object shell = Activator.CreateInstance(shellType);
        object link = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { Shortcut });
        Type linkType = link.GetType();
        linkType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { Target });
        linkType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { Dir });
        linkType.InvokeMember("Description", BindingFlags.SetProperty, null, link, new object[] { "Zini" });
        linkType.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
    }

    public static void Uninstall()
    {
        try { using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true)) if (key != null) key.DeleteValue("Zini", false); } catch (Exception) { }
        try { if (File.Exists(Shortcut)) File.Delete(Shortcut); } catch (Exception) { }
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch (Exception) { }
        try { Directory.Delete(Path.GetDirectoryName(Settings.DefaultPath), true); } catch (Exception) { }
        try
        {
            ProcessStartInfo info = new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & rmdir /s /q \"" + Dir + "\"");
            info.CreateNoWindow = true;
            info.UseShellExecute = false;
            info.WorkingDirectory = Path.GetTempPath();
            Process.Start(info);
        }
        catch (Exception) { }
    }
}
