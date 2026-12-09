// © 2026 Mike Pollow, Digitalroots. All rights reserved.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Zini")]
[assembly: AssemblyProduct("Zini")]
[assembly: AssemblyCompany("Digitalroots")]
[assembly: AssemblyCopyright("© 2026 Mike Pollow, Digitalroots")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

sealed class Tray : IDisposable
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    readonly NotifyIcon icon = new NotifyIcon();
    readonly ToolStripMenuItem toggleItem, startItem, updateItem, soundItem;
    readonly ToolStripSeparator updateSeparator = new ToolStripSeparator();
    readonly Settings settings;
    readonly Action<bool> setEnabled;
    readonly SynchronizationContext ui;
    readonly System.Windows.Forms.Timer updateTimer = new System.Windows.Forms.Timer();
    readonly Icon plainIcon, badgeIcon;
    readonly Action quit;
    bool installing;

    public Tray(Settings settings, Action<bool> setEnabled, Action quit, Action play)
    {
        this.settings = settings;
        this.setEnabled = setEnabled;
        this.quit = quit;
        ui = SynchronizationContext.Current;
        toggleItem = new ToolStripMenuItem("", null, delegate { SetEnabled(!settings.Enabled); });
        startItem = new ToolStripMenuItem(L10n.StartWithWindows, null, delegate { SetStartWithWindows(!settings.StartWithWindows); });
        updateItem = new ToolStripMenuItem("", null, delegate { InstallUpdate(); });
        ContextMenuStrip menu = new ContextMenuStrip();
        menu.Items.Add(toggleItem);
        menu.Items.Add(new ToolStripMenuItem(L10n.Play, null, delegate { play(); }));
        soundItem = new ToolStripMenuItem(L10n.Sound, null, delegate { settings.Sound = !settings.Sound; Save(); Refresh(); });
        menu.Items.Add(soundItem);
        menu.Items.Add(startItem);
        menu.Items.Add(new ToolStripMenuItem(L10n.CheckForUpdates, null, delegate { CheckForUpdate(true); }));
        menu.Items.Add(updateSeparator);
        menu.Items.Add(updateItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem(L10n.Quit, null, delegate { quit(); }));
        icon.ContextMenuStrip = menu;
        plainIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        badgeIcon = WithBadge(plainIcon);
        icon.Icon = plainIcon;
        icon.Text = "Zini";
        icon.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) SetEnabled(!settings.Enabled); };
        icon.BalloonTipClicked += delegate { InstallUpdate(); };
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
        soundItem.Checked = settings.Sound;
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

    void CheckForUpdate() { CheckForUpdate(false); }

    void CheckForUpdate(bool manual)
    {
        if (!manual && (DateTime.UtcNow - settings.LastUpdateCheck).TotalHours < 24) return;
        settings.LastUpdateCheck = DateTime.UtcNow;
        Save();
        ThreadPool.QueueUserWorkItem(delegate
        {
            string tag = UpdateCheck.FetchLatestTag();
            if (tag != null) ui.Post(delegate { UpdateFound(tag, manual); }, null);
        });
    }

    void UpdateFound(string tag, bool manual)
    {
        bool newer = UpdateCheck.IsNewer(UpdateCheck.Current, tag);
        ShowUpdate(newer ? tag : null);
        if (!newer && manual) icon.ShowBalloonTip(5000, "Zini", L10n.UpToDate, ToolTipIcon.Info);
        if (newer && (manual || tag != settings.LatestSeen))
            icon.ShowBalloonTip(8000, L10n.NewVersionTitle(tag), L10n.NewVersionText, ToolTipIcon.Info);
        settings.LatestSeen = tag;
        Save();
    }

    void ShowUpdate(string tag)
    {
        updateItem.Visible = updateSeparator.Visible = tag != null;
        if (tag != null) updateItem.Text = L10n.InstallUpdate(tag);
        icon.Icon = tag != null ? badgeIcon : plainIcon;
    }

    static Icon WithBadge(Icon source)
    {
        Size size = SystemInformation.SmallIconSize;
        using (Bitmap bmp = new Bitmap(size.Width, size.Height))
        {
            using (Graphics g = Graphics.FromImage(bmp))
            using (Icon sized = new Icon(source, size))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.DrawIcon(sized, new Rectangle(0, 0, size.Width, size.Height));
                float d = size.Width * 0.5f;
                RectangleF dot = new RectangleF(size.Width - d, size.Height - d, d, d);
                using (Brush ring = new SolidBrush(Color.White)) g.FillEllipse(ring, dot);
                dot.Inflate(-size.Width * 0.07f, -size.Width * 0.07f);
                using (Brush fill = new SolidBrush(Color.FromArgb(230, 132, 93))) g.FillEllipse(fill, dot);
            }
            return Icon.FromHandle(bmp.GetHicon());
        }
    }

    public void InstallUpdate()
    {
        if (installing) return;
        installing = true;
        updateItem.Text = L10n.Updating;
        string target = Application.ExecutablePath;
        ThreadPool.QueueUserWorkItem(delegate
        {
            string error = null;
            string fresh = Path.Combine(Path.GetDirectoryName(target), "Zini.new.exe");
            try
            {
                ReleaseInfo r = UpdateCheck.FetchLatest();
                if (r != null && !UpdateCheck.IsNewer(UpdateCheck.Current, r.Tag)) error = "";
                else if (r == null || r.Url == null || r.Sha256 == null) error = "release";
                else
                {
                    using (System.Net.WebClient web = new System.Net.WebClient())
                    {
                        web.Headers.Add("User-Agent", "Zini");
                        web.DownloadFile(r.Url, fresh);
                    }
                    if (!UpdateCheck.Sha256Matches(fresh, r.Sha256)) error = "checksum";
                    else error = UpdateCheck.Install(fresh, target);
                }
            }
            catch (Exception e) { error = e.Message; }
            try { if (File.Exists(fresh)) File.Delete(fresh); } catch (Exception) { }
            ui.Post(delegate { UpdateDone(error, target); }, null);
        });
    }

    void UpdateDone(string error, string target)
    {
        installing = false;
        if (error == null)
        {
            Process.Start(target, "/after-update");
            quit();
            return;
        }
        if (error.Length == 0) { ShowUpdate(null); return; }
        ShowUpdate(settings.LatestSeen);
        icon.ShowBalloonTip(8000, "Zini", L10n.UpdateFailed, ToolTipIcon.Warning);
        try { Process.Start(UpdateCheck.ReleasesPage); } catch (Exception) { }
    }

    public void Dispose()
    {
        updateTimer.Stop();
        icon.Visible = false;
        icon.Dispose();
    }
}
