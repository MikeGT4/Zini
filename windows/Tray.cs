// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Zini")]
[assembly: AssemblyProduct("Zini")]
[assembly: AssemblyCompany("Digitalroots")]
[assembly: AssemblyCopyright("© 2026 Mike Pollow, Digitalroots")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

sealed class Tray : IDisposable
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    readonly NotifyIcon icon = new NotifyIcon();
    readonly ToolStripMenuItem toggleItem, startItem, updateItem;
    readonly ToolStripSeparator updateSeparator = new ToolStripSeparator();
    readonly Settings settings;
    readonly Action<bool> setEnabled;
    readonly SynchronizationContext ui;
    readonly System.Windows.Forms.Timer updateTimer = new System.Windows.Forms.Timer();

    public Tray(Settings settings, Action<bool> setEnabled, Action quit)
    {
        this.settings = settings;
        this.setEnabled = setEnabled;
        ui = SynchronizationContext.Current;
        toggleItem = new ToolStripMenuItem("", null, delegate { SetEnabled(!settings.Enabled); });
        startItem = new ToolStripMenuItem(L10n.StartWithWindows, null, delegate { SetStartWithWindows(!settings.StartWithWindows); });
        updateItem = new ToolStripMenuItem("", null, delegate { Process.Start(UpdateCheck.ReleasesPage); });
        ContextMenuStrip menu = new ContextMenuStrip();
        menu.Items.Add(toggleItem);
        menu.Items.Add(startItem);
        menu.Items.Add(updateSeparator);
        menu.Items.Add(updateItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem(L10n.Quit, null, delegate { quit(); }));
        icon.ContextMenuStrip = menu;
        icon.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        icon.Text = "Zini";
        icon.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) SetEnabled(!settings.Enabled); };
        icon.BalloonTipClicked += delegate { Process.Start(UpdateCheck.ReleasesPage); };
        ShowUpdate(UpdateCheck.IsNewer(UpdateCheck.Current, settings.LatestSeen) ? settings.LatestSeen : null);
        SyncStartWithWindows();
        Refresh();
        icon.Visible = true;
        updateTimer.Interval = 60 * 60 * 1000;
        updateTimer.Tick += delegate { CheckForUpdate(); };
        updateTimer.Start();
        CheckForUpdate();
    }

    public void SetEnabled(bool enabled)
    {
        settings.Enabled = enabled;
        Save();
        setEnabled(enabled);
        Refresh();
    }

    void Refresh()
    {
        toggleItem.Text = settings.Enabled ? L10n.TurnOff : L10n.TurnOn;
        startItem.Checked = settings.StartWithWindows;
        icon.Text = settings.Enabled ? "Zini" : L10n.Off;
    }

    void SyncStartWithWindows()
    {
        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, false))
        {
            object value = key == null ? null : key.GetValue("Zini");
            bool registered = value != null;
            if (registered != settings.StartWithWindows) SetStartWithWindows(settings.StartWithWindows);
            else if (registered && !string.Equals(value.ToString(), RunCommand(), StringComparison.OrdinalIgnoreCase)) SetStartWithWindows(true);
        }
    }

    static string RunCommand() { return "\"" + Application.ExecutablePath + "\""; }

    void SetStartWithWindows(bool on)
    {
        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (on) key.SetValue("Zini", RunCommand());
            else key.DeleteValue("Zini", false);
        }
        settings.StartWithWindows = on;
        Save();
        Refresh();
    }

    void Save()
    {
        try { settings.Save(Settings.DefaultPath); } catch (Exception) { }
    }

    void CheckForUpdate()
    {
        if ((DateTime.UtcNow - settings.LastUpdateCheck).TotalHours < 24) return;
        settings.LastUpdateCheck = DateTime.UtcNow;
        Save();
        ThreadPool.QueueUserWorkItem(delegate
        {
            string tag = UpdateCheck.FetchLatestTag();
            if (tag != null) ui.Post(delegate { UpdateFound(tag); }, null);
        });
    }

    void UpdateFound(string tag)
    {
        bool newer = UpdateCheck.IsNewer(UpdateCheck.Current, tag);
        ShowUpdate(newer ? tag : null);
        if (newer && tag != settings.LatestSeen)
            icon.ShowBalloonTip(8000, L10n.NewVersionTitle(tag), L10n.NewVersionText, ToolTipIcon.Info);
        settings.LatestSeen = tag;
        Save();
    }

    void ShowUpdate(string tag)
    {
        updateItem.Visible = updateSeparator.Visible = tag != null;
        if (tag != null) updateItem.Text = L10n.UpdateAvailable(tag);
    }

    public void Dispose()
    {
        updateTimer.Stop();
        icon.Visible = false;
        icon.Dispose();
    }
}
