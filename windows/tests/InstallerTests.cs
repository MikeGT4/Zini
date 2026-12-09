// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.IO;

static class InstallerTests
{
    public static void Run(Action<string, bool, string> check)
    {
        check("InstalledPathMatches", Installer.IsInstalledPath(Installer.Target.ToUpperInvariant()), Installer.Target);
        check("OtherPathDiffers", !Installer.IsInstalledPath(Path.Combine(Path.GetTempPath(), "Zini.exe")), "");
        check("TargetInProgramsFolder", Installer.Target.EndsWith(@"Programs\Zini\Zini.exe", StringComparison.OrdinalIgnoreCase), Installer.Target);
        check("UninstallCommand", Installer.UninstallCommand == "\"" + Installer.Target + "\" /uninstall", Installer.UninstallCommand);
        check("ShortcutInStartMenu", Installer.Shortcut.EndsWith(@"Start Menu\Programs\Zini.lnk", StringComparison.OrdinalIgnoreCase), Installer.Shortcut);
    }
}
